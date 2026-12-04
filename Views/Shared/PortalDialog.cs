using FTS_Care_Portal.Services;
using Microsoft.AspNetCore.Components;
using Radzen;

namespace FTS_Care_Portal.Views.Shared;

public abstract class PortalDialog : ComponentBase
{
    [Inject] protected PortalService Portal { get; set; } = default!;
    [Inject] protected DialogService Dialog { get; set; } = default!;
    [Inject] protected NotificationService Notification { get; set; } = default!;
    [Inject] protected NavigationManager Navigation { get; set; } = default!;
    protected string? Error { get; private set; }
    protected bool Busy { get; private set; }

    protected async Task Submit(Func<Task<string>> action, bool close = true)
    {
        if (Busy)
            return;
        Busy = true;
        Error = null;
        try
        {
            var message = await action();
            Notification.Notify(NotificationSeverity.Info, message);
            if (close)
                Dialog.Close(true);
        }
        catch (PortalException error)
        {
            Error = error.Message;
        }
        finally
        {
            Busy = false;
        }
    }
}
