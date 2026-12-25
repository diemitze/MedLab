using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Web;

namespace MedLab;

// Without IModBlazorMetadata the assembly loads but the pages under Web/ never appear.
public record ModMetadata : IModMetadata, IModBlazorMetadata
{
    // Same guid as the client plugin: the Forge checks that both halves agree.
    public string ModGuid { get; init; } = "com.20fpsguy.medlab";
    public string Name { get; init; } = "MedLab";
    public string Author { get; init; } = "20fpsguy";
    public List<string>? Contributors { get; init; }
    public SemanticVersioning.Version Version { get; init; } =
        new(typeof(ModMetadata).Assembly.GetName().Version!.ToString(3));
    public SemanticVersioning.Range SptVersion { get; init; } = new("~4.1.0");
    public List<string>? Incompatibilities { get; init; }
    public Dictionary<string, SemanticVersioning.Range>? ModDependencies { get; init; }
    public string? Url { get; init; } = "";
    public bool HasPrepatcher { get; init; }
    public string License { get; init; } = "MIT";

    public string? HomePage { get; init; } = "/medlab";
    public string? HomePageDescription { get; init; } = "Tune every med, stim and bandage, or build new ones";
    public string? WWWRootUrl { get; init; } = "";
}
