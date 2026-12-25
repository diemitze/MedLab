namespace MedLab.Models;

public sealed class MedLabConfig
{
    public int Schema { get; set; } = 1;
    public GlobalTweaks Global { get; set; } = new();
    public Dictionary<string, ItemSpec> Items { get; set; } = new();
    public List<CustomMed> Custom { get; set; } = new();
    public List<EffectSlot> Effects { get; set; } = new();

    public void Normalize()
    {
        Global ??= new GlobalTweaks();
        Items ??= new();
        Custom ??= new();
        Effects ??= new();

        for (var i = 1; i <= Slots.Count; i++)
        {
            if (Effects.All(e => e.Slot != i))
                Effects.Add(EffectSlot.Blank(i));
        }

        Effects.RemoveAll(e => e.Slot < 1 || e.Slot > Slots.Count);
        Effects.Sort((a, b) => a.Slot.CompareTo(b.Slot));
    }
}

public static class Slots
{
    public const int Count = 8;
}

// Multipliers over vanilla. Items edited by hand ignore them.
public sealed class GlobalTweaks
{
    public double UseTime { get; set; } = 1;
    public double Capacity { get; set; } = 1;
    public double HealRate { get; set; } = 1;
    public double CureCost { get; set; } = 1;
    public double StimDuration { get; set; } = 1;
    public double StimStrength { get; set; } = 1;
    public double PainkillerDuration { get; set; } = 1;

    public bool IsNeutral =>
        Same(UseTime) && Same(Capacity) && Same(HealRate) && Same(CureCost)
        && Same(StimDuration) && Same(StimStrength) && Same(PainkillerDuration);

    private static bool Same(double v) => Math.Abs(v - 1) < 0.0001;

    public GlobalTweaks Clone() => (GlobalTweaks)MemberwiseClone();
}

public sealed class ItemSpec
{
    public double UseTime { get; set; }
    public int Capacity { get; set; }
    public double HealRate { get; set; }
    public double Weight { get; set; }
    public double Price { get; set; }
    public List<CureSpec> Cures { get; set; } = new();
    public List<GainSpec> Gains { get; set; } = new();
    public List<BuffSpec> Buffs { get; set; } = new();
    public List<GrantSpec> Grants { get; set; } = new();

    public ItemSpec Clone() => new()
    {
        UseTime = UseTime,
        Capacity = Capacity,
        HealRate = HealRate,
        Weight = Weight,
        Price = Price,
        Cures = Cures.Select(c => c.Clone()).ToList(),
        Gains = Gains.Select(g => g.Clone()).ToList(),
        Buffs = Buffs.Select(b => b.Clone()).ToList(),
        Grants = Grants.Select(g => g.Clone()).ToList(),
    };

    public bool SameAs(ItemSpec other)
    {
        const double eps = 0.0001;
        return Math.Abs(UseTime - other.UseTime) < eps
               && Capacity == other.Capacity
               && Math.Abs(HealRate - other.HealRate) < eps
               && Math.Abs(Weight - other.Weight) < eps
               && Math.Abs(Price - other.Price) < 0.5
               && ListSame(Cures, other.Cures, (a, b) => a.SameAs(b))
               && ListSame(Gains, other.Gains, (a, b) => a.SameAs(b))
               && ListSame(Buffs, other.Buffs, (a, b) => a.SameAs(b))
               && ListSame(Grants, other.Grants, (a, b) => a.SameAs(b));
    }

    private static bool ListSame<T>(List<T> a, List<T> b, Func<T, T, bool> same)
    {
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
            if (!same(a[i], b[i])) return false;
        return true;
    }
}

// One thing a med cures when it is used. Keys match the game's DamageEffectType names.
public sealed class CureSpec
{
    public string Effect { get; set; } = "";
    public double Cost { get; set; }
    public double Delay { get; set; }
    public double Duration { get; set; }
    public double FadeOut { get; set; }
    public double PenaltyMin { get; set; }
    public double PenaltyMax { get; set; }

    public CureSpec Clone() => (CureSpec)MemberwiseClone();

    public bool SameAs(CureSpec o) =>
        Effect == o.Effect && Near(Cost, o.Cost) && Near(Delay, o.Delay) && Near(Duration, o.Duration)
        && Near(FadeOut, o.FadeOut) && Near(PenaltyMin, o.PenaltyMin) && Near(PenaltyMax, o.PenaltyMax);

    private static bool Near(double a, double b) => Math.Abs(a - b) < 0.0001;
}

// Energy or hydration pushed when the item is used (negative drains).
public sealed class GainSpec
{
    public string Factor { get; set; } = "";
    public double Value { get; set; }
    public double Delay { get; set; }
    public double Duration { get; set; }

    public GainSpec Clone() => (GainSpec)MemberwiseClone();

    public bool SameAs(GainSpec o) =>
        Factor == o.Factor && Math.Abs(Value - o.Value) < 0.0001 && Math.Abs(Delay - o.Delay) < 0.0001
        && Math.Abs(Duration - o.Duration) < 0.0001;
}

// One entry of a stimulator buff group (globals Health.Effects.Stimulator.Buffs).
public sealed class BuffSpec
{
    public string Type { get; set; } = "SkillRate";
    public string Skill { get; set; } = "";
    public double Value { get; set; }
    public double Duration { get; set; } = 60;
    public double Delay { get; set; } = 1;
    public double Chance { get; set; } = 1;
    public bool Absolute { get; set; } = true;
    public List<string>? AppliesTo { get; set; }
    public List<string>? ApplyToRole { get; set; }
    public List<string>? ApplyToSide { get; set; }

    public BuffSpec Clone()
    {
        var c = (BuffSpec)MemberwiseClone();
        c.AppliesTo = AppliesTo == null ? null : new List<string>(AppliesTo);
        c.ApplyToRole = ApplyToRole == null ? null : new List<string>(ApplyToRole);
        c.ApplyToSide = ApplyToSide == null ? null : new List<string>(ApplyToSide);
        return c;
    }

    public bool SameAs(BuffSpec o) =>
        Type == o.Type && Skill == o.Skill && Math.Abs(Value - o.Value) < 0.0001
        && Math.Abs(Duration - o.Duration) < 0.0001 && Math.Abs(Delay - o.Delay) < 0.0001
        && Math.Abs(Chance - o.Chance) < 0.0001 && Absolute == o.Absolute;
}

// Hands one of the custom effect slots to the player when the item is used.
public sealed class GrantSpec
{
    public int Slot { get; set; } = 1;
    public double Chance { get; set; } = 100;

    public GrantSpec Clone() => (GrantSpec)MemberwiseClone();

    public bool SameAs(GrantSpec o) => Slot == o.Slot && Math.Abs(Chance - o.Chance) < 0.0001;
}

public sealed class CustomMed
{
    public string Id { get; set; } = "";
    public string CloneOf { get; set; } = "";
    public string Name { get; set; } = "";
    public string ShortName { get; set; } = "";
    public string Description { get; set; } = "";
    public bool Retired { get; set; }
    public ShopSpec Shop { get; set; } = new();
    public ItemSpec Spec { get; set; } = new();
}

public sealed class ShopSpec
{
    public bool Enabled { get; set; }
    public string Trader { get; set; } = TraderIds.Therapist;
    public int Level { get; set; } = 1;
    public double Price { get; set; } = 5000;
    public bool Flea { get; set; } = true;

    public ShopSpec Clone() => (ShopSpec)MemberwiseClone();
}

public static class TraderIds
{
    public const string Prapor = "54cb50c76803fa8b248b4571";
    public const string Therapist = "54cb57776803fa99248b456e";
    public const string Skier = "58330581ace78e27b8b10cee";
    public const string Peacekeeper = "5935c25fb3acc3127c3d8cd9";
    public const string Mechanic = "5a7c2eca46aef81a7ca2145d";
    public const string Ragman = "5ac3b934156ae10c4430e83c";
    public const string Jaeger = "5c0647fdd443bc2504c2d371";

    public static readonly (string Id, string Name)[] All =
    [
        (Therapist, "Therapist"),
        (Prapor, "Prapor"),
        (Skier, "Skier"),
        (Peacekeeper, "Peacekeeper"),
        (Mechanic, "Mechanic"),
        (Ragman, "Ragman"),
        (Jaeger, "Jaeger"),
    ];
}

// One of the eight custom health effects shown on the in-raid health panel (needs Effects Manager).
public sealed class EffectSlot
{
    public int Slot { get; set; }
    public bool Enabled { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Color { get; set; } = "#FFFFFF";
    public string Icon { get; set; } = "heart";
    public string Severity { get; set; } = "none";
    public bool Loop { get; set; }
    public string Kind { get; set; } = "regen";
    public double Health { get; set; }
    public double Energy { get; set; }
    public double Hydration { get; set; }
    public double Duration { get; set; } = 60;
    public double Delay { get; set; }
    public double Residue { get; set; }
    public double Strength { get; set; } = 1;
    public Dictionary<string, int> Skills { get; set; } = new();
    public List<string> InvalidatedBy { get; set; } = new();

    public static EffectSlot Blank(int slot) => new()
    {
        Slot = slot,
        Name = $"Custom effect {slot}",
        Icon = IconNames.Order[(slot - 1) % IconNames.Order.Length],
    };

    public EffectSlot Clone()
    {
        var c = (EffectSlot)MemberwiseClone();
        c.Skills = new Dictionary<string, int>(Skills);
        c.InvalidatedBy = new List<string>(InvalidatedBy);
        return c;
    }
}

public static class IconNames
{
    public static readonly string[] Order =
    [
        "heart", "cross", "syringe", "pill", "bandage", "drop", "bolt", "flame",
        "shield", "skull", "leaf", "star", "snow", "hourglass", "fist",
    ];
}
