using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using EFT;
using EFT.HealthSystem;
using EFTEffectManager;
using HarmonyLib;
using Newtonsoft.Json;
using SPT.Common.Http;
using UnityEngine;

namespace MedLab
{
    [BepInPlugin("com.20fpsguy.medlab", "MedLab", "1.0.0")]
    [BepInDependency("com.eft.effectmanager")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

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

        private void Awake()
        {
            Log = Logger;
            try
            {
                RegisterSlots();
                new Harmony("com.20fpsguy.medlab").PatchAll(typeof(Plugin).Assembly);
                EffectsManager.LocalEffectStarted += OnEffectStarted;
            }
            catch (Exception ex)
            {
                Log.LogError("[MedLab] setup failed: " + ex);
                return;
            }

            StartCoroutine(KeepTryingToLoad());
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

        // Effects Manager only looks on the new effect's limb, but ours sit on the head.
        private static void OnEffectStarted(Player player, IHealthEffect effect)
        {
            var type = effect.GetType();
            foreach (var slot in Slots)
            {
                if (slot.Options.InvalidatedBy.Exists(t => t.IsAssignableFrom(type)))
                    slot.Remove(player.HealthController, EBodyPart.Head);
            }
        }

        private IEnumerator KeepTryingToLoad()
        {
            for (var attempt = 0; attempt < 30; attempt++)
            {
                if (Load())
                {
                    Log.LogInfo("[MedLab] config loaded");
                    yield break;
                }

                yield return new WaitForSeconds(10f);
            }

            Log.LogWarning("[MedLab] gave up reading the server config, custom effects are off"
                           + (_lastError == null ? "" : " (last error: " + _lastError + ")"));
        }

        private static bool Load()
        {
            try
            {
                var json = RequestHandler.GetJson("/medlab/client");
                if (string.IsNullOrEmpty(json))
                {
                    _lastError ??= "empty reply";
                    return false;
                }

                var payload = JsonConvert.DeserializeObject<PayloadDto>(json);
                if (payload?.Slots == null) return false;

                foreach (var s in payload.Slots) Apply(s);
                _grants = payload.Grants ?? new Dictionary<string, List<GrantDto>>();
                return true;
            }
            catch (Exception ex)
            {
                if (_lastError == null) Log.LogWarning("[MedLab] config read failed, retrying: " + ex.Message);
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
                    stream.Read(bytes, 0, bytes.Length);

                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                    if (!ImageConversion.LoadImage(tex, bytes)) return null;
                    var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    Sprites[name] = sprite;
                    return sprite;
                }
            }
            catch (Exception ex)
            {
                Log.LogWarning("[MedLab] icon " + name + " failed: " + ex.Message);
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
            [JsonProperty("slots")] public List<SlotDto> Slots;
            [JsonProperty("grants")] public Dictionary<string, List<GrantDto>> Grants;
        }

        private sealed class GrantDto
        {
            [JsonProperty("slot")] public int Slot;
            [JsonProperty("chance")] public double Chance;
        }

        private sealed class SlotDto
        {
            [JsonProperty("slot")] public int Slot;
            [JsonProperty("enabled")] public bool Enabled;
            [JsonProperty("name")] public string Name;
            [JsonProperty("description")] public string Description;
            [JsonProperty("color")] public string Color;
            [JsonProperty("icon")] public string Icon;
            [JsonProperty("severity")] public string Severity;
            [JsonProperty("loop")] public bool Loop;
            [JsonProperty("kind")] public string Kind;
            [JsonProperty("health")] public double Health;
            [JsonProperty("energy")] public double Energy;
            [JsonProperty("hydration")] public double Hydration;
            [JsonProperty("duration")] public double Duration;
            [JsonProperty("delay")] public double Delay;
            [JsonProperty("residue")] public double Residue;
            [JsonProperty("strength")] public double Strength;
            [JsonProperty("skills")] public Dictionary<string, int> Skills;
            [JsonProperty("invalidatedBy")] public List<string> InvalidatedBy;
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
                Plugin.OnMedUsed(__instance.HealthController as ActiveHealthController, __instance.MedItem.TemplateId);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("[MedLab] grant failed: " + ex.Message);
            }
        }
    }
}
