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
        services.TryAddSingleton<ReportsViewModel>();
        services.TryAddTransient<TicketDetailViewModel>();
        services.TryAddTransient<CustomerDetailViewModel>();

        services.TryAddSingleton<RelayShell>();
        services.TryAddSingleton<InboxPage>();
        services.TryAddSingleton<NewTicketPage>();
        services.TryAddSingleton<CustomersPage>();
        services.TryAddSingleton<SettingsPage>();
        services.TryAddSingleton<ReportsPage>();
        services.TryAddTransient<AboutPage>();
        services.TryAddTransient<TicketPage>();
        services.TryAddTransient<CustomerPage>();
        return services;
    }
}

/// <summary>Navigates with Shell routes, so every page the agent opens has an address.</summary>
public sealed class RelayNavigator : IRelayNavigator
{
    static Task GoToAsync(string route) => Shell.Current?.GoToAsync(route) ?? Task.CompletedTask;

    public Task OpenTicketAsync(int number) => GoToAsync($"{RelayShell.TicketRoute}?number={number}");

    public Task OpenCustomerAsync(string customerId) => GoToAsync($"{RelayShell.CustomerRoute}?id={Uri.EscapeDataString(customerId)}");

    public Task ShowInboxAsync() => GoToAsync("//desk/inbox");

    public Task BackAsync() => Shell.Current is { Navigation.NavigationStack.Count: > 1 } ? GoToAsync("..") : Task.CompletedTask;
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
