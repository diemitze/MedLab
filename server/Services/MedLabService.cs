using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using MedLab.Models;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SysPath = System.IO.Path;

namespace MedLab.Services;

[Injectable(InjectionType.Singleton)]
public class MedLabService(
    ISptLogger<MedLabService> logger,
    TemplateTable templates,
    GlobalTable globals,
    TradersTable traders,
    LocaleService localeService,
    CustomItemService customItems,
    ModHelper modHelper)
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly Dictionary<string, CatalogItem> _catalog = new();
    private readonly HashSet<string> _createdCustom = new();

    public MedLabConfig Config { get; private set; } = NewConfig();
    public string? LoadWarning { get; private set; }
    public bool CatalogReady { get; private set; }
    public bool PendingRestart { get; private set; }

    private string ConfigDir => SysPath.Combine(modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly()), "config");
    private string ConfigPath => SysPath.Combine(ConfigDir, "medlab.json");

    private string BackupPath => ConfigPath + ".bak";

    private static MedLabConfig NewConfig()
    {
        var c = new MedLabConfig();
        c.Normalize();
        return c;
    }

    // ----- config file -----

    public void Load()
    {
        LoadWarning = null;
        if (!File.Exists(ConfigPath))
        {
            Config = NewConfig();
            return;
        }

        try
        {
            Config = Read(ConfigPath);
            TryCopy(ConfigPath, BackupPath);
        }
        catch (Exception ex)
        {
            // Stamped by the file's own time so reloading the page does not pile up copies.
            var bad = $"{ConfigPath}.bad-{File.GetLastWriteTime(ConfigPath):yyyyMMdd-HHmmss}";
            TryCopy(ConfigPath, bad);
            var used = "the last good copy";
            try
            {
                Config = Read(BackupPath);
            }
            catch
            {
                Config = NewConfig();
                used = "defaults";
            }

            LoadWarning = $"medlab.json could not be read, showing {used}. The broken file is kept as {SysPath.GetFileName(bad)}: {ex.Message}";
            logger.Warning($"[MedLab] {LoadWarning}");
        }
    }

    private static MedLabConfig Read(string path)
    {
        var config = JsonSerializer.Deserialize<MedLabConfig>(File.ReadAllText(path), JsonOpts)
                     ?? throw new JsonException("the file is empty");
        config.Normalize();
        return config;
    }

    private void TryCopy(string from, string to)
    {
        try
        {
            File.Copy(from, to, true);
        }
        catch (Exception ex)
        {
            logger.Warning($"[MedLab] could not write {SysPath.GetFileName(to)}: {ex.Message}");
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(ConfigDir);
        Config.Normalize();
        var tmp = ConfigPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Config, JsonOpts));
        File.Move(tmp, ConfigPath, true);
        TryCopy(ConfigPath, BackupPath);
        PendingRestart = true;
        logger.Info("[MedLab] Config saved from the mod page. Restart the server to apply it.");
    }

    public void ResetAll()
    {
        var keep = Config.Custom;
        Config = NewConfig();
        // Custom items stay registered so profiles that hold them stay valid.
        foreach (var c in keep)
        {
            c.Retired = true;
            c.Shop.Enabled = false;
            Config.Custom.Add(c);
        }
    }

    // ----- catalog -----

    public IEnumerable<CatalogItem> All => _catalog.Values;

    public CatalogItem? Find(string id) => _catalog.GetValueOrDefault(id);

    public IEnumerable<CatalogItem> ByKind(MedKind kind) =>
        _catalog.Values.Where(i => i.Kind == kind && !i.IsCustom).OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase);

    public IEnumerable<CatalogItem> CustomItems() =>
        Config.Custom.Select(c => _catalog.GetValueOrDefault(c.Id) ?? Placeholder(c)).Where(i => i != null).Select(i => i!);

    public void AddCustom(CustomMed c)
    {
        Config.Custom.Add(c);
        Placeholder(c);
    }

    // A med made on the page exists in the config before the next server start registers it.
    private CatalogItem? Placeholder(CustomMed c)
    {
        var source = _catalog.GetValueOrDefault(c.CloneOf);
        if (source == null) return null;
        var item = new CatalogItem
        {
            Id = c.Id,
            Name = c.Name,
            ShortName = c.ShortName,
            Description = c.Description,
            Kind = source.Kind,
            IsCustom = true,
            CloneOf = c.CloneOf,
            Base = c.Spec.Clone(),
            Pending = true,
        };
        _catalog[c.Id] = item;
        return item;
    }

    public void RemoveCustom(CustomMed c)
    {
        Config.Custom.Remove(c);
        if (_catalog.TryGetValue(c.Id, out var item) && item.Pending) _catalog.Remove(c.Id);
    }

    public CustomMed? FindCustom(string id) => Config.Custom.FirstOrDefault(c => c.Id == id);

    public void BuildCatalog()
    {
        _catalog.Clear();
        var en = localeService.GetLocaleDb("en");
        var groupUse = new Dictionary<string, int>();
        foreach (var (_, t) in templates.Items)
        {
            var g = t.Properties?.StimulatorBuffs;
            if (!string.IsNullOrEmpty(g)) groupUse[g] = groupUse.GetValueOrDefault(g) + 1;
        }

        var buffs = globals.Configuration.Health.Effects.Stimulator.Buffs;
        var customIds = Config.Custom.ToDictionary(c => c.Id, c => c);
        foreach (var (mongo, item) in templates.Items)
        {
            if (item.Type != "Item" || item.Properties == null) continue;
            var id = mongo.ToString();
            var kind = KindOf(item);
            if (kind == null) continue;

            customIds.TryGetValue(id, out var custom);
            var group = item.Properties.StimulatorBuffs;
            var spec = ReadSpec(item, id, buffs);
            _catalog[id] = new CatalogItem
            {
                Id = id,
                Name = Text(en, id, "Name", item.Name ?? id),
                ShortName = Text(en, id, "ShortName", ""),
                Description = Text(en, id, "Description", ""),
                Kind = kind.Value,
                IsCustom = custom != null,
                CloneOf = custom?.CloneOf,
                BuffGroup = string.IsNullOrEmpty(group) ? null : group,
                Base = spec,
            };
        }

        CatalogReady = true;
        _sharedGroups = groupUse.Where(kv => kv.Value > 1).Select(kv => kv.Key).ToHashSet();
    }

    private HashSet<string> _sharedGroups = new();

    private static string Text(Dictionary<string, string> db, string id, string suffix, string fallback) =>
        db.TryGetValue($"{id} {suffix}", out var v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;

    private MedKind? KindOf(TemplateItem item)
    {
        var cur = item.Parent.ToString();
        for (var depth = 0; depth < 8 && !string.IsNullOrEmpty(cur); depth++)
        {
            var kind = Kinds.FromParent(cur);
            if (kind != null) return kind;
            if (!templates.Items.TryGetValue(cur, out var parent)) return null;
            cur = parent.Parent.ToString();
        }

        return null;
    }

    private ItemSpec ReadSpec(TemplateItem item, string id, Dictionary<string, List<StimulatorBuff>> buffs)
    {
        var p = item.Properties!;
        var spec = new ItemSpec
        {
            UseTime = p.MedUseTime ?? 0,
            Capacity = p.MaxHpResource ?? 0,
            HealRate = p.HpResourceRate ?? 0,
            Weight = p.Weight,
            Price = HandbookPrice(id),
        };

        if (p.EffectsDamage != null)
        {
            foreach (var (effect, d) in p.EffectsDamage)
            {
                spec.Cures.Add(new CureSpec
                {
                    Effect = effect.ToString(),
                    Cost = d.Cost ?? 0,
                    Delay = d.Delay,
                    Duration = d.Duration,
                    FadeOut = d.FadeOut ?? 0,
                    PenaltyMin = d.HealthPenaltyMin ?? 0,
                    PenaltyMax = d.HealthPenaltyMax ?? 0,
                });
            }
        }

        if (p.EffectsHealth != null)
        {
            foreach (var (factor, g) in p.EffectsHealth)
            {
                spec.Gains.Add(new GainSpec
                {
                    Factor = factor.ToString(),
                    Value = g.Value ?? 0,
                    Delay = g.Delay ?? 0,
                    Duration = g.Duration ?? 0,
                });
            }
        }

        var group = p.StimulatorBuffs;
        if (!string.IsNullOrEmpty(group) && buffs.TryGetValue(group, out var list))
        {
            foreach (var b in list)
            {
                spec.Buffs.Add(new BuffSpec
                {
                    Type = b.BuffType,
                    Skill = b.SkillName ?? "",
                    Value = b.Value,
                    Duration = b.Duration,
                    Delay = b.Delay,
                    Chance = b.Chance,
                    Absolute = b.AbsoluteValue,
                    AppliesTo = b.AppliesTo?.ToList(),
                    ApplyToRole = b.ApplyToRole?.ToList(),
                    ApplyToSide = b.ApplyToSide?.ToList(),
                });
            }
        }

        return spec;
    }

    private double HandbookPrice(string id)
    {
        var entry = templates.Handbook.Items.FirstOrDefault(h => h.Id == id);
        if (entry?.Price != null) return entry.Price.Value;
        return templates.Prices.TryGetValue(id, out var price) ? price : 0;
    }

    // ----- resolving what an item will end up as -----

    public bool IsEdited(string id) => Config.Items.ContainsKey(id);

    public ItemSpec Resolve(CatalogItem item)
    {
        if (item.IsCustom)
            return FindCustom(item.Id)?.Spec.Clone() ?? item.Base.Clone();
        return Config.Items.TryGetValue(item.Id, out var spec) ? spec.Clone() : Scale(item);
    }

    public ItemSpec Scale(CatalogItem item) => Scale(item.Base, Config.Global);

    public static ItemSpec Scale(ItemSpec baseSpec, GlobalTweaks g)
    {
        var s = baseSpec.Clone();
        if (g.IsNeutral) return s;

        s.UseTime = Round(s.UseTime * g.UseTime, 2);
        if (s.Capacity > 0) s.Capacity = Math.Max(1, (int)Math.Round(s.Capacity * g.Capacity));
        s.HealRate = Round(s.HealRate * g.HealRate, 2);
        foreach (var c in s.Cures)
        {
            c.Cost = Math.Round(c.Cost * g.CureCost);
            if (c.Effect == "Pain") c.Duration = Round(c.Duration * g.PainkillerDuration, 1);
        }

        foreach (var b in s.Buffs)
        {
            b.Duration = Round(b.Duration * g.StimDuration, 1);
            b.Delay = Round(b.Delay * g.StimDuration, 1);
            if (Names.BuffUsesValue(b.Type)) b.Value = Round(b.Value * g.StimStrength, 2);
        }

        return s;
    }

    private static double Round(double v, int digits) => Math.Round(v, digits, MidpointRounding.AwayFromZero);

    // ----- custom items (runs before profiles load) -----

    public CustomMed NewCustom(CatalogItem source)
    {
        var spec = Resolve(source);
        spec.Grants.Clear();
        return new CustomMed
        {
            Id = new MongoId().ToString(),
            CloneOf = source.IsCustom ? source.CloneOf ?? source.Id : source.Id,
            Name = source.Name + " MK2",
            ShortName = string.IsNullOrWhiteSpace(source.ShortName) ? "Custom" : source.ShortName,
            Description = source.Description,
            Spec = spec,
            Shop = new ShopSpec { Price = Math.Max(500, spec.Price) },
        };
    }

    public void CreateCustomItems(bool lastPass)
    {
        foreach (var c in Config.Custom)
        {
            try
            {
                CreateCustomItem(c, lastPass);
            }
            catch (Exception ex)
            {
                logger.Warning($"[MedLab] could not create '{c.Name}': {ex.Message}");
            }
        }
    }

    private void CreateCustomItem(CustomMed c, bool lastPass)
    {
        if (!MongoId.IsValidMongoId(c.Id) || _createdCustom.Contains(c.Id)) return;
        if (!templates.Items.TryGetValue(c.CloneOf, out var source))
        {
            if (lastPass) logger.Warning($"[MedLab] custom med '{c.Name}' clones {c.CloneOf} which is not in the database, skipped");
            return;
        }

        var handbookParent = templates.Handbook.Items.FirstOrDefault(h => h.Id == c.CloneOf)?.ParentId.ToString();
        var price = Math.Max(1, c.Spec.Price);
        var flea = c.Shop.Flea && !c.Retired;
        var result = customItems.CreateItemFromClone(new NewItemFromCloneDetails
        {
            ItemTplToClone = c.CloneOf,
            NewId = c.Id,
            ParentId = source.Parent,
            NewItemName = $"medlab_{c.Id}",
            HandbookParentId = handbookParent ?? source.Parent.ToString(),
            HandbookPriceRoubles = price,
            FleaPriceRoubles = flea ? price : null,
            AddToFleaPriceDb = flea,
            Locales = new Dictionary<string, LocaleDetails>
            {
                ["en"] = new LocaleDetails { Name = c.Name, ShortName = c.ShortName, Description = c.Description },
            },
        }, Assembly.GetExecutingAssembly());

        if (!result.Success)
        {
            logger.Warning($"[MedLab] could not create '{c.Name}': {string.Join("; ", result.Errors)}");
            return;
        }

        _createdCustom.Add(c.Id);
        if (c.Shop.Enabled && !c.Retired) AddToTrader(c);
    }

    private void AddToTrader(CustomMed c)
    {
        var trader = traders.GetTrader(c.Trader());
        if (trader == null)
        {
            logger.Warning($"[MedLab] trader {c.Shop.Trader} not found, '{c.Name}' is not on sale");
            return;
        }

        var assortId = AssortId(c.Id);
        trader.Assort.Items.RemoveAll(i => i.Id == assortId);
        trader.Assort.Items.Add(new Item
        {
            Id = assortId,
            Template = c.Id,
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = new Upd { UnlimitedCount = true, StackObjectsCount = 999999 },
        });
        trader.Assort.BarterScheme[assortId] =
        [
            [new BarterScheme { Template = Money.ROUBLES, Count = Math.Max(1, c.Shop.Price) }],
        ];
        trader.Assort.LoyalLevelItems[assortId] = Math.Clamp(c.Shop.Level, 1, 4);
    }

    // Stable across restarts so trader history in profiles keeps pointing at the same offer.
    private static string AssortId(string itemId)
    {
        var first = Convert.ToInt32(itemId[..1], 16) ^ 0xF;
        return first.ToString("x") + itemId[1..];
    }

    // ----- writing specs into the live database (runs last, after other mods) -----

    public void ApplyAll()
    {
        BuildCatalog();

        var edited = 0;
        var scaled = 0;
        var buffs = globals.Configuration.Health.Effects.Stimulator.Buffs;
        foreach (var item in _catalog.Values.ToList())
        {
            ItemSpec? spec = null;
            if (item.IsCustom)
            {
                spec = FindCustom(item.Id)?.Spec;
            }
            else if (Config.Items.TryGetValue(item.Id, out var own))
            {
                spec = own;
                edited++;
            }
            else if (!Config.Global.IsNeutral)
            {
                spec = Scale(item);
                scaled++;
            }

            if (spec == null) continue;
            if (!templates.Items.TryGetValue(item.Id, out var template) || template.Properties == null) continue;
            try
            {
                Write(template, item, spec, buffs);
            }
            catch (Exception ex)
            {
                logger.Warning($"[MedLab] could not apply '{item.Name}': {ex.Message}");
            }
        }

        var slots = Config.Effects.Count(e => e.Enabled);
        logger.Info($"[MedLab] {edited} hand-edited, {scaled} scaled by the global tweaks, {Config.Custom.Count(c => !c.Retired)} custom meds, {slots} custom effects");
    }

    private void Write(TemplateItem template, CatalogItem item, ItemSpec spec, Dictionary<string, List<StimulatorBuff>> buffs)
    {
        var p = template.Properties!;
        p.MedUseTime = Math.Max(0, spec.UseTime);
        p.MaxHpResource = Math.Max(0, spec.Capacity);
        p.HpResourceRate = Math.Max(0, spec.HealRate);
        if (spec.Weight > 0) p.Weight = spec.Weight;

        var damage = new Dictionary<DamageEffectType, EffectsDamageProperties>();
        foreach (var c in spec.Cures)
        {
            if (!Enum.TryParse<DamageEffectType>(c.Effect, out var type)) continue;
            damage[type] = new EffectsDamageProperties
            {
                Cost = Math.Max(0, c.Cost),
                Delay = Math.Max(0, c.Delay),
                Duration = Math.Max(0, c.Duration),
                FadeOut = Math.Max(0, c.FadeOut),
                HealthPenaltyMin = type == DamageEffectType.DestroyedPart ? Math.Clamp(c.PenaltyMin, 0, 100) : null,
                HealthPenaltyMax = type == DamageEffectType.DestroyedPart ? Math.Clamp(Math.Max(c.PenaltyMin, c.PenaltyMax), 0, 100) : null,
            };
        }

        p.EffectsDamage = damage;

        var health = new Dictionary<HealthFactor, EffectsHealthProperties>();
        foreach (var g in spec.Gains)
        {
            if (!Enum.TryParse<HealthFactor>(g.Factor, out var factor) || Math.Abs(g.Value) < 0.0001) continue;
            health[factor] = new EffectsHealthProperties
            {
                Value = g.Value,
                Delay = Math.Abs(g.Delay) < 0.0001 ? null : g.Delay,
                Duration = Math.Abs(g.Duration) < 0.0001 ? null : g.Duration,
            };
        }

        p.EffectsHealth = health;

        if (spec.Buffs.Count == 0)
        {
            if (item.IsCustom || Config.Items.ContainsKey(item.Id)) p.StimulatorBuffs = "";
        }
        else
        {
            var group = p.StimulatorBuffs;
            if (string.IsNullOrEmpty(group) || _sharedGroups.Contains(group)) group = $"MedLab_{item.Id}";
            p.StimulatorBuffs = group;
            buffs[group] = spec.Buffs.Select(b => new StimulatorBuff
            {
                BuffType = b.Type,
                SkillName = b.Skill ?? "",
                Value = b.Value,
                Duration = Math.Max(0, b.Duration),
                Delay = Math.Max(0, b.Delay),
                Chance = Math.Clamp(b.Chance, 0, 1),
                AbsoluteValue = b.Absolute,
                AppliesTo = b.AppliesTo ?? new List<string>(),
                ApplyToRole = b.ApplyToRole!,
                ApplyToSide = b.ApplyToSide!,
            }).ToList();
        }

        if (spec.Price > 0 && Math.Abs(spec.Price - item.Base.Price) >= 0.5)
        {
            var entry = templates.Handbook.Items.FirstOrDefault(h => h.Id == item.Id);
            if (entry != null) entry.Price = spec.Price;
            templates.Prices[item.Id] = spec.Price;
        }
    }

    // ----- what the game client needs -----

    public ClientPayload BuildClientPayload()
    {
        var payload = new ClientPayload();
        foreach (var e in Config.Effects)
        {
            payload.Slots.Add(new ClientSlot
            {
                Slot = e.Slot,
                Enabled = e.Enabled,
                Name = e.Name,
                Description = e.Description,
                Color = e.Color,
                Icon = e.Icon,
                Severity = e.Severity,
                Loop = e.Loop,
                Kind = e.Kind,
                Health = e.Health,
                Energy = e.Energy,
                Hydration = e.Hydration,
                Duration = e.Duration,
                Delay = e.Delay,
                Residue = e.Residue,
                Strength = e.Strength,
                Skills = new Dictionary<string, int>(e.Skills),
                InvalidatedBy = new List<string>(e.InvalidatedBy),
            });
        }

        var live = Config.Effects.Where(e => e.Enabled).Select(e => e.Slot).ToHashSet();
        void Add(string id, ItemSpec spec)
        {
            var grants = spec.Grants.Where(g => live.Contains(g.Slot) && g.Chance > 0)
                .Select(g => new ClientGrant { Slot = g.Slot, Chance = g.Chance }).ToList();
            if (grants.Count > 0) payload.Grants[id] = grants;
        }

        foreach (var (id, spec) in Config.Items) Add(id, spec);
        foreach (var c in Config.Custom.Where(c => !c.Retired)) Add(c.Id, c.Spec);
        return payload;
    }

    // ----- helpers for the page -----

    public int CustomEffectUsers(int slot) =>
        Config.Items.Values.Count(s => s.Grants.Any(g => g.Slot == slot))
        + Config.Custom.Count(c => !c.Retired && c.Spec.Grants.Any(g => g.Slot == slot));

    public IEnumerable<string> CustomEffectUserNames(int slot)
    {
        foreach (var (id, spec) in Config.Items)
            if (spec.Grants.Any(g => g.Slot == slot))
                yield return Find(id)?.Name ?? id;
        foreach (var c in Config.Custom)
            if (!c.Retired && c.Spec.Grants.Any(g => g.Slot == slot))
                yield return c.Name;
    }

    public void RemoveGrantsFor(int slot)
    {
        foreach (var spec in Config.Items.Values) spec.Grants.RemoveAll(g => g.Slot == slot);
        foreach (var c in Config.Custom) c.Spec.Grants.RemoveAll(g => g.Slot == slot);
    }
}

internal static class CustomMedExtensions
{
    public static string Trader(this CustomMed c) => string.IsNullOrWhiteSpace(c.Shop.Trader) ? TraderIds.Therapist : c.Shop.Trader;
}

public sealed class ClientPayload
{
    [JsonPropertyName("slots")] public List<ClientSlot> Slots { get; set; } = new();
    [JsonPropertyName("grants")] public Dictionary<string, List<ClientGrant>> Grants { get; set; } = new();
}

public sealed class ClientGrant
{
    [JsonPropertyName("slot")] public int Slot { get; set; }
    [JsonPropertyName("chance")] public double Chance { get; set; }
}

public sealed class ClientSlot
{
    [JsonPropertyName("slot")] public int Slot { get; set; }
    [JsonPropertyName("enabled")] public bool Enabled { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("color")] public string Color { get; set; } = "";
    [JsonPropertyName("icon")] public string Icon { get; set; } = "";
    [JsonPropertyName("severity")] public string Severity { get; set; } = "none";
    [JsonPropertyName("loop")] public bool Loop { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; } = "regen";
    [JsonPropertyName("health")] public double Health { get; set; }
    [JsonPropertyName("energy")] public double Energy { get; set; }
    [JsonPropertyName("hydration")] public double Hydration { get; set; }
    [JsonPropertyName("duration")] public double Duration { get; set; }
    [JsonPropertyName("delay")] public double Delay { get; set; }
    [JsonPropertyName("residue")] public double Residue { get; set; }
    [JsonPropertyName("strength")] public double Strength { get; set; } = 1;
    [JsonPropertyName("skills")] public Dictionary<string, int> Skills { get; set; } = new();
    [JsonPropertyName("invalidatedBy")] public List<string> InvalidatedBy { get; set; } = new();
}
