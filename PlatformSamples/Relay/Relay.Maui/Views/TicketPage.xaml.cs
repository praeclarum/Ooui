using Microsoft.Maui.Controls;
using Relay.ViewModels;

namespace Relay.Maui.Views;

public partial class TicketPage : ContentPage
{
    public TicketPage(TicketDetailViewModel viewModel)
    {
        ViewModel = viewModel;
        NavigationPage.SetHasNavigationBar(this, false);
        InitializeComponent();
        BindingContext = viewModel;
    }

    public TicketDetailViewModel ViewModel { get; }
}
