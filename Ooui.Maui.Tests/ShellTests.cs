using System.Diagnostics;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Ooui.Maui.Handlers;

namespace Ooui.Maui.Tests;

using MauiLabel = Microsoft.Maui.Controls.Label;

/// <summary>Shell: flyout, tabs, navigation bar, the section stacks and the URL hash.</summary>
[TestClass]
public sealed class ShellTests
{
    static MauiApp app = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        app = MauiApp.CreateBuilder().UseMauiApp<Application>().UseOoui().Build();
        Routing.RegisterRoute("shell-detail", typeof(DetailPage));
    }

    public sealed class DetailPage : ContentPage, IQueryAttributable
    {
        public DetailPage()
        {
            Title = "Detail";
            Content = new MauiLabel { Text = "Detail page" };
        }

        public string? Id { get; private set; }

        public void ApplyQueryAttributes(IDictionary<string, object> query)
        {
            Id = query.TryGetValue("id", out var id) ? id?.ToString() : null;
            ((MauiLabel)Content).Text = $"Detail {Id}";
        }
    }

    static ContentPage Page(string text, string title) => new() { Title = title, Content = new MauiLabel { Text = text } };

    static Shell CreateShell(FlyoutBehavior behavior = FlyoutBehavior.Flyout)
    {
        var shell = new Shell { FlyoutBehavior = behavior };
        var work = new FlyoutItem { Title = "Work", Route = "work" };
        work.Items.Add(new ShellContent { Title = "Inbox", Route = "inbox", Content = Page("Inbox page", "Inbox") });
        work.Items.Add(new ShellContent { Title = "Reports", Route = "reports", Content = Page("Reports page", "Reports") });
        var settings = new FlyoutItem { Title = "Settings", Route = "settings" };
        settings.Items.Add(new ShellContent { Title = "Settings", Route = "general", Content = Page("Settings page", "Settings") });
        shell.Items.Add(work);
        shell.Items.Add(settings);
        return shell;
    }

    static (Div Root, IServiceScope Scope) Render(Shell shell)
    {
        var scope = app.Services.CreateScope();
        var root = (Div)shell.ToOouiElement(new MauiContext(scope.ServiceProvider));
        return (root, scope);
    }

    static Div Part(Div root, string className) =>
        Descendants(root).OfType<Div>().First(element => element.ClassName == className);

    static IEnumerable<Element> Descendants(Element element)
    {
        foreach (var child in element.Children.OfType<Element>())
        {
            yield return child;
            foreach (var nested in Descendants(child))
                yield return nested;
        }
    }

    static Ooui.Button[] Buttons(Div part, string className) =>
        Descendants(part).OfType<Ooui.Button>().Where(button => button.ClassName == className).ToArray();

    static string PageText(Div root) => Part(root, OouiBaseStyles.ShellPageClassName).Text;

    static void Click(Element element) => element.Receive(Message.Event(element.Id, "click"));

    static void WaitUntil(Func<bool> condition, string message)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(5))
        {
            if (condition())
                return;
            Thread.Sleep(10);
        }
        Assert.Fail(message);
    }

    [TestMethod]
    public void PagesWithoutARouteStayOutOfTheAddress() =>
        Assert.AreEqual("#//desk/inbox", ShellHandler.HashOf("//desk/inbox/D_FAULT_AboutPage15", null));

    [TestMethod]
    public void TheShellShowsFlyoutTabsTitleAndPage()
    {
        var shell = CreateShell();
        var (root, scope) = Render(shell);
        using (scope)
        {
            Assert.AreEqual(OouiBaseStyles.ShellClassName, root.ClassName);
            Assert.AreEqual("flyout", root.GetAttribute("data-flyout"));
            var entries = Buttons(Part(root, OouiBaseStyles.ShellFlyoutItemsClassName), OouiBaseStyles.ShellFlyoutItemClassName);
            CollectionAssert.AreEqual(new[] { "Work", "Settings" }, entries.Select(entry => entry.Text).ToArray());
            Assert.AreEqual("true", entries[0].GetAttribute("data-checked"));

            var tabs = Buttons(Part(root, OouiBaseStyles.ShellTabBarClassName), OouiBaseStyles.ShellTabClassName);
            CollectionAssert.AreEqual(new[] { "Inbox", "Reports" }, tabs.Select(tab => tab.Text).ToArray());
            Assert.AreEqual("true", tabs[0].GetAttribute("aria-selected"));
            Assert.AreEqual("Inbox", Part(root, OouiBaseStyles.ShellTitleClassName).Text);
            Assert.AreEqual("Inbox page", PageText(root));
        }
    }

    [TestMethod]
    public void ATitleViewOnTheShellServesEveryPage()
    {
        var shell = CreateShell();
        var brand = new MauiLabel { Text = "Brand" };
        Shell.SetTitleView(shell, brand);
        var (root, scope) = Render(shell);
        using (scope)
        {
            var title = Part(root, OouiBaseStyles.ShellTitleClassName);
            Assert.IsTrue(title.Children.Contains((Ooui.Node)brand.Handler!.PlatformView!), "The Shell's title view is shown.");
            Click(Buttons(Part(root, OouiBaseStyles.ShellTabBarClassName), OouiBaseStyles.ShellTabClassName)[1]);
            WaitUntil(() => PageText(root) == "Reports page", "The second tab was not shown.");
            Assert.IsTrue(title.Children.Contains((Ooui.Node)brand.Handler!.PlatformView!), "and stays on the next page.");
        }
    }

    [TestMethod]
    public void TabsAndFlyoutEntriesNavigate()
    {
        var shell = CreateShell();
        var (root, scope) = Render(shell);
        using (scope)
        {
            Click(Buttons(Part(root, OouiBaseStyles.ShellTabBarClassName), OouiBaseStyles.ShellTabClassName)[1]);
            WaitUntil(() => PageText(root) == "Reports page", "The second tab was not shown.");
            Assert.AreEqual("Reports", shell.CurrentItem.CurrentItem.Title);

            Click(Buttons(Part(root, OouiBaseStyles.ShellFlyoutItemsClassName), OouiBaseStyles.ShellFlyoutItemClassName)[1]);
            WaitUntil(() => PageText(root) == "Settings page", "The flyout entry did not navigate.");
            Assert.AreEqual("Settings", shell.CurrentItem.Title);
            Assert.AreEqual("none", Part(root, OouiBaseStyles.ShellTabBarClassName).Style.Display, "one section: no tab bar");
            var entries = Buttons(Part(root, OouiBaseStyles.ShellFlyoutItemsClassName), OouiBaseStyles.ShellFlyoutItemClassName);
            Assert.AreEqual("true", entries[1].GetAttribute("data-checked"));
        }
    }

    [TestMethod]
    public void TheMenuButtonOpensAndClosesTheDrawer()
    {
        var shell = CreateShell();
        var (root, scope) = Render(shell);
        using (scope)
        {
            var menu = Descendants(root).OfType<Ooui.Button>().Single(button => button.ClassName == OouiBaseStyles.ShellMenuButtonClassName);
            Click(menu);
            Assert.IsTrue(shell.FlyoutIsPresented);
            Assert.AreEqual("true", root.GetAttribute("data-open"));

            Click(Part(root, OouiBaseStyles.ShellBackdropClassName));
            Assert.IsFalse(shell.FlyoutIsPresented);
            Assert.AreEqual("false", root.GetAttribute("data-open"));

            shell.FlyoutBehavior = FlyoutBehavior.Locked;
            Assert.AreEqual("locked", root.GetAttribute("data-flyout"));
        }
    }

    [TestMethod]
    public void PushedPagesGetABackButton()
    {
        var shell = CreateShell();
        var (root, scope) = Render(shell);
        using (scope)
        {
            var menu = Descendants(root).OfType<Ooui.Button>().Single(button => button.ClassName == OouiBaseStyles.ShellMenuButtonClassName);
            var navBar = Part(root, OouiBaseStyles.ShellNavBarClassName);
            var back = navBar.Children.OfType<Ooui.Button>().Single(button => button.GetAttribute("aria-label") as string == "Back");
            Assert.AreEqual("none", back.Style.Display);

            shell.Navigation.PushAsync(Page("Pushed page", "Pushed")).GetAwaiter().GetResult();
            WaitUntil(() => PageText(root) == "Pushed page", "The pushed page was not shown.");
            Assert.AreNotEqual("none", back.Style.Display);
            Assert.AreEqual("true", menu.GetAttribute("data-hidden"));
            Assert.AreEqual("Pushed", Part(root, OouiBaseStyles.ShellTitleClassName).Text);

            Click(back);
            WaitUntil(() => PageText(root) == "Inbox page", "Back did not pop the page.");
            Assert.AreEqual("false", menu.GetAttribute("data-hidden"));
        }
    }

    [TestMethod]
    public void RoutesWithQueriesReachThePageAndTheAddress()
    {
        var shell = CreateShell();
        // Shell holds Navigated back until its page has appeared in a window, as it has in an app (the session
        // creates and activates the window the same way).
        Microsoft.Maui.IWindow window = new Microsoft.Maui.Controls.Window(shell);
        window.Created();
        window.Activated();
        var (root, scope) = Render(shell);
        using (scope)
        {
            root.Receive(Message.Event("window", "hashchange", HashPayload("")));
            var hashes = new List<string>();
            root.MessageSent += message =>
            {
                if (message.TargetId == "window" && message.Key == "location.hash" && message.Value is string hash)
                    lock (hashes)
                        hashes.Add(hash);
            };

            shell.GoToAsync("shell-detail?id=7").GetAwaiter().GetResult();
            WaitUntil(() => PageText(root) == "Detail 7", "The routed page did not get its query.");

            string Last()
            {
                lock (hashes)
                    return hashes.LastOrDefault() ?? "";
            }
            // Navigated, which writes the address, comes after the page is shown.
            WaitUntil(() => Last().EndsWith("shell-detail?id=7", StringComparison.Ordinal), $"The address was not written: '{Last()}'.");
            var last = Last();
            StringAssert.StartsWith(last, "#//work/inbox/");
            StringAssert.EndsWith(last, "shell-detail?id=7");
        }
    }

    [TestMethod]
    public void AnAddressFromTheBrowserIsADeepLink()
    {
        var shell = CreateShell();
        var (root, scope) = Render(shell);
        using (scope)
        {
            // A reload of a bookmarked page: the browser's first report is the route.
            root.Receive(Message.Event("window", "hashchange", HashPayload("#//settings/general")));
            WaitUntil(() => PageText(root) == "Settings page", "The deep link was not followed.");

            // The back button of the browser: an earlier address.
            root.Receive(Message.Event("window", "hashchange", HashPayload("#//work/reports")));
            WaitUntil(() => PageText(root) == "Reports page", "The browser history was not followed.");
        }
    }

    public sealed class TemplatedInbox : ContentPage
    {
        public TemplatedInbox() { Title = "Inbox"; Content = new MauiLabel { Text = "Inbox page" }; }
    }

    public sealed class TemplatedReports : ContentPage
    {
        public TemplatedReports() { Title = "Reports"; Content = new MauiLabel { Text = "Reports page" }; }
    }

    public sealed class TemplatedSettings : ContentPage
    {
        public TemplatedSettings() { Title = "Settings"; Content = new MauiLabel { Text = "Settings page" }; }
    }

    // Pages from ContentTemplate, as a XAML Shell declares them: created when they are first shown.
    static Shell CreateTemplatedShell()
    {
        var shell = new Shell { FlyoutBehavior = FlyoutBehavior.Flyout };
        var work = new FlyoutItem { Title = "Work", Route = "work", FlyoutDisplayOptions = FlyoutDisplayOptions.AsMultipleItems };
        work.Items.Add(new ShellContent { Title = "Inbox", Route = "inbox", ContentTemplate = new DataTemplate(typeof(TemplatedInbox)) });
        work.Items.Add(new ShellContent { Title = "Reports", Route = "reports", ContentTemplate = new DataTemplate(typeof(TemplatedReports)) });
        var settings = new FlyoutItem { Title = "Settings", Route = "settings" };
        settings.Items.Add(new ShellContent { Title = "Settings", ContentTemplate = new DataTemplate(typeof(TemplatedSettings)) });
        shell.Items.Add(work);
        shell.Items.Add(settings);
        return shell;
    }

    [TestMethod]
    public void TemplatedPagesFollowADeepLinkAndKeepTheirTabs()
    {
        var shell = CreateTemplatedShell();
        Microsoft.Maui.IWindow window = new Microsoft.Maui.Controls.Window(shell);
        window.Created();
        window.Activated();
        var (root, scope) = Render(shell);
        using (scope)
        {
            WaitUntil(() => PageText(root) == "Inbox page", "The first templated page was not shown.");
            // A reload of //settings: the browser's first report is the route.
            root.Receive(Message.Event("window", "hashchange", HashPayload("#//settings")));
            WaitUntil(() => PageText(root) == "Settings page", $"The deep link was not followed: '{PageText(root)}'.");

            var entries = Buttons(Part(root, OouiBaseStyles.ShellFlyoutItemsClassName), OouiBaseStyles.ShellFlyoutItemClassName);
            Click(entries.First(entry => entry.Text?.Contains("Inbox", StringComparison.Ordinal) == true));
            WaitUntil(() => PageText(root) == "Inbox page", $"The flyout did not go back to the inbox: '{PageText(root)}'.");
            var tabs = Buttons(Part(root, OouiBaseStyles.ShellTabBarClassName), OouiBaseStyles.ShellTabClassName);
            CollectionAssert.AreEqual(new[] { "Inbox", "Reports" }, tabs.Select(tab => tab.Text).ToArray());
            Click(tabs[1]);
            WaitUntil(() => PageText(root) == "Reports page", "The second tab was not shown.");
        }
    }

    [TestMethod]
    public void HashesKeepTheQueryOfTheRequestedRoute()
    {
        Assert.AreEqual("#//inbox/ticket?number=1042", ShellHandler.HashOf("//inbox/ticket", "ticket?number=1042"));
        Assert.AreEqual("#//inbox/ticket?number=1042", ShellHandler.HashOf("//inbox/ticket", "//inbox/ticket?number=1042"));
        Assert.AreEqual("#//inbox", ShellHandler.HashOf("//inbox", "ticket?number=1042"), "a route that ended elsewhere keeps no query");
        Assert.AreEqual("#//customers", ShellHandler.HashOf("//customers", null));
        Assert.AreEqual("", ShellHandler.HashOf(null, null));
    }

    [TestMethod]
    public void NavBarAndTabBarFollowTheAttachedProperties()
    {
        var shell = CreateShell();
        var (root, scope) = Render(shell);
        using (scope)
        {
            var page = (ContentPage)((IShellContentController)shell.CurrentItem.CurrentItem.CurrentItem).GetOrCreateContent();
            page.ToolbarItems.Add(new ToolbarItem { Text = "Refresh" });
            Shell.SetTabBarIsVisible(page, false);
            Shell.SetNavBarIsVisible(page, false);

            Assert.AreEqual("none", Part(root, OouiBaseStyles.ShellTabBarClassName).Style.Display);
            Assert.AreEqual("none", Part(root, OouiBaseStyles.ShellNavBarClassName).Style.Display);
            Assert.AreEqual("Refresh", Part(root, OouiBaseStyles.ShellToolbarClassName).Text);

            Shell.SetBackgroundColor(shell, Microsoft.Maui.Graphics.Colors.Navy);
            Shell.SetNavBarIsVisible(page, true);
            Assert.AreEqual("#000080FF", root.Style["--ooui-shell-bar"]);
        }
    }

    static Newtonsoft.Json.Linq.JObject HashPayload(string hash) =>
        new(new Newtonsoft.Json.Linq.JProperty("hash", hash));
}
