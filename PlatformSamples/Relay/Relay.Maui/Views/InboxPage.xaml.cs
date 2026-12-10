using System.ComponentModel;
using Microsoft.Maui.Controls;
using Relay.ViewModels;

namespace Relay.Maui.Views;

public partial class InboxPage : ContentPage
{
    public InboxPage(InboxViewModel viewModel)
    {
        ViewModel = viewModel;
        NavigationPage.SetHasNavigationBar(this, false);
        InitializeComponent();
        // Subscribed before the bindings, so the list is cleared while it still allows multiple selection.
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        BindingContext = viewModel;
    }

    // MAUI keeps a list's SelectedItems when its SelectionMode goes back to None, so the next round
    // would start with the old rows ticked. Done means a fresh start.
    void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(InboxViewModel.IsSelecting) && !ViewModel.IsSelecting
            && this.FindByName<CollectionView>("TicketList") is { SelectedItems.Count: > 0 } list)
            list.SelectedItems.Clear();
    }

    public InboxViewModel ViewModel { get; }

    async void OnNewTicket(object? sender, EventArgs args) => await Shell.Current.GoToAsync("//desk/new");

    async void OnAbout(object? sender, EventArgs args) => await AboutPage.ShowAsync(this);
}
