using Microsoft.Maui.Controls;
using Relay.Maui.Views;

namespace Relay.Maui;

/// <summary>The four areas of the app as tabs; each tab keeps its own navigation stack.</summary>
public sealed class RelayShell : TabbedPage
{
    public RelayShell(InboxPage inbox, NewTicketPage newTicket, CustomersPage customers, SettingsPage settings)
    {
        Title = "Relay";
        this.SetAppThemeColor(BarBackgroundColorProperty, Color.FromArgb("#FFFFFF"), Color.FromArgb("#161D28"));
        this.SetAppThemeColor(SelectedTabColorProperty, Color.FromArgb("#3B5BDB"), Color.FromArgb("#7B93FF"));
        this.SetAppThemeColor(UnselectedTabColorProperty, Color.FromArgb("#586174"), Color.FromArgb("#9AA4B5"));
        Inbox = Tab(inbox, "Inbox", Icons.Inbox);
        NewTicket = Tab(newTicket, "New ticket", Icons.CirclePlus);
        Customers = Tab(customers, "Customers", Icons.Users);
        Settings = Tab(settings, "Settings", Icons.Settings);
    }

    public NavigationPage Inbox { get; }
    public NavigationPage NewTicket { get; }
    public NavigationPage Customers { get; }
    public NavigationPage Settings { get; }

    NavigationPage Tab(Page root, string title, string glyph)
    {
        NavigationPage.SetHasNavigationBar(root, false);
        var tab = new NavigationPage(root)
        {
            Title = title,
            IconImageSource = new FontImageSource { FontFamily = Icons.FontFamily, Glyph = glyph, Size = 18 },
        };
        Children.Add(tab);
        return tab;
    }
}
