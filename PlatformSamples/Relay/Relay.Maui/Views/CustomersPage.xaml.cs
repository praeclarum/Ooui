using Microsoft.Maui.Controls;
using Relay.ViewModels;

namespace Relay.Maui.Views;

public partial class CustomersPage : ContentPage
{
    public CustomersPage(CustomersViewModel viewModel)
    {
        ViewModel = viewModel;
        NavigationPage.SetHasNavigationBar(this, false);
        InitializeComponent();
        BindingContext = viewModel;
    }

    public CustomersViewModel ViewModel { get; }
}
