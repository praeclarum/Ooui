using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ooui.Maui.Tests;

using Button = Microsoft.Maui.Controls.Button;
using Label = Microsoft.Maui.Controls.Label;

/// <summary>
/// The pieces a designed page needs beyond single properties: elements keep their layout display when MAUI
/// shows them, the browser viewport reaches the MAUI window (AdaptiveTrigger), and pointer events drive the
/// PointerOver and Pressed visual states.
/// </summary>
[TestClass]
public sealed class VisualStateAndWindowTests
{
    static MauiApp app = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        app = MauiApp.CreateBuilder().UseMauiApp<AdaptiveApplication>().UseOoui().Build();
    }

    static (IMauiContext Context, IServiceScope Scope) CreateContext()
    {
        var scope = app.Services.CreateScope();
        return (new MauiContext(scope.ServiceProvider), scope);
    }

    [TestMethod]
    public void VisibleLayoutsKeepTheirDisplay()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var label = new Label { Text = "Titel" };
            var stack = new VerticalStackLayout { Spacing = 12, Children = { label } };
            var grid = new Grid { Children = { new Label() } };
            var element = (Div)stack.ToOouiElement(context);
            var gridElement = (Div)grid.ToOouiElement(context);
            var labelElement = (Span)element.Children.Single();

            Assert.AreEqual("flex", element.Style.Display);
            Assert.AreEqual("12px", element.Style["row-gap"]);
            Assert.AreEqual("block", labelElement.Style.Display);
            Assert.AreEqual("grid", gridElement.Style.Display);

            stack.IsVisible = false;
            label.IsVisible = false;
            Assert.AreEqual("none", element.Style.Display);
            Assert.AreEqual("none", labelElement.Style.Display);

            stack.IsVisible = true;
            label.IsVisible = true;
            Assert.AreEqual("flex", element.Style.Display);
            Assert.AreEqual("block", labelElement.Style.Display);
        }
    }

    [TestMethod]
    public void GridWithoutColumnDefinitionsHasOneStarColumn()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var element = (Div)new Grid { Children = { new Label() } }.ToOouiElement(context);
            Assert.AreEqual("minmax(0, 1fr)", element.Style["grid-template-columns"]);
        }
    }

    [TestMethod]
    public void UnsetSizeRequestClearsTheCssSize()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var label = new Label { WidthRequest = 280 };
            var element = (Span)label.ToOouiElement(context);
            Assert.AreEqual("280px", element.Style.Width);

            label.WidthRequest = -1;
            Assert.AreEqual("inherit", element.Style.Width, "-1 means 'not requested' and must remove the width.");
        }
    }

    [TestMethod]
    public void ContentViewAppliesTheContentLayoutOptions()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var label = new Label { Text = "Mitte", HorizontalOptions = LayoutOptions.Center };
            var border = new Border { Content = label };
            var element = (Div)border.ToOouiElement(context);
            var content = (Span)element.Children.Single();

            Assert.AreEqual("flex", element.Style.Display);
            Assert.AreEqual("column", element.Style["flex-direction"]);
            Assert.AreEqual("center", content.Style["align-self"]);
            Assert.AreEqual(1, content.Style["flex-grow"]);

            label.VerticalOptions = LayoutOptions.End;
            Assert.AreEqual("flex-end", element.Style["justify-content"]);
            Assert.AreEqual("inherit", content.Style["flex-grow"]);
        }
    }

    [TestMethod]
    public void BrowserViewportSizeReachesTheMauiWindow()
    {
        var application = (IApplication)app.Services.GetService(typeof(IApplication))!;
        var (context, scope) = CreateContext();
        using (scope)
        {
            var session = (OouiMauiSession)application.ToOouiElement(context);
            try
            {
                var window = (Microsoft.Maui.Controls.Window)application.Windows.Last();
                var sizeChanges = 0;
                window.SizeChanged += (_, _) => sizeChanges++;

                session.Receive(Message.FromJson("{\"m\":\"event\",\"id\":\"window\",\"k\":\"resize\",\"v\":{\"width\":1280,\"height\":900}}"));

                Assert.AreEqual(1280d, window.Width);
                Assert.AreEqual(900d, window.Height);
                Assert.AreEqual(1, sizeChanges);

                session.Receive(Message.Event("window", "resize", new Dictionary<string, object?> { ["width"] = 390.0, ["height"] = 844.0 }));
                Assert.AreEqual(390d, window.Width);
                Assert.AreEqual(new Microsoft.Maui.Graphics.Size(390, 844), session.ViewportSize);
            }
            finally
            {
                session.Dispose();
            }
        }
    }

    [TestMethod]
    public void AdaptiveTriggerFollowsTheBrowserViewport()
    {
        var application = (IApplication)app.Services.GetService(typeof(IApplication))!;
        var (context, scope) = CreateContext();
        using (scope)
        {
            var session = (OouiMauiSession)application.ToOouiElement(context);
            try
            {
                var window = (Microsoft.Maui.Controls.Window)application.Windows.Last();
                var title = (Label)((ContentPage)window.Page!).Content;

                session.Resize(new Microsoft.Maui.Graphics.Size(390, 844));
                Assert.AreEqual(AdaptiveApplication.NarrowFontSize, title.FontSize);

                session.Resize(new Microsoft.Maui.Graphics.Size(1280, 900));
                Assert.AreEqual(AdaptiveApplication.WideFontSize, title.FontSize);
            }
            finally
            {
                session.Dispose();
            }
        }
    }

    [TestMethod]
    public void PointerEventsDrivePointerOverAndPressedStates()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var button = new Button { Text = "Entdecken" };
            VisualStateManager.SetVisualStateGroups(button, new VisualStateGroupList
            {
                new VisualStateGroup
                {
                    Name = "CommonStates",
                    States =
                    {
                        new VisualState { Name = "Normal" },
                        new VisualState { Name = "PointerOver", Setters = { new Setter { Property = VisualElement.OpacityProperty, Value = 0.5 } } },
                        new VisualState { Name = "Pressed", Setters = { new Setter { Property = VisualElement.ScaleProperty, Value = 0.9 } } },
                    },
                },
            });
            var pressed = 0;
            var released = 0;
            var clicked = 0;
            button.Pressed += (_, _) => pressed++;
            button.Released += (_, _) => released++;
            button.Clicked += (_, _) => clicked++;
            var element = (Ooui.Button)button.ToOouiElement(context);

            element.Receive(Message.Event(element.Id, "mouseenter"));
            Assert.AreEqual(0.5, button.Opacity);

            element.Receive(Message.Event(element.Id, "mousedown"));
            Assert.AreEqual(0.9, button.Scale);
            Assert.AreEqual(1, pressed);

            element.Receive(Message.Event(element.Id, "mouseup"));
            element.Receive(Message.Event(element.Id, "click"));
            Assert.AreEqual(1d, button.Scale);
            Assert.AreEqual(0.5, button.Opacity, "The pointer is still on the button after the click.");
            Assert.AreEqual(1, pressed, "A mouse click must not press the button twice.");
            Assert.AreEqual(1, released);
            Assert.AreEqual(1, clicked);

            element.Receive(Message.Event(element.Id, "mouseleave"));
            Assert.AreEqual(1d, button.Opacity);
        }
    }

    sealed class AdaptiveApplication : Application
    {
        public const double NarrowFontSize = 18;
        public const double WideFontSize = 40;

        protected override Microsoft.Maui.Controls.Window CreateWindow(IActivationState? activationState)
        {
            var title = new Label { Text = "Aurora", FontSize = WideFontSize };
            VisualStateManager.SetVisualStateGroups(title, new VisualStateGroupList
            {
                new VisualStateGroup
                {
                    Name = "WindowWidth",
                    States =
                    {
                        new VisualState { Name = "Wide", StateTriggers = { new AdaptiveTrigger { MinWindowWidth = 720 } } },
                        new VisualState
                        {
                            Name = "Narrow",
                            StateTriggers = { new AdaptiveTrigger { MinWindowWidth = 0 } },
                            Setters = { new Setter { Property = Label.FontSizeProperty, Value = NarrowFontSize } },
                        },
                    },
                },
            });
            return new(new ContentPage { Content = title });
        }
    }
}
