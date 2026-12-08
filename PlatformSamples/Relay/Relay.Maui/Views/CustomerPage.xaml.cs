using Microsoft.Maui.Controls;
using Relay.ViewModels;

namespace Relay.Maui.Views;

public partial class CustomerPage : ContentPage
{
    public CustomerPage(CustomerDetailViewModel viewModel)
    {
        ViewModel = viewModel;
        NavigationPage.SetHasNavigationBar(this, false);
        InitializeComponent();
        BindingContext = viewModel;
    }

    public CustomerDetailViewModel ViewModel { get; }
}
