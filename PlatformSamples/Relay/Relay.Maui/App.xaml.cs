using Microsoft.Maui.Controls;
using Relay.Core;

namespace Relay.Maui;

public partial class App : Application
{
    readonly IServiceProvider services;

    public App(IServiceProvider services)
    {
        this.services = services;
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // The saved theme applies from the start, whichever page the app opens on.
        services.GetRequiredService<IThemeService>().Apply(services.GetRequiredService<ISettingsService>().Current.Theme);
        return new(services.GetRequiredService<RelayShell>()) { Title = "Relay" };
    }
}
