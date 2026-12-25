using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using EFT;
using EFT.HealthSystem;
using EFTEffectManager;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using SPTushonka.Common.Http;
using UnityEngine;

namespace MedLab
{
    [BepInPlugin("com.20fpsguy.medlab", "MedLab", "1.0.0")]
    [BepInDependency("com.eft.effectmanager")]
    public class Plugin : BasePlugin
    {
        internal static ManualLogSource Logger;

        private static readonly Type[] Markers =
        {
            typeof(IMedLabEffect1), typeof(IMedLabEffect2), typeof(IMedLabEffect3), typeof(IMedLabEffect4),
            typeof(IMedLabEffect5), typeof(IMedLabEffect6), typeof(IMedLabEffect7), typeof(IMedLabEffect8),
        };

        private static readonly EffectRegistration[] Slots = new EffectRegistration[8];
        private static readonly Dictionary<Type, Sprite> IconCache = new Dictionary<Type, Sprite>();
        private static Dictionary<string, List<GrantDto>> _grants = new Dictionary<string, List<GrantDto>>();
        private static readonly bool[] Enabled = new bool[8];
        private static string _lastError;

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            IncludeFields = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };

        public override void Load()
        {
            Logger = Log;
            try
            {
                RegisterSlots();
                new Harmony("com.20fpsguy.medlab").PatchAll(typeof(Plugin).Assembly);
                EffectsManager.LocalEffectStarted += OnEffectStarted;
            }
            catch (Exception ex)
            {
                Logger.LogError("[MedLab] setup failed: " + ex);
                return;
            }

            if (TryLoad())
            {
                Logger.LogInfo("[MedLab] config loaded");
                return;
            }

            ClassInjector.RegisterTypeInIl2Cpp<ConfigLoader>();
            AddComponent<ConfigLoader>();
        }

        // Type codes follow registration order, so all eight slots are registered up front
        // whether or not they are switched on. Everyone in a Fika raid needs the same set.
        private static void RegisterSlots()
        {
            Slots[0] = Reg<MedLabEffect1, Network.MedLabEffect1>();
            Slots[1] = Reg<MedLabEffect2, Network.MedLabEffect2>();
            Slots[2] = Reg<MedLabEffect3, Network.MedLabEffect3>();
            Slots[3] = Reg<MedLabEffect4, Network.MedLabEffect4>();
            Slots[4] = Reg<MedLabEffect5, Network.MedLabEffect5>();
            Slots[5] = Reg<MedLabEffect6, Network.MedLabEffect6>();
            Slots[6] = Reg<MedLabEffect7, Network.MedLabEffect7>();
            Slots[7] = Reg<MedLabEffect8, Network.MedLabEffect8>();
        }

        private static EffectRegistration Reg<TActive, TNet>() where TActive : ActiveHealthController.Effect, new()
        {
            return EffectsManager.RegisterEffect<TActive>(typeof(Plugin).Assembly, new EffectOptions
            {
                DisplayName = typeof(TActive).Name,
                PersistAcrossRaids = false,
                NetworkEffectType = typeof(TNet),
            });
        }

        // Effects Manager 2.0.0 checks InvalidatedBy against managed types, which never match on IL2CPP.
        private static void OnEffectStarted(Player player, IHealthEffect effect)
        {
            try
            {
                var native = IL2CPP.il2cpp_object_get_class(((Il2CppObjectBase)(object)effect).Pointer);
                foreach (var slot in Slots)
                {
                    foreach (var type in slot.Options.InvalidatedBy)
                    {
                        var wanted = IL2CPP.il2cpp_class_from_system_type(Il2CppType.From(type).Pointer);
                        if (!IL2CPP.il2cpp_class_is_assignable_from(wanted, native)) continue;
                        // Ours sit on the head, whichever limb the new effect is on.
                        slot.Remove(player.HealthController, EBodyPart.Head);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning("[MedLab] could not end an effect early: " + ex.Message);
            }
        }

        internal static void GiveUp() =>
            Logger.LogWarning("[MedLab] gave up reading the server config, custom effects are off"
                              + (_lastError == null ? "" : " (last error: " + _lastError + ")"));

        internal static bool TryLoad()
        {
            try
            {
                var json = RequestHandler.GetJson("/medlab/client");
                if (string.IsNullOrEmpty(json))
                {
                    _lastError ??= "empty reply";
                    return false;
                }

                var payload = JsonSerializer.Deserialize<PayloadDto>(json, Json);
                if (payload?.Slots == null) return false;

                foreach (var s in payload.Slots) Apply(s);
                _grants = payload.Grants ?? new Dictionary<string, List<GrantDto>>();
                return true;
            }
            catch (Exception ex)
            {
                if (_lastError == null) Logger.LogWarning("[MedLab] config read failed, retrying: " + ex.Message);
                _lastError = ex.Message;
                return false;
            }
        }

        private static void Apply(SlotDto s)
        {
            var i = s.Slot - 1;
            if (i < 0 || i >= Slots.Length) return;

            Enabled[i] = s.Enabled;
            var o = Slots[i].Options;

            o.DisplayName = string.IsNullOrWhiteSpace(s.Name) ? "Custom effect " + s.Slot : s.Name;
            o.NameColor = ParseColor(s.Color);
            o.Description = (s.Description ?? "").Replace("\\n", "\n");

            o.Severity = s.Severity == "critical" ? EffectSeverity.Critical
                : s.Severity == "mild" ? EffectSeverity.Mild
                : EffectSeverity.None;
            o.SeverityLoop = s.Loop;

            o.DelayTime = (float)Math.Max(0, s.Delay);
            o.WorkTime = (float)Math.Max(0, s.Duration);
            o.ResidueTime = (float)Math.Max(0, s.Residue);
            o.Strength = (float)Math.Max(0.1, s.Strength);

            o.EffectKind = s.Kind == "loss" ? 1f : 0f;
            o.HealthRegenPerSecond = (float)s.Health;
            o.EnergyDrainPerSecond = (float)s.Energy;
            o.HydrationDrainPerSecond = (float)s.Hydration;

            o.SkillBuffs.Clear();
            if (s.Skills != null)
            {
                foreach (var kv in s.Skills)
                {
                    if (kv.Value != 0 && Enum.TryParse(kv.Key, out ESkillId id)) o.SkillBuffs[id] = kv.Value;
                }
            }

            o.InvalidatedBy.Clear();
            if (s.InvalidatedBy != null)
            {
                foreach (var key in s.InvalidatedBy)
                {
                    var t = InvalidatorType(key);
                    if (t != null && !o.InvalidatedBy.Contains(t)) o.InvalidatedBy.Add(t);
                }
            }

            var sprite = LoadIcon(s.Icon);
            if (sprite != null) IconStore.RegisterIcon(Markers[i], sprite);
        }

        private static Type InvalidatorType(string key)
        {
            switch (key)
            {
                case "painkiller": return typeof(IPainKiller);
                case "pain": return typeof(IPain);
                case "fracture": return typeof(IFracture);
                case "bleeding": return typeof(IBleeding);
                case "heavybleeding": return typeof(IHeavyBleeding);
                case "contusion": return typeof(IContusion);
                case "intoxication": return typeof(IIntoxication);
                default: return null;
            }
        }

        private static Color? ParseColor(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return null;
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : (Color?)null;
        }

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        private static Sprite LoadIcon(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "heart";
            if (Sprites.TryGetValue(name, out var cached)) return cached;

            try
            {
                using (var stream = typeof(Plugin).Assembly.GetManifestResourceStream("MedLab.icons." + name + ".png"))
                {
                    if (stream == null) return null;
                    var bytes = new byte[stream.Length];
                    stream.ReadExactly(bytes);

                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                    if (!ImageConversion.LoadImage(tex, bytes)) return null;
                    var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    // Nothing in the game references these yet, so an unused-asset sweep would drop them.
                    tex.hideFlags = HideFlags.HideAndDontSave;
                    sprite.hideFlags = HideFlags.HideAndDontSave;
                    Sprites[name] = sprite;
                    return sprite;
                }
            }
            catch (Exception ex)
            {
                Logger.LogWarning("[MedLab] icon " + name + " failed: " + ex.Message);
                return null;
            }
        }

        internal static void OnMedUsed(ActiveHealthController controller, string templateId)
        {
            if (controller == null || string.IsNullOrEmpty(templateId)) return;
            if (!_grants.TryGetValue(templateId, out var list) || list == null) return;

            foreach (var g in list)
            {
                var i = g.Slot - 1;
                if (i < 0 || i >= Slots.Length || !Enabled[i]) continue;
                if (!EffectsManager.RollChance((int)Math.Round(g.Chance))) continue;
                Slots[i].Add(controller, EBodyPart.Head);
            }
        }

        private sealed class PayloadDto
        {
            [JsonPropertyName("slots")] public List<SlotDto> Slots;
            [JsonPropertyName("grants")] public Dictionary<string, List<GrantDto>> Grants;
        }

        private sealed class GrantDto
        {
            [JsonPropertyName("slot")] public int Slot;
            [JsonPropertyName("chance")] public double Chance;
        }

        private sealed class SlotDto
        {
            [JsonPropertyName("slot")] public int Slot;
            [JsonPropertyName("enabled")] public bool Enabled;
            [JsonPropertyName("name")] public string Name;
            [JsonPropertyName("description")] public string Description;
            [JsonPropertyName("color")] public string Color;
            [JsonPropertyName("icon")] public string Icon;
            [JsonPropertyName("severity")] public string Severity;
            [JsonPropertyName("loop")] public bool Loop;
            [JsonPropertyName("kind")] public string Kind;
            [JsonPropertyName("health")] public double Health;
            [JsonPropertyName("energy")] public double Energy;
            [JsonPropertyName("hydration")] public double Hydration;
            [JsonPropertyName("duration")] public double Duration;
            [JsonPropertyName("delay")] public double Delay;
            [JsonPropertyName("residue")] public double Residue;
            [JsonPropertyName("strength")] public double Strength;
            [JsonPropertyName("skills")] public Dictionary<string, int> Skills;
            [JsonPropertyName("invalidatedBy")] public List<string> InvalidatedBy;
        }
    }

    public sealed class ConfigLoader : MonoBehaviour
    {
        private int _attempts;
        private float _next;

        public ConfigLoader(IntPtr ptr) : base(ptr) { }

        private void Update()
        {
            if (Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 10f;

            if (Plugin.TryLoad())
            {
                Plugin.Logger.LogInfo("[MedLab] config loaded");
                enabled = false;
            }
            else if (++_attempts >= 30)
            {
                Plugin.GiveUp();
                enabled = false;
            }
        }
    }

    [HarmonyPatch(typeof(ActiveHealthController.MedEffect), nameof(ActiveHealthController.MedEffect.Residue))]
    internal static class MedUsedPatch
    {
        private static void Postfix(ActiveHealthController.MedEffect __instance)
        {
            try
            {
                if (__instance._interrupted || __instance.MedItem == null) return;
                Plugin.OnMedUsed(__instance.HealthController, __instance.MedItem.StringTemplateId);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning("[MedLab] grant failed: " + ex.Message);
            }
        }
    }
}
