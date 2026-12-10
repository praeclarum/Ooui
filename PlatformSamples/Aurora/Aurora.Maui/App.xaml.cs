using Aurora.Maui.Views;
using Microsoft.Maui.Controls;

namespace Aurora.Maui;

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
        // The pages draw their own headers, so the navigation bar stays hidden (NavigationPage.HasNavigationBar).
        return new Window(new NavigationPage(services.GetRequiredService<ExplorePage>()));
    }
}
