using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Relay.Core;

#pragma warning disable CS0618 // TableView and its cells are deprecated in MAUI, and shown here because apps still use them.

namespace Relay.Maui.Views;

/// <summary>
/// About Relay, shown as a modal page: a logo drawn with shapes, formatted text with a link, the app's details in a
/// TableView, the release notes in a WebView, and a HybridWebView page (wwwroot/hybrid/index.html) that asks the app
/// for the desk's status and pings it.
/// </summary>
public sealed class AboutPage : ContentPage
{
    readonly ITicketService tickets;
    readonly HybridWebView status;

    public AboutPage(IAppEnvironment environment, ITicketService tickets)
    {
        this.tickets = tickets;
        Title = "About Relay";
        this.SetAppThemeColor(BackgroundColorProperty, Color.FromArgb("#F4F5F7"), Color.FromArgb("#0E131B"));

        var close = new Button { Text = "Close", HorizontalOptions = LayoutOptions.End };
        if (Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue("SecondaryButton", out var style) == true && style is Style secondary)
            close.Style = secondary;
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();

        var title = new Label { Text = "Relay", FontSize = 28, FontAttributes = FontAttributes.Bold };
        var credits = new Label { FontSize = 14, LineHeight = 1.4 };
        var link = new Span { Text = "Ooui", TextDecorations = TextDecorations.Underline, FontAttributes = FontAttributes.Bold };
        link.SetAppThemeColor(Span.TextColorProperty, Color.FromArgb("#3B5BDB"), Color.FromArgb("#7B93FF"));
        link.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () => await Microsoft.Maui.ApplicationModel.Launcher.Default.OpenAsync("https://github.com/Agredo/Ooui")),
        });
        credits.FormattedText = new FormattedString
        {
            Spans =
            {
                new Span { Text = "A service desk written once in " },
                new Span { Text = ".NET MAUI", FontAttributes = FontAttributes.Bold },
                new Span { Text = " and shown in the browser by " },
                link,
                new Span { Text = "." },
            },
        };

        var header = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            ColumnSpacing = 16,
        };
        header.Add(Logo(), 0, 0);
        header.Add(new VerticalStackLayout { Spacing = 4, VerticalOptions = LayoutOptions.Center, Children = { title, credits } }, 1, 0);
        header.Add(close, 2, 0);

        var details = new TableSection("This copy of Relay");
        foreach (var detail in environment.Details)
            details.Add(new TextCell { Text = detail.Label, Detail = detail.Value });
        var shortcuts = new TableSection("Shortcuts")
        {
            new TextCell { Text = "New ticket", Detail = "Alt+N" },
            new TextCell { Text = "Refresh the inbox", Detail = "Alt+R" },
            new TextCell { Text = "About Relay", Detail = "F1" },
        };
        var table = new TableView { Intent = TableIntent.Settings, Root = new TableRoot { details, shortcuts }, HeightRequest = 420 };

        var notes = new WebView
        {
            HeightRequest = 220,
            Source = new HtmlWebViewSource { Html = ReleaseNotes },
        };

        status = new HybridWebView { HybridRoot = "hybrid", DefaultFile = "index.html", HeightRequest = 170 };
        // The page's InvokeDotNet calls end up here; a hand-written invoker needs no reflection in a trimmed app.
        status.Invoker = new DeskStatusInvoker(tickets);
        status.RawMessageReceived += (_, args) =>
        {
            if (args.Message == "ping")
                status.SendRawMessage($"pong: {OpenTickets()} open tickets");
        };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(28, 24, 28, 40),
                Spacing = 20,
                MaximumWidthRequest = 760,
                Children =
                {
                    header,
                    Section("Details", table),
                    Section("What's new", notes),
                    Section("Desk status (a HybridWebView page)", status),
                },
            },
        };
    }

    int OpenTickets() => tickets.GetAll().Count(ticket => ticket.Status != TicketStatus.Resolved);

    /// <summary>Opens the page over the window.</summary>
    public static Task ShowAsync(Page from)
    {
        var services = from.Handler?.MauiContext?.Services ?? throw new InvalidOperationException("The page is not shown.");
        return from.Navigation.PushModalAsync(services.GetRequiredService<AboutPage>());
    }

    static View Section(string heading, View content)
    {
        var label = new Label { Text = heading, FontSize = 15, FontAttributes = FontAttributes.Bold };
        var card = new Border { Padding = 0, Content = content, StrokeThickness = 1, StrokeShape = new RoundRectangle { CornerRadius = 14 } };
        card.SetAppThemeColor(Border.StrokeProperty, Color.FromArgb("#E2E5EB"), Color.FromArgb("#263042"));
        card.SetAppThemeColor(BackgroundColorProperty, Color.FromArgb("#FFFFFF"), Color.FromArgb("#161D28"));
        return new VerticalStackLayout { Spacing = 8, Children = { label, card } };
    }

    // The logo: a circle and a paper plane, drawn with shapes.
    static View Logo()
    {
        var circle = new Ellipse { WidthRequest = 64, HeightRequest = 64 };
        circle.SetAppThemeColor(Shape.FillProperty, Color.FromArgb("#3B5BDB"), Color.FromArgb("#7B93FF"));
        var plane = new Microsoft.Maui.Controls.Shapes.Path
        {
            Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString("M 16 32 L 48 18 L 40 48 L 31 38 Z M 31 38 L 48 18")!,
            Fill = Colors.White,
            Stroke = Colors.White,
            StrokeThickness = 2,
            StrokeLineJoin = PenLineJoin.Round,
            WidthRequest = 64,
            HeightRequest = 64,
        };
        var logo = new Grid { WidthRequest = 64, HeightRequest = 64, VerticalOptions = LayoutOptions.Start };
        // Both in the same cell, so the plane lies on the circle.
        logo.Add(circle, 0, 0);
        logo.Add(plane, 0, 0);
        SemanticProperties.SetDescription(logo, "Relay logo");
        return logo;
    }

    const string ReleaseNotes = """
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

    /// <summary>What the hybrid page can ask the app: <c>GetDeskStatus</c>.</summary>
    sealed class DeskStatusInvoker(ITicketService tickets) : HybridWebViewInvoker(null, null)
    {
        public override Task<string?> InvokeMethodAsync(string methodName, string[]? paramJsonValues)
        {
            if (methodName != "GetDeskStatus")
                throw new InvalidOperationException($"The app has no method {methodName}.");
            var all = tickets.GetAll();
            var open = all.Count(ticket => ticket.Status != TicketStatus.Resolved);
            var unassigned = all.Count(ticket => ticket.Status != TicketStatus.Resolved && ticket.AssigneeId is null);
            var text = $"{open} open tickets, {unassigned} without an agent";
            return Task.FromResult<string?>(System.Text.Json.JsonSerializer.Serialize(text, RelayJsonContext.Default.String));
        }
    }
}

/// <summary>Source-generated JSON for the hybrid page's calls, so they work in a trimmed WebAssembly app.</summary>
[JsonSerializable(typeof(string))]
internal sealed partial class RelayJsonContext : JsonSerializerContext;
