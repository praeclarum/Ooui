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

    sealed class DialogApplication : Application
    {
        protected override Microsoft.Maui.Controls.Window CreateWindow(IActivationState? activationState) =>
            new(new ContentPage { Content = new Microsoft.Maui.Controls.Label { Text = "Relay" } });
    }
}
