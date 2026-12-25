using System.Reflection;
using MedLab.Models;

namespace MedLab.Services;

// The effect icons are embedded so the page can show exactly what the game panel will.
public static class IconSet
{
    private static readonly Dictionary<string, string> Cache = new();

    public static IReadOnlyList<string> Names => IconNames.Order;

    public static string DataUri(string name)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(name, out var cached)) return cached;

            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream($"MedLab.icons.{name}.png");
            if (stream == null) return Cache[name] = "";

            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return Cache[name] = "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
        }
    }

    // Vanilla item art from the community CDN. The page falls back to a glyph when it is unreachable.
    public static string ItemImage(string id) => $"https://assets.tarkov.dev/{id}-grid-image.webp";
}
