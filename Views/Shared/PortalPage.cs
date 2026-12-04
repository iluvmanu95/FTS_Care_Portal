using FTS_Care_Portal.Models;
using FTS_Care_Portal.Services;
using Microsoft.AspNetCore.Components;
using Radzen;

namespace FTS_Care_Portal.Views.Shared;

public abstract class PortalPage : ComponentBase
{
    [Inject] protected PortalService Portal { get; set; } = default!;
    [Inject] protected DialogService Dialog { get; set; } = default!;
    [Inject] protected NotificationService Notification { get; set; } = default!;
    [Inject] protected NavigationManager Navigation { get; set; } = default!;
    [CascadingParameter] private Action<PortalView>? OnViewChanged { get; set; }
    protected PortalView? View { get; private set; }

    protected override Task OnInitializedAsync() => Refresh();

    protected async Task Refresh()
    {
        View = await Portal.View();
        if (View is null)
            Navigation.NavigateTo("/login", forceLoad: true);
        else
            OnViewChanged?.Invoke(View);
    }

    protected async Task Open<T>(string title, Dictionary<string, object?>? parameters = null) where T : ComponentBase
    {
        View = await Portal.View();
        if (View is null)
        {
            Navigation.NavigateTo("/login", forceLoad: true);
            return;
        }
        await Dialog.OpenAsync<T>(title, parameters, new DialogOptions { Width = "min(720px, calc(100% - 24px))" });
        await Refresh();
    }

    protected void Report(string message, bool error = false) =>
        Notification.Notify(error ? NotificationSeverity.Error : NotificationSeverity.Success, message);

    protected string Project(string code) => View?.Services.FirstOrDefault(s => s.Code == code)?.Project ?? code;
    protected string Company(string code) => View?.Customers.FirstOrDefault(c => c.Code == code)?.Name ?? code;
    protected string Person(Guid id) => View?.Users.FirstOrDefault(u => u.Id == id)?.Name ?? "—";
}
