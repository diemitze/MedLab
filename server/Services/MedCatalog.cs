using MedLab.Models;

namespace MedLab.Services;

public enum MedKind
{
    Medkit,
    Medical,
    Drug,
    Stim,
}

public sealed class CatalogItem
{
    public string Id { get; init; } = "";
    public string Name { get; set; } = "";
    public string ShortName { get; set; } = "";
    public string Description { get; set; } = "";
    public MedKind Kind { get; init; }
    public bool IsCustom { get; init; }
    public bool Pending { get; set; }
    public string? CloneOf { get; init; }
    public string? BuffGroup { get; init; }
    public ItemSpec Base { get; init; } = new();
}

public sealed record KindInfo(MedKind Kind, string Key, string Title, string Blurb, string Color, string Icon);

public static class Kinds
{
    public const string MedkitId = "5448f39d4bdc2d0a728b4568";
    public const string MedicalId = "5448f3ac4bdc2dce718b4569";
    public const string DrugsId = "5448f3a14bdc2d27728b4569";
    public const string StimId = "5448f3a64bdc2d60728b456a";

    public static readonly KindInfo[] All =
    [
        new(MedKind.Medkit, "medkits", "Medkits", "Heal over time from a pool of HP", "#E5484D", "Medkit"),
        new(MedKind.Medical, "medical", "Bandages & surgery", "Bandages, splints, tourniquets and surgical kits", "#F5A524", "Bandage"),
        new(MedKind.Drug, "drugs", "Painkillers & drugs", "Pills, balms and quick painkiller shots", "#7C8CFF", "Pill"),
        new(MedKind.Stim, "stims", "Stimulators", "Injectors with timed buffs and side effects", "#2EC4B6", "Syringe"),
    ];

    public static KindInfo Info(MedKind kind) => All.First(k => k.Kind == kind);

    public static MedKind? FromParent(string parentId) => parentId switch
    {
        MedkitId => MedKind.Medkit,
        MedicalId => MedKind.Medical,
        DrugsId => MedKind.Drug,
        StimId => MedKind.Stim,
        _ => null,
    };
}

// What the game calls each thing, so the page can speak plainly.
public static class Names
{
    public static readonly string[] CureEffects =
    [
        "HeavyBleeding", "LightBleeding", "Fracture", "Contusion", "Pain", "Intoxication",
        "LethalIntoxication", "RadExposure", "DestroyedPart",
    ];

    public static string Cure(string effect) => effect switch
    {
        "HeavyBleeding" => "Heavy bleeding",
        "LightBleeding" => "Light bleeding",
        "Fracture" => "Fracture",
        "Contusion" => "Contusion",
        "Pain" => "Painkiller (pain relief)",
        "Intoxication" => "Intoxication",
        "LethalIntoxication" => "Lethal intoxication",
        "RadExposure" => "Radiation",
        "DestroyedPart" => "Blacked-out limb (surgery)",
        _ => effect,
    };

    public static string CureShort(string effect) => effect switch
    {
        "HeavyBleeding" => "Heavy bleed",
        "LightBleeding" => "Light bleed",
        "Fracture" => "Fracture",
        "Contusion" => "Contusion",
        "Pain" => "Pain relief",
        "Intoxication" => "Toxin",
        "LethalIntoxication" => "Lethal toxin",
        "RadExposure" => "Radiation",
        "DestroyedPart" => "Surgery",
        _ => effect,
    };

    public static string CureColor(string effect) => effect switch
    {
        "HeavyBleeding" => "#E5484D",
        "LightBleeding" => "#F76B6F",
        "Fracture" => "#F5A524",
        "Contusion" => "#B28CFF",
        "Pain" => "#7C8CFF",
        "Intoxication" => "#8BC34A",
        "LethalIntoxication" => "#689F38",
        "RadExposure" => "#D4E157",
        "DestroyedPart" => "#FF8A65",
        _ => "#9AA4AE",
    };

    public static readonly string[] GainFactors = ["Energy", "Hydration", "Health"];

    public static readonly string[] BuffTypes =
    [
        "SkillRate", "HealthRate", "EnergyRate", "HydrationRate", "StaminaRate", "MaxStamina", "WeightLimit",
        "DamageModifier", "HandsTremor", "QuantumTunnelling", "ContusionBlur", "ContusionWiggle", "Pain",
        "StomachBloodloss", "RemoveNegativeEffects", "RemoveAllBuffs", "RemoveAllBloodLosses",
        "LightBleeding", "HeavyBleeding", "Fracture", "Contusion", "Antidote", "BodyTemperature",
        "UnknownToxin", "LethalToxin", "FrostbiteBuff",
    ];

    public static string Buff(string type) => type switch
    {
        "SkillRate" => "Skill level",
        "HealthRate" => "Health regen per second",
        "EnergyRate" => "Energy per second",
        "HydrationRate" => "Hydration per second",
        "StaminaRate" => "Stamina regen",
        "MaxStamina" => "Max stamina",
        "WeightLimit" => "Weight limit",
        "DamageModifier" => "Damage taken",
        "HandsTremor" => "Hand tremor",
        "QuantumTunnelling" => "Tunnel vision",
        "ContusionBlur" => "Contusion blur",
        "ContusionWiggle" => "Contusion wiggle",
        "Pain" => "Pain",
        "StomachBloodloss" => "Stomach blood loss",
        "RemoveNegativeEffects" => "Cure all negative effects",
        "RemoveAllBuffs" => "Remove all buffs",
        "RemoveAllBloodLosses" => "Stop all bleeding",
        "LightBleeding" => "Cause light bleed",
        "HeavyBleeding" => "Cause heavy bleed",
        "Fracture" => "Cause fracture",
        "Contusion" => "Cause contusion",
        "Antidote" => "Antidote",
        "BodyTemperature" => "Body temperature",
        "UnknownToxin" => "Unknown toxin",
        "LethalToxin" => "Lethal toxin",
        "FrostbiteBuff" => "Frostbite",
        _ => type,
    };

    // Buff types whose Value actually means something to the game.
    public static bool BuffUsesValue(string type) => type is "SkillRate" or "HealthRate" or "EnergyRate"
        or "HydrationRate" or "StaminaRate" or "MaxStamina" or "WeightLimit" or "DamageModifier";

    public static readonly string[] Skills =
    [
        "Endurance", "Strength", "Vitality", "Health", "StressResistance", "Metabolism", "Immunity",
        "Perception", "Intellect", "Attention", "Charisma", "Memory", "MagDrills", "Pistol", "Revolver",
        "SMG", "Assault", "Shotgun", "Sniper", "LMG", "HMG", "Launcher", "Throwing", "Melee", "DMR",
        "DrawMaster", "AimMaster", "RecoilControl", "TroubleShooting", "Sniping", "CovertMovement",
        "ProneMovement", "FirstAid", "FieldMedicine", "Surgery", "LightVests", "HeavyVests",
        "WeaponModding", "AdvancedModding", "NightOps", "SilentOps", "Lockpicking", "Search",
        "WeaponTreatment", "Crafting", "HideoutManagement",
    ];

    public static string Skill(string id) => id switch
    {
        "StressResistance" => "Stress resistance",
        "MagDrills" => "Mag drills",
        "TroubleShooting" => "Troubleshooting",
        "CovertMovement" => "Covert movement",
        "ProneMovement" => "Prone movement",
        "FirstAid" => "First aid",
        "FieldMedicine" => "Field medicine",
        "LightVests" => "Light vests",
        "HeavyVests" => "Heavy vests",
        "WeaponModding" => "Weapon modding",
        "AdvancedModding" => "Advanced modding",
        "NightOps" => "Night ops",
        "SilentOps" => "Silent ops",
        "WeaponTreatment" => "Weapon treatment",
        "HideoutManagement" => "Hideout management",
        "RecoilControl" => "Recoil control",
        "DrawMaster" => "Draw master",
        "AimMaster" => "Aim master",
        _ => id,
    };

    public static readonly (string Key, string Label)[] Invalidators =
    [
        ("painkiller", "A painkiller starts"),
        ("pain", "Pain starts"),
        ("fracture", "A fracture happens"),
        ("bleeding", "Any bleeding starts"),
        ("heavybleeding", "A heavy bleed starts"),
        ("contusion", "A contusion starts"),
        ("intoxication", "Intoxication starts"),
    ];
}
