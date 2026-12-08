using Microsoft.Extensions.DependencyInjection.Extensions;
using Relay.Core;
using Relay.Maui.Views;
using Relay.ViewModels;

namespace Relay.Maui;

public static class RelayAppServices
{
    public static IServiceCollection AddRelayApp(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IClock, SystemClock>();
        services.TryAddSingleton<IAgentService, AgentService>();
        services.TryAddSingleton<ICustomerService, CustomerService>();
        services.TryAddSingleton<ITicketService, TicketService>();
        services.TryAddSingleton<ISettingsService, SettingsService>();
        services.TryAddSingleton<IDialogService, MauiDialogService>();
        services.TryAddSingleton<IThemeService, MauiThemeService>();
        services.TryAddSingleton<IRelayNavigator, RelayNavigator>();
        services.TryAddSingleton<IDeviceServices, MauiDeviceServices>();
        services.TryAddSingleton<INetworkStatus, MauiNetworkStatus>();
        services.TryAddSingleton<IAppEnvironment, MauiAppEnvironment>();
        services.TryAddSingleton<IKeyValueStore, PreferencesKeyValueStore>();

        services.TryAddSingleton<InboxViewModel>();
        services.TryAddSingleton<NewTicketViewModel>();
        services.TryAddSingleton<CustomersViewModel>();
        services.TryAddSingleton<SettingsViewModel>();
        services.TryAddTransient<TicketDetailViewModel>();
        services.TryAddTransient<CustomerDetailViewModel>();

        services.TryAddSingleton<RelayShell>();
        services.TryAddSingleton<InboxPage>();
        services.TryAddSingleton<NewTicketPage>();
        services.TryAddSingleton<CustomersPage>();
        services.TryAddSingleton<SettingsPage>();
        services.TryAddTransient<TicketPage>();
        services.TryAddTransient<CustomerPage>();
        return services;
    }
}

/// <summary>Opens pages on the stack of the tab the agent is in.</summary>
public sealed class RelayNavigator(IServiceProvider services) : IRelayNavigator
{
    RelayShell? Shell => Application.Current?.Windows.FirstOrDefault()?.Page as RelayShell;
    INavigation? Current => (Shell?.CurrentPage as NavigationPage)?.Navigation;

    public async Task OpenTicketAsync(int number)
    {
        var ticket = services.GetRequiredService<ITicketService>().Find(number);
        if (ticket is null || Current is not { } navigation)
            return;
        var page = services.GetRequiredService<TicketPage>();
        page.ViewModel.Load(ticket);
        await navigation.PushAsync(page);
    }

    public async Task OpenCustomerAsync(string customerId)
    {
        var customer = services.GetRequiredService<ICustomerService>().Find(customerId);
        if (customer is null || Current is not { } navigation)
            return;
        var page = services.GetRequiredService<CustomerPage>();
        page.ViewModel.Load(customer);
        await navigation.PushAsync(page);
    }

    public async Task ShowInboxAsync()
    {
        if (Shell is not { } shell)
            return;
        shell.CurrentPage = shell.Inbox;
        await shell.Inbox.PopToRootAsync();
    }

    public async Task BackAsync()
    {
        if (Current is { NavigationStack.Count: > 1 } navigation)
            await navigation.PopAsync();
    }
}

/// <summary>Shows the view models' dialogs on the current page with DisplayAlertAsync and DisplayActionSheetAsync.</summary>
public sealed class MauiDialogService : IDialogService
{
    static Page? Page => Application.Current?.Windows.FirstOrDefault()?.Page;

    public Task AlertAsync(string title, string message, string accept = "OK") =>
        Page?.DisplayAlertAsync(title, message, accept) ?? Task.CompletedTask;

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) =>
        Page?.DisplayAlertAsync(title, message, accept, cancel) ?? Task.FromResult(false);

    public async Task<string?> ChooseAsync(string title, string cancel, IReadOnlyList<string> options, string? destructive = null) =>
        Page is { } page ? await page.DisplayActionSheetAsync(title, cancel, destructive, options.ToArray()) : null;
}

/// <summary>Switches between the light and dark colors of every AppThemeBinding.</summary>
public sealed class MauiThemeService : IThemeService
{
    public void Apply(string theme)
    {
        if (Application.Current is { } app)
            app.UserAppTheme = theme switch
            {
                "Light" => AppTheme.Light,
                "Dark" => AppTheme.Dark,
                _ => AppTheme.Unspecified,
            };
    }
}
