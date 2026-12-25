using MedLab.Services;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Utils;

namespace MedLab.Routers;

/// <summary>/medlab/client hands the game client the custom effect slots and which items grant them.</summary>
[Injectable(TypePriority = OnLoadOrder.Preload)]
public class MedLabRoutes : StaticRouter
{
    // StaticRouter wants its routes before instance state exists, so the service arrives through a field.
    private static MedLabService? _service;
    private static JsonUtil? _json;

    public MedLabRoutes(JsonUtil json, MedLabService service)
        : base(json, BuildRoutes())
    {
        _json = json;
        _service = service;
    }

    private static List<RouteAction> BuildRoutes()
    {
        return
        [
            new RouteAction("/medlab/client",
                async (url, info, sessionId, output, cancellationToken) =>
                    await new ValueTask<string>(_json!.Serialize(_service!.BuildClientPayload()) ?? "{}")),
        ];
    }
}
