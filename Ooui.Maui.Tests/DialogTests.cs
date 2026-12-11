using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ooui.Maui.Tests;

/// <summary>DisplayAlertAsync, DisplayActionSheetAsync and DisplayPromptAsync appear as HTML dialogs and complete.</summary>
[TestClass]
public sealed class DialogTests
{
    static MauiApp app = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        app = MauiApp.CreateBuilder().UseMauiApp<DialogApplication>().UseOoui().Build();
    }

    static (OouiMauiSession Session, ContentPage Page, IServiceScope Scope) Start()
    {
        var application = (IApplication)app.Services.GetService(typeof(IApplication))!;
        var scope = app.Services.CreateScope();
        var session = (OouiMauiSession)application.ToOouiElement(new MauiContext(scope.ServiceProvider));
        var window = (Microsoft.Maui.Controls.Window)application.Windows.Last();
        return (session, (ContentPage)window.Page!, scope);
    }

    static Div Overlay(OouiMauiSession session) =>
        session.Children.OfType<Div>().Single(child => child.Style["position"] is "fixed");

    static IEnumerable<Ooui.Button> Buttons(Element element) =>
        element.Children.OfType<Element>().SelectMany(child => child is Ooui.Button button ? [button] : Buttons(child));

    static IEnumerable<string> Texts(Element element) =>
        element.Children.OfType<Element>().SelectMany(child => child is Span span ? [span.Text] : Texts(child));

    [TestMethod]
    public async Task AlertShowsItsTextAndReturnsTheChoice()
    {
        var (session, page, scope) = Start();
        using (scope)
        {
            var result = page.DisplayAlertAsync("Delete #1042?", "This cannot be undone.", "Delete", "Keep");
            Assert.IsFalse(result.IsCompleted);

            var overlay = Overlay(session);
            CollectionAssert.AreEqual(new[] { "Delete #1042?", "This cannot be undone." }, Texts(overlay).ToArray());
            var buttons = Buttons(overlay).ToList();
            CollectionAssert.AreEqual(new[] { "Keep", "Delete" }, buttons.Select(button => button.Text).ToArray());

            buttons[1].Receive(Message.Event(buttons[1].Id, "click"));
            Assert.IsTrue(await result);
            Assert.IsFalse(session.Children.Contains(overlay), "The dialog closes after a choice.");
            session.Dispose();
        }
    }

    [TestMethod]
    public async Task EscapeCancelsAnActionSheet()
    {
        var (session, page, scope) = Start();
        using (scope)
        {
            var result = page.DisplayActionSheetAsync("Assign to", "Cancel", "Unassign", "Ava", "Noah");
            var overlay = Overlay(session);
            CollectionAssert.AreEqual(new[] { "Ava", "Noah", "Unassign", "Cancel" }, Buttons(overlay).Select(button => button.Text).ToArray());

            overlay.Receive(Message.Event(overlay.Id, "keydown", "Escape"));
            Assert.AreEqual("Cancel", await result);
            session.Dispose();
        }
    }

    [TestMethod]
    public async Task PromptReturnsTheTypedText()
    {
        var (session, page, scope) = Start();
        using (scope)
        {
            var result = page.DisplayPromptAsync("Rename", "New name for the view", initialValue: "Inbox");
            var overlay = Overlay(session);
            var input = overlay.Children.OfType<Div>().Single().Children.OfType<TextInput>().Single();
            Assert.AreEqual("Inbox", input.Value);

            input.Receive(Message.Event(input.Id, "change", "Urgent first"));
            var ok = Buttons(overlay).Single(button => button.Text == "OK");
            ok.Receive(Message.Event(ok.Id, "click"));
            Assert.AreEqual("Urgent first", await result);
            session.Dispose();
        }
    }

    [TestMethod]
    public void NativeControlsFollowTheAppTheme()
    {
        var (session, _, scope) = Start();
        using (scope)
        {
            var application = (Application)app.Services.GetService(typeof(IApplication))!;
            Assert.AreEqual("light", session.Style["color-scheme"]);
            application.UserAppTheme = AppTheme.Dark;
            try
            {
                Assert.AreEqual("dark", session.Style["color-scheme"]);
            }
            finally
            {
                application.UserAppTheme = AppTheme.Unspecified;
                session.Dispose();
            }
        }
    }

    [TestMethod]
    public void TapGestureRunsItsCommandFromClickAndKeyboard()
    {
        using var scope = app.Services.CreateScope();
        var context = new MauiContext(scope.ServiceProvider);
        var taps = 0;
        object? parameter = null;
        var card = new Border { Content = new Microsoft.Maui.Controls.Label { Text = "#1042" } };
        card.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(value => { taps++; parameter = value; }),
            CommandParameter = "1042",
        });
        var element = (Div)card.ToOouiElement(context);

        Assert.AreEqual("button", element.GetStringAttribute("role", ""));
        Assert.AreEqual("0", element.GetStringAttribute("tabindex", ""));
        element.Receive(Message.Event(element.Id, "click"));
        Assert.AreEqual(1, taps);
        Assert.AreEqual("1042", parameter);
        element.Receive(Message.Event(element.Id, "keydown", "Enter"));
        Assert.AreEqual(2, taps);

        card.GestureRecognizers.Clear();
        element.Receive(Message.Event(element.Id, "click"));
        Assert.AreEqual(2, taps, "A removed recognizer no longer taps.");
        Assert.IsNull(element.GetAttribute("role"));
    }

    [TestMethod]
    public void TabsShowTheirIcons()
    {
        using var scope = app.Services.CreateScope();
        var context = new MauiContext(scope.ServiceProvider);
        var tabs = new TabbedPage
        {
            Children =
            {
                new ContentPage { Title = "Inbox", IconImageSource = new FontImageSource { Glyph = "\ue0f7", FontFamily = "Lucide", Size = 18 } },
                new ContentPage { Title = "Settings" },
            },
        };
        var root = (Div)tabs.ToOouiElement(context);
        var bar = (Div)root.Children[0];
        var inbox = (Ooui.Button)bar.Children[0];
        Assert.AreEqual("\ue0f7", ((Span)inbox.Children[0]).Text);
        Assert.AreEqual("Lucide", ((Span)inbox.Children[0]).Style.FontFamily);
        Assert.AreEqual("Inbox", ((Span)inbox.Children[1]).Text);
        Assert.AreEqual("Settings", ((Ooui.Button)bar.Children[1]).Text);
    }

    [TestMethod]
    public void PickersWithABackgroundLoseTheBrowserFrame()
    {
        using var scope = app.Services.CreateScope();
        var context = new MauiContext(scope.ServiceProvider);
        var picker = new Picker { ItemsSource = new[] { "Open", "Resolved" }, BackgroundColor = Microsoft.Maui.Graphics.Colors.White };
        var select = (Select)picker.ToOouiElement(context);
        Assert.AreEqual("none", select.Style["border"]);

        var date = new DatePicker { Format = "d MMM yyyy", BackgroundColor = Microsoft.Maui.Graphics.Colors.White };
        var wrapper = (Div)date.ToOouiElement(context);
        Assert.AreEqual("none", ((Span)wrapper.Children[0]).Style["border"]);
        Assert.AreEqual("#FFFFFFFF", wrapper.Style.BackgroundColor);
    }

    sealed class DialogApplication : Application
    {
        protected override Microsoft.Maui.Controls.Window CreateWindow(IActivationState? activationState) =>
            new(new ContentPage { Content = new Microsoft.Maui.Controls.Label { Text = "Relay" } });
    }
}
