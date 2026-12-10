using Microsoft.Maui.Controls;

namespace Relay.Maui;

public partial class App : Application
{
    readonly IServiceProvider services;

    public App(IServiceProvider services)
    {
        this.services = services;
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(services.GetRequiredService<RelayShell>()) { Title = "Relay" };
}
