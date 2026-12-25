using MedLab.Services;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace MedLab;

// Before the handbook and profiles load, after mods that add meds early.
[Injectable(TypePriority = OnLoadOrder.HandbookCallbacks - 10)]
public class MedLabItemsLoader(MedLabService service, ISptLogger<MedLabItemsLoader> logger) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            service.Load();
            service.CreateCustomItems(false);
        }
        catch (Exception ex)
        {
            logger.Error($"[MedLab] custom items failed to load: {ex}");
        }

        return Task.CompletedTask;
    }
}

// Last, so stat edits win over other mods that touch the same meds.
[Injectable(TypePriority = OnLoadOrder.PostLoad + 200000)]
public class MedLabApplyLoader(MedLabService service, ISptLogger<MedLabApplyLoader> logger) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Picks up clones of meds other mods add late.
            service.CreateCustomItems(true);
            service.ApplyAll();
        }
        catch (Exception ex)
        {
            logger.Error($"[MedLab] applying the config failed: {ex}");
        }

        return Task.CompletedTask;
    }
}
