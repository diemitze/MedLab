using System.Globalization;

namespace MedLab.Web.Shared;

public static class Fmt
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Num(double v, int max = 2) =>
        Math.Round(v, max, MidpointRounding.AwayFromZero).ToString("0." + new string('#', max), Inv);

    public static string Seconds(double s)
    {
        if (s <= 0) return "0s";
        if (s < 60) return Num(s, 1) + "s";
        var m = (int)(s / 60);
        var rest = (int)Math.Round(s - m * 60);
        return rest == 0 ? $"{m}m" : $"{m}m {rest}s";
    }

    public static bool Differs(double a, double b) => Math.Abs(a - b) > 0.0001;

    public static string Money(double v) => "₽" + Math.Round(v).ToString("#,0", Inv);
}
