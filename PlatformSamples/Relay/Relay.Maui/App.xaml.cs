using Microsoft.Maui.Controls;
using Relay.Maui.Resources;

namespace Relay.Maui;

public partial class App : Application
{
    readonly IServiceProvider services;

    public App(IServiceProvider services)
    {
        this.services = services;
        InitializeComponent();
        // App-wide resources, so every page, template and dialog shares the styles and theme colors.
        Resources.MergedDictionaries.Add(new RelayStyles());
        Resources.Add("HasText", new HasTextConverter());
        Resources.Add("Not", new NotConverter());
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(services.GetRequiredService<RelayShell>()) { Title = "Relay" };
}
