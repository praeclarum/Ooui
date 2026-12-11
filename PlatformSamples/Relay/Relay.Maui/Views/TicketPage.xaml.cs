using Microsoft.Maui.Controls;
using Relay.Core;
using Relay.ViewModels;

namespace Relay.Maui.Views;

/// <summary>The "ticket" route: <c>ticket?number=1042</c>.</summary>
public partial class TicketPage : ContentPage, IQueryAttributable
{
    readonly ITicketService tickets;

    public TicketPage(TicketDetailViewModel viewModel, ITicketService tickets)
    {
        ViewModel = viewModel;
        this.tickets = tickets;
        // The page draws its own header with a back button.
        Shell.SetNavBarIsVisible(this, false);
        InitializeComponent();
        BindingContext = viewModel;
    }

    public TicketDetailViewModel ViewModel { get; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("number", out var value) && int.TryParse(value?.ToString(), out var number) && tickets.Find(number) is { } ticket)
            ViewModel.Load(ticket);
    }
}
