using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Relay.Core;

#pragma warning disable CS0618 // TableView and its cells are deprecated in MAUI, and shown here because apps still use them.

namespace Relay.Maui.Views;

public partial class AboutPage : ContentPage
{
    readonly ITicketService tickets;

    public AboutPage(IAppEnvironment environment, ITicketService tickets)
    {
        this.tickets = tickets;
        InitializeComponent();
        foreach (var detail in environment.Details)
            Details.Add(new TextCell { Text = detail.Label, Detail = detail.Value });
        // The page's InvokeDotNet calls go to DeskStatus; the JSON context keeps them working in a trimmed app.
        // MAUI's HybridWebView generator implements this call at compile time. It cannot see the x:Name field,
        // which another generator (XAML) declares, so the call goes through a variable of a declared type.
        HybridWebView status = Status;
        status.SetInvokeJavaScriptTarget(new DeskStatus(tickets), RelayJsonContext.Default);
    }

    /// <summary>Opens the page over the window.</summary>
    public static Task ShowAsync(Page from)
    {
        var services = from.Handler?.MauiContext?.Services ?? throw new InvalidOperationException("The page is not shown.");
        return from.Navigation.PushModalAsync(services.GetRequiredService<AboutPage>());
    }

    async void OnClose(object? sender, EventArgs args) => await Navigation.PopModalAsync();

    async void OnProjectTapped(object? sender, TappedEventArgs args) =>
        await Launcher.Default.OpenAsync("https://github.com/praeclarum/Ooui");

    void OnStatusMessage(object? sender, HybridWebViewRawMessageReceivedEventArgs args)
    {
        if (args.Message == "ping")
            Status.SendRawMessage($"pong: {DeskStatus.OpenTickets(tickets)} open tickets");
    }

    public const string ReleaseNotes = """
        <!DOCTYPE html>
        <html><head><meta charset="utf-8">
        <style>
          :root { color-scheme: light dark; font: 14px/1.5 system-ui, sans-serif; }
          body { margin: 16px 20px; }
          h3 { margin: 0 0 8px; font-size: 15px; }
          li { margin: 4px 0; }
          a { color: #3B5BDB; }
        </style></head>
        <body>
          <h3>Relay 2.1</h3>
          <ul>
            <li>Right-click a ticket for its actions, or use the menu bar.</li>
            <li>Drag unassigned tickets onto an agent under Reports.</li>
            <li>The inbox, tickets and customers have addresses you can bookmark.</li>
          </ul>
          <p><a href="#details" id="more">Details</a></p>
          <p id="details" hidden>Everything runs in this tab: .NET on WebAssembly renders MAUI pages with Ooui.</p>
          <script>document.getElementById('more').onclick = e => { e.preventDefault(); document.getElementById('details').hidden = false; };</script>
        </body></html>
        """;
}

/// <summary>What the hybrid page can ask the app with <c>InvokeDotNet</c>.</summary>
public sealed class DeskStatus(ITicketService tickets)
{
    public string GetDeskStatus()
    {
        var all = tickets.GetAll();
        var unassigned = all.Count(ticket => ticket.Status != TicketStatus.Resolved && ticket.AssigneeId is null);
        return $"{OpenTickets(tickets)} open tickets, {unassigned} without an agent";
    }

    internal static int OpenTickets(ITicketService tickets) =>
        tickets.GetAll().Count(ticket => ticket.Status != TicketStatus.Resolved);
}

/// <summary>Source-generated JSON for the hybrid page's calls, so they work in a trimmed WebAssembly app.</summary>
[JsonSerializable(typeof(string))]
internal sealed partial class RelayJsonContext : JsonSerializerContext;
