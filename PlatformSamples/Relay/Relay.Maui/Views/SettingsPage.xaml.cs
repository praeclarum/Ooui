using Microsoft.Maui.Controls;
using Relay.ViewModels;

namespace Relay.Maui.Views;

public partial class SettingsPage : ContentPage
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        NavigationPage.SetHasNavigationBar(this, false);
        InitializeComponent();
        BindingContext = viewModel;
    }

    public SettingsViewModel ViewModel { get; }

    async void OnAbout(object? sender, EventArgs args) => await AboutPage.ShowAsync(this);
}
