using Microsoft.Maui.Controls;
using Relay.ViewModels;

namespace Relay.Maui.Views;

public partial class NewTicketPage : ContentPage
{
    public NewTicketPage(NewTicketViewModel viewModel)
    {
        ViewModel = viewModel;
        NavigationPage.SetHasNavigationBar(this, false);
        InitializeComponent();
        BindingContext = viewModel;
    }

    public NewTicketViewModel ViewModel { get; }
}
