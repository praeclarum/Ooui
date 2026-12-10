using Microsoft.Maui.Controls;
using Relay.Maui.Views;

namespace Relay.Maui;

public partial class RelayShell : Shell
{
    public const string TicketRoute = "ticket";
    public const string CustomerRoute = "customer";

    public RelayShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(TicketRoute, typeof(TicketPage));
        Routing.RegisterRoute(CustomerRoute, typeof(CustomerPage));
    }
}
