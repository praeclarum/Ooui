using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Relay.Maui.Views;

namespace Relay.Maui;

/// <summary>
/// The app's Shell: the desk (inbox, new ticket, customers) as tabs, reports and settings beside it in the flyout.
/// Tickets and customers are routes with a query, so every page has an address: <c>//desk/inbox/ticket?number=1042</c>.
/// </summary>
public sealed class RelayShell : Shell
{
    public const string TicketRoute = "ticket";
    public const string CustomerRoute = "customer";

    public RelayShell(InboxPage inbox, NewTicketPage newTicket, CustomersPage customers, ReportsPage reports, SettingsPage settings)
    {
        Title = "Relay";
        FlyoutBehavior = FlyoutBehavior.Flyout;
        FlyoutWidth = 248;
        Routing.RegisterRoute(TicketRoute, typeof(TicketPage));
        Routing.RegisterRoute(CustomerRoute, typeof(CustomerPage));

        // The colors every Shell part takes: bar, tabs and flyout follow the app theme.
        this.SetAppThemeColor(BackgroundColorProperty, Color.FromArgb("#FFFFFF"), Color.FromArgb("#161D28"));
        this.SetAppThemeColor(TitleColorProperty, Color.FromArgb("#141B2B"), Color.FromArgb("#E6EAF2"));
        this.SetAppThemeColor(ForegroundColorProperty, Color.FromArgb("#141B2B"), Color.FromArgb("#E6EAF2"));
        this.SetAppThemeColor(TabBarBackgroundColorProperty, Color.FromArgb("#FFFFFF"), Color.FromArgb("#161D28"));
        this.SetAppThemeColor(TabBarTitleColorProperty, Color.FromArgb("#3B5BDB"), Color.FromArgb("#7B93FF"));
        this.SetAppThemeColor(TabBarUnselectedColorProperty, Color.FromArgb("#586174"), Color.FromArgb("#9AA4B5"));
        this.SetAppThemeColor(FlyoutBackgroundColorProperty, Color.FromArgb("#FFFFFF"), Color.FromArgb("#161D28"));
        FlyoutHeader = new Views.FlyoutHeader();

        var desk = new FlyoutItem { Title = "Service desk", Route = "desk", FlyoutDisplayOptions = FlyoutDisplayOptions.AsMultipleItems };
        desk.Items.Add(Content(inbox, "Inbox", "inbox", Icons.Inbox));
        desk.Items.Add(Content(newTicket, "New ticket", "new", Icons.CirclePlus));
        desk.Items.Add(Content(customers, "Customers", "customers", Icons.Users));
        Items.Add(desk);
        Items.Add(Item(reports, "Reports", "reports", Icons.ChartColumn));
        Items.Add(Item(settings, "Settings", "settings", Icons.Settings));
    }

    static ShellContent Content(Page page, string title, string? route, string glyph)
    {
        // The pages draw their own large title; the bar shows the brand instead of repeating it.
        SetTitleView(page, new BrandTitle());
        var content = new ShellContent { Title = title, Icon = Icon(glyph), Content = page };
        if (route is not null)
            content.Route = route;
        return content;
    }

    // A page of its own in the flyout. Its content keeps Shell's implicit route, which Shell leaves out of the
    // location: the address is //reports, not //reports/reports-page.
    static FlyoutItem Item(Page page, string title, string route, string glyph)
    {
        var item = new FlyoutItem { Title = title, Route = route, Icon = Icon(glyph) };
        item.Items.Add(Content(page, title, null, glyph));
        return item;
    }

    static FontImageSource Icon(string glyph) => new() { FontFamily = Icons.FontFamily, Glyph = glyph, Size = 18 };
}

/// <summary>"Relay" in the navigation bar.</summary>
sealed class BrandTitle : Label
{
    public BrandTitle()
    {
        Text = "Relay";
        FontSize = 18;
        FontAttributes = FontAttributes.Bold;
        VerticalOptions = LayoutOptions.Center;
        this.SetAppThemeColor(TextColorProperty, Color.FromArgb("#3B5BDB"), Color.FromArgb("#7B93FF"));
    }
}
