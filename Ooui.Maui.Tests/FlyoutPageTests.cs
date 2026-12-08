using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ooui.Maui.Tests;

using MauiLabel = Microsoft.Maui.Controls.Label;

/// <summary>FlyoutPage: flyout and detail, the drawer, and the menu button in the detail's navigation bar.</summary>
[TestClass]
public sealed class FlyoutPageTests
{
    static MauiApp app = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        app = MauiApp.CreateBuilder().UseMauiApp<Application>().UseOoui().Build();
    }

    static ContentPage Page(string text, string title) => new() { Title = title, Content = new MauiLabel { Text = text } };

    static (Div Root, IServiceScope Scope) Render(Page page)
    {
        var scope = app.Services.CreateScope();
        return ((Div)page.ToOouiElement(new MauiContext(scope.ServiceProvider)), scope);
    }

    static IEnumerable<Element> Descendants(Element element)
    {
        foreach (var child in element.Children.OfType<Element>())
        {
            yield return child;
            foreach (var nested in Descendants(child))
                yield return nested;
        }
    }

    static Div Part(Div root, string className) => Descendants(root).OfType<Div>().First(div => div.ClassName == className);

    static void Click(Element element) => element.Receive(Message.Event(element.Id, "click"));

    [TestMethod]
    public void FlyoutAndDetailAreShown()
    {
        var flyout = new FlyoutPage { Flyout = Page("Menu items", "Menu"), Detail = Page("Detail page", "Home") };
        var (root, scope) = Render(flyout);
        using (scope)
        {
            Assert.AreEqual(OouiBaseStyles.ShellClassName, root.ClassName);
            Assert.AreEqual("Menu items", Part(root, OouiBaseStyles.ShellFlyoutClassName).Text);
            Assert.AreEqual("Detail page", Part(root, OouiBaseStyles.ShellPageClassName).Text);
            // A detail that is no NavigationPage gets a bar with the menu button and its title.
            var bar = Part(root, OouiBaseStyles.ShellNavBarClassName);
            Assert.AreNotEqual("none", bar.Style.Display);
            StringAssert.Contains(bar.Text, "Home");

            flyout.Detail = Page("Other page", "Other");
            Assert.AreEqual("Other page", Part(root, OouiBaseStyles.ShellPageClassName).Text);
        }
    }

    [TestMethod]
    public void TheDrawerOpensAndCloses()
    {
        var flyout = new FlyoutPage { Flyout = Page("Menu items", "Menu"), Detail = Page("Detail page", "Home"), FlyoutLayoutBehavior = FlyoutLayoutBehavior.Popover };
        var (root, scope) = Render(flyout);
        using (scope)
        {
            Assert.AreEqual("popover", root.GetAttribute("data-flyout"));
            var menu = Descendants(root).OfType<Ooui.Button>().First(button => button.ClassName == OouiBaseStyles.ShellMenuButtonClassName);
            Click(menu);
            Assert.IsTrue(flyout.IsPresented);
            Assert.AreEqual("true", root.GetAttribute("data-open"));

            Click(Part(root, OouiBaseStyles.ShellBackdropClassName));
            Assert.IsFalse(flyout.IsPresented);
            Assert.AreEqual("false", root.GetAttribute("data-open"));
        }
    }

    [TestMethod]
    public void ANavigationPageDetailCarriesTheMenuButton()
    {
        var navigation = new NavigationPage(Page("Detail page", "Home"));
        var flyout = new FlyoutPage { Flyout = Page("Menu items", "Menu"), Detail = navigation, FlyoutLayoutBehavior = FlyoutLayoutBehavior.Popover };
        var (root, scope) = Render(flyout);
        using (scope)
        {
            Assert.AreEqual("none", Part(root, OouiBaseStyles.ShellNavBarClassName).Style.Display, "the detail's own bar has the button");
            var menus = Descendants(root).OfType<Ooui.Button>().Where(button => button.ClassName == OouiBaseStyles.ShellMenuButtonClassName).ToArray();
            var inDetail = menus.Single(button => button.Style.Display is not "none" && !Descendants(Part(root, OouiBaseStyles.ShellNavBarClassName)).Contains(button));
            Click(inDetail);
            Assert.IsTrue(flyout.IsPresented);
        }
    }

    [TestMethod]
    public void ASplitLayoutKeepsTheFlyoutBeside()
    {
        var flyout = new FlyoutPage { Flyout = Page("Menu items", "Menu"), Detail = Page("Detail page", "Home"), FlyoutLayoutBehavior = FlyoutLayoutBehavior.Split };
        var (root, scope) = Render(flyout);
        using (scope)
        {
            Assert.AreEqual("locked", root.GetAttribute("data-flyout"));
            Assert.AreEqual("false", root.GetAttribute("data-open"));
        }
    }
}
