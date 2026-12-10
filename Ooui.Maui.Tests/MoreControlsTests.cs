using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Ooui.Maui.Handlers;
using Newtonsoft.Json.Linq;

// TableView, ListView and the cells are deprecated in MAUI but supported.
#pragma warning disable CS0618

namespace Ooui.Maui.Tests;

using MauiLabel = Microsoft.Maui.Controls.Label;
using MauiSpan = Microsoft.Maui.Controls.Span;
using MauiImage = Microsoft.Maui.Controls.Image;
using MauiWindow = Microsoft.Maui.Controls.Window;
using Colors = Microsoft.Maui.Graphics.Colors;
using Color = Microsoft.Maui.Graphics.Color;
using MauiRectangle = Microsoft.Maui.Controls.Shapes.Rectangle;
using MauiPath = Microsoft.Maui.Controls.Shapes.Path;

/// <summary>
/// StackLayout orientation, formatted text, shapes, images on a canvas, WebView, HybridWebView, TableView, cells
/// with context actions, context menus, the menu bar, modal pages and the pan, pinch, swipe, long press and drag and
/// drop gestures.
/// </summary>
[TestClass]
public sealed class MoreControlsTests
{
    static MauiApp app = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        app = MauiApp.CreateBuilder().UseMauiApp<PageApplication>().UseOoui().Build();
    }

    static Element Render(View view) => view.ToOouiElement(new MauiContext(app.Services));

    static void Send(Element element, string name, object? value = null) =>
        element.Receive(Message.Event(element.Id, name, value));

    static JObject Pointer(double x, double y, int id = 1, string type = "touch") => new(
        new JProperty("offsetX", x), new JProperty("offsetY", y),
        new JProperty("clientX", x), new JProperty("clientY", y),
        new JProperty("left", 0.0), new JProperty("top", 0.0), new JProperty("width", 200.0), new JProperty("height", 100.0),
        new JProperty("pointerType", type), new JProperty("pointerId", id));

    static JObject Detail(params (string Name, object? Value)[] fields) =>
        new(fields.Select(field => new JProperty(field.Name, field.Value)));

    static IEnumerable<Element> Descendants(Element element)
    {
        foreach (var child in element.Children.OfType<Element>())
        {
            yield return child;
            foreach (var nested in Descendants(child))
                yield return nested;
        }
    }

    static void WaitUntil(Func<bool> condition, string message)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(5))
        {
            if (condition())
                return;
            Thread.Sleep(10);
        }
        Assert.Fail(message);
    }

    static List<Message> Calls(Element element, string method)
    {
        var calls = new List<Message>();
        element.MessageSent += message =>
        {
            if (message.MessageType == MessageType.Call && message.Key == method)
                calls.Add(message);
        };
        return calls;
    }

    sealed class PageApplication : Application
    {
        public static ContentPage? NextPage;

        protected override MauiWindow CreateWindow(IActivationState? activationState) =>
            new(NextPage ?? new ContentPage { Content = new MauiLabel { Text = "Home" } });
    }

    /// <summary>A browser session showing a page, as for a connected browser.</summary>
    static (OouiMauiSession Session, ContentPage Page, IServiceScope Scope) Start(ContentPage page)
    {
        PageApplication.NextPage = page;
        var application = (IApplication)app.Services.GetService(typeof(IApplication))!;
        var scope = app.Services.CreateScope();
        var session = (OouiMauiSession)application.ToOouiElement(new MauiContext(scope.ServiceProvider));
        PageApplication.NextPage = null;
        return (session, page, scope);
    }

    // ----- StackLayout and formatted text -----

    [TestMethod]
    public void AHorizontalStackLayoutIsARow()
    {
        var stack = new StackLayout { Orientation = StackOrientation.Horizontal, Children = { new MauiLabel { Text = "A" } } };
        var element = Render(stack);
        Assert.AreEqual("row", element.Style["flex-direction"]);
        stack.Orientation = StackOrientation.Vertical;
        Assert.AreEqual("column", element.Style["flex-direction"]);
    }

    [TestMethod]
    public void FormattedTextRendersItsSpans()
    {
        var tapped = 0;
        var link = new MauiSpan { Text = "terms", TextColor = Colors.Blue, TextDecorations = TextDecorations.Underline };
        link.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => tapped++) });
        var label = new MauiLabel
        {
            FormattedText = new FormattedString
            {
                Spans =
                {
                    new MauiSpan { Text = "Read the " },
                    link,
                    new MauiSpan { Text = " now", FontAttributes = FontAttributes.Bold },
                },
            },
        };
        var element = Render(label);
        var spans = element.Children.OfType<Span>().ToList();
        Assert.AreEqual(3, spans.Count);
        Assert.AreEqual("Read the terms now", element.Text);
        Assert.AreEqual("underline", spans[1].Style.TextDecoration);
        Assert.AreEqual("#0000FFFF", spans[1].Style.Color);
        Assert.AreEqual("link", spans[1].GetAttribute("role"));
        Assert.AreEqual("700", spans[2].Style.FontWeight);

        Send(spans[1], "click");
        Assert.AreEqual(1, tapped);

        label.FormattedText.Spans.Add(new MauiSpan { Text = "!" });
        Assert.AreEqual("Read the terms now!", element.Text);

        label.FormattedText = null;
        label.Text = "Plain";
        Assert.AreEqual("Plain", element.Text);
    }

    [TestMethod]
    public void ABoundDescriptionInATemplateBecomesTheLabel()
    {
        var items = new ObservableCollection<string> { "Invoice shows the wrong VAT number" };
        var stack = new VerticalStackLayout();
        BindableLayout.SetItemTemplate(stack, new DataTemplate(() =>
        {
            var border = new Border { Content = new MauiLabel { Text = "chip" } };
            border.SetBinding(SemanticProperties.DescriptionProperty, ".");
            return border;
        }));
        BindableLayout.SetItemsSource(stack, items);
        var element = Render(stack);
        // Bindings apply on the dispatcher thread.
        WaitUntil(() => element.Children.Count == 1, $"one item, not {element.Children.Count}");
        var border = (Border)stack.Children[0];
        WaitUntil(() => SemanticProperties.GetDescription(border) == "Invoice shows the wrong VAT number",
            $"the binding sets the description (it is '{SemanticProperties.GetDescription(border)}', BindingContext '{border.BindingContext}')");
        WaitUntil(() => ((Element)element.Children[0]).GetAttribute("aria-label") as string == "Invoice shows the wrong VAT number",
            $"the first item is labelled (semantics '{((IView)border).Semantics?.Description}', element {element.Children[0]})");

        items.Add("Webhook retries flood our endpoint");
        WaitUntil(() => element.Children.Count == 2 && ((Element)element.Children[1]).GetAttribute("aria-label") as string == "Webhook retries flood our endpoint",
            "a new item is labelled");
    }

    // ----- Shapes and images -----

    static ShapeViewHandler Shape(Shape shape, float width, float height)
    {
        Render(shape);
        var handler = (ShapeViewHandler)shape.Handler!;
        handler.Resize(width, height);
        return handler;
    }

    [TestMethod]
    public void ShapesDrawWithTheirFillAndStroke()
    {
        var rectangle = new MauiRectangle { Fill = Colors.Orange, Stroke = Colors.Black, StrokeThickness = 2, WidthRequest = 80, HeightRequest = 40 };
        var handler = Shape(rectangle, 80, 40);
        var commands = handler.LastDrawing!.ToString();
        StringAssert.Contains(commands, "#FFA500FF", "the fill");
        StringAssert.Contains(commands, "set strokeStyle #000000FF");
        StringAssert.Contains(commands, "set lineWidth 2");
        Assert.AreEqual("80px", ((Element)handler.PlatformView!).Style["width"]?.ToString());

        rectangle.Fill = Colors.Teal;
        StringAssert.Contains(handler.LastDrawing!.ToString(), "#008080FF", "a new fill draws again");
    }

    [TestMethod]
    public void AGeometryTakesItsOwnSize()
    {
        var line = new Line { X1 = 0, Y1 = 0, X2 = 120, Y2 = 30, Stroke = Colors.Red, StrokeThickness = 4 };
        Render(line);
        var box = (Element)line.Handler!.PlatformView!;
        Assert.AreEqual(124.0, Convert.ToDouble(box.Style["min-width"]), 0.5);
        Assert.AreEqual(34.0, Convert.ToDouble(box.Style["min-height"]), 0.5);

        var path = new MauiPath { Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString("M 0 0 L 10 0 L 10 10 Z")!, Fill = Colors.Green };
        var handler = Shape(path, 10, 10);
        StringAssert.Contains(handler.LastDrawing!.ToString(), "#008000FF");

        var polygon = new Polygon { Points = [new Point(0, 0), new Point(20, 0), new Point(10, 20)], Fill = Colors.Navy, FillRule = FillRule.EvenOdd };
        handler = Shape(polygon, 20, 20);
        StringAssert.Contains(handler.LastDrawing!.ToString(), "evenodd");
        var ellipse = new Ellipse { Fill = Colors.Pink, WidthRequest = 30, HeightRequest = 30 };
        StringAssert.Contains(Shape(ellipse, 30, 30).LastDrawing!.ToString(), "#FFC0CBFF");
    }

    [TestMethod]
    public void ImagesAreDrawnFromTheirBytes()
    {
        // A 1×1 PNG.
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");
        var image = new Microsoft.Maui.Graphics.Platform.PlatformImage(png);
        var canvas = new BrowserCanvas();
        canvas.DrawImage(image, 1, 2, 30, 40);
        var command = canvas.Commands.Single();
        Assert.AreEqual("image", command[0]);
        StringAssert.StartsWith((string)command[1]!, "data:image/png;base64,iVBOR");
        CollectionAssert.AreEqual(new object?[] { 1f, 2f, 30f, 40f }, command.Skip(2).ToArray());
    }

    // ----- WebView -----

    [TestMethod]
    public void AWebViewLoadsItsSourceAndReportsNavigation()
    {
        var events = new List<string>();
        var webView = new WebView();
        webView.Navigating += (_, args) => { events.Add($"navigating {args.Url}"); args.Cancel = args.Url.Contains("blocked"); };
        webView.Navigated += (_, args) => events.Add($"navigated {args.Url} {args.Result}");
        var frame = (Iframe)Render(webView);
        var loads = new List<string>();
        frame.MessageSent += message =>
        {
            if (message.MessageType == MessageType.SetAttribute && message.Key == "src")
                loads.Add((string)message.Value!);
        };

        webView.Source = "https://example.org/";
        Assert.AreEqual("https://example.org/", loads.Last());
        Assert.AreEqual("https://example.org/", frame.Source);
        Send(frame, "load", Detail(("url", "https://example.org/")));

        webView.Source = "https://example.org/blocked";
        Assert.AreEqual(1, loads.Count, "a cancelled navigation does not load");

        webView.Source = new HtmlWebViewSource { Html = "<html><head></head><body><p>Hi</p></body></html>", BaseUrl = "https://example.org/docs/" };
        StringAssert.Contains(frame.GetAttribute("srcdoc") as string, "<head><base href=\"https://example.org/docs/\">");
        Send(frame, "load", Detail(("url", "about:srcdoc")));
        Assert.IsTrue(webView.CanGoBack);

        webView.GoBack();
        Assert.AreEqual(2, loads.Count, "back loads the previous address");
        Assert.IsTrue(webView.CanGoForward);

        CollectionAssert.AreEqual(new[]
        {
            "navigating https://example.org/", "navigated https://example.org/ Success",
            "navigating https://example.org/blocked",
            "navigating https://example.org/docs/", "navigated https://example.org/docs/ Success",
            "navigating https://example.org/",
        }, events);
    }

    [TestMethod]
    public async Task EvaluateJavaScriptAsyncReturnsTheFramesAnswer()
    {
        var webView = new WebView { Source = new HtmlWebViewSource { Html = "<p>1</p>" } };
        var frame = (Iframe)Render(webView);
        var evals = Calls(frame, "oouiEval");
        var result = webView.EvaluateJavaScriptAsync("document.title");
        WaitUntil(() => evals.Count == 1, "the script goes to the frame");
        var id = (string)((object[])evals[0].Value!)[0];
        Send(frame, "oouievalresult", Detail(("id", id), ("result", "\"Relay\"")));
        Assert.AreEqual("Relay", await result);
    }

    // ----- HybridWebView -----

    sealed class HybridTarget
    {
        public int Add(int a, int b) => a + b;
    }

    [TestMethod]
    public void AHybridWebViewTalksToItsPage()
    {
        var hybrid = new HybridWebView { HybridRoot = "hybrid", DefaultFile = "app.html" };
        var received = new List<string?>();
        hybrid.RawMessageReceived += (_, args) => received.Add(args.Message);
        var frame = (Iframe)Render(hybrid);
        var handler = (HybridWebViewHandler)hybrid.Handler!;
        Assert.AreEqual("hybrid/app.html", handler.PageUrl);

        var pageLoads = Calls(frame, "oouiHybridLoad");
        Send(frame, "oouiresize", Detail(("clientWidth", 300.0), ("clientHeight", 200.0)));
        Assert.AreEqual("hybrid/app.html", ((object[])pageLoads.Single().Value!)[0], "the page loads once the frame is in the document");
        StringAssert.Contains((string)((object[])pageLoads.Single().Value!)[1], "HybridWebView", "with MAUI's bridge script");

        var posts = Calls(frame, "oouiHybridPost");
        hybrid.SendRawMessage("early");
        Assert.AreEqual(0, posts.Count, "messages wait for the page");
        Send(frame, "oouihybrid", Detail(("kind", "ready")));
        Assert.AreEqual("early", ((object[])posts.Single().Value!)[0]);

        Send(frame, "oouihybrid", Detail(("kind", "message"), ("message", "__RawMessage|hello%20page")));
        CollectionAssert.AreEqual(new[] { "hello page" }, received);
    }

    [TestMethod]
    public void JavaScriptCallsDotNetThroughTheBridge()
    {
        var hybrid = new HybridWebView();
        hybrid.SetInvokeJavaScriptTarget(new HybridTarget());
        var frame = (Iframe)Render(hybrid);
        var replies = Calls(frame, "oouiHybridReply");
        Send(frame, "oouihybrid", Detail(("kind", "invoke"), ("id", "7"), ("body", "{\"MethodName\":\"Add\",\"ParamValues\":[\"2\",\"3\"]}")));
        WaitUntil(() => replies.Count == 1, "the page gets an answer");
        var args = (object[])replies[0].Value!;
        Assert.AreEqual("7", args[0]);
        StringAssert.Contains((string)args[1], "\"Result\":\"5\"");
        StringAssert.Contains((string)args[1], "\"IsJson\":true");
    }

    // ----- TableView and cells -----

    [TestMethod]
    public void ATableViewShowsSectionsAndCells()
    {
        var tapped = 0;
        var notifications = new SwitchCell { Text = "Notifications", On = false };
        var name = new EntryCell { Label = "Name", Placeholder = "Your name" };
        var table = new TableView
        {
            Intent = TableIntent.Settings,
            Root = new TableRoot
            {
                new TableSection("Account")
                {
                    new TextCell { Text = "Profile", Detail = "Ava Lindqvist", Command = new Command(() => tapped++) },
                    new ImageCell { Text = "Avatar", ImageSource = "https://example.org/a.png" },
                    name,
                },
                new TableSection("Alerts") { notifications },
            },
        };
        var element = Render(table);
        Assert.AreEqual("settings", element.GetAttribute("data-intent"));
        var sections = element.Children.OfType<Div>().ToList();
        Assert.AreEqual(2, sections.Count);
        Assert.AreEqual("Account", ((Div)sections[0].Children[0]).Text);

        var rows = Descendants(element).Where(child => child.ClassName?.Contains(TableViewHandler.RowClassName) == true).ToList();
        Assert.AreEqual(4, rows.Count);
        StringAssert.Contains(rows[0].Text, "Ava Lindqvist");
        Send(rows[0], "click");
        Assert.AreEqual(1, tapped, "tapping a text cell runs its command");

        Assert.AreEqual("https://example.org/a.png", Descendants(rows[1]).OfType<Image>().Single().GetAttribute("src"));

        var input = Descendants(rows[2]).OfType<TextInput>().Single();
        input.Receive(Message.Event(input.Id, "input", "Ava"));
        Assert.AreEqual("Ava", name.Text);

        var toggle = Descendants(rows[3]).OfType<Input>().Single();
        toggle.Receive(Message.Event(toggle.Id, "change", true));
        Assert.IsTrue(notifications.On);
        notifications.Text = "Push notifications";
        StringAssert.Contains(rows[3].Text, "Push notifications", "cells follow their properties");
    }

    // ----- Menus -----

    static Element MenuOverlay(OouiMauiSession session) =>
        session.Children.OfType<Element>().Single(child => child.ClassName == OouiMenus.OverlayClassName);

    static List<Element> MenuItems(Element overlay) =>
        Descendants(overlay).Where(child => child.GetAttribute("role") as string == "menuitem").ToList();

    [TestMethod]
    public void AContextFlyoutOpensOnRightClick()
    {
        var chosen = new List<string>();
        var label = new MauiLabel { Text = "Ticket #1042" };
        var assign = new MenuFlyoutSubItem { Text = "Assign" };
        assign.Add(new MenuFlyoutItem { Text = "Ava", Command = new Command(() => chosen.Add("ava")) });
        var flyout = new MenuFlyout
        {
            new MenuFlyoutItem { Text = "Copy", Command = new Command(() => chosen.Add("copy")) },
            new MenuFlyoutSeparator(),
            assign,
        };
        FlyoutBase.SetContextFlyout(label, flyout);
        var (session, _, scope) = Start(new ContentPage { Content = label });
        using (scope)
        {
            var element = (Element)label.Handler!.PlatformView!;
            Send(element, "contextmenu", Pointer(40, 12, type: "mouse"));
            var overlay = MenuOverlay(session);
            var items = MenuItems(overlay);
            CollectionAssert.AreEqual(new[] { "Copy", "Assign›Ava", "Ava" }, items.Select(item => item.Text).ToArray());
            Assert.AreEqual(1, Descendants(overlay).Count(child => child.GetAttribute("role") as string == "separator"));

            Send(items[2], "click");
            CollectionAssert.AreEqual(new[] { "ava" }, chosen);
            Assert.IsFalse(session.Children.Contains(overlay), "choosing closes the menu");

            Send(element, "contextmenu", Pointer(40, 12, type: "mouse"));
            Send(MenuItems(MenuOverlay(session))[0], "keydown", "Escape");
            Assert.IsFalse(session.Children.OfType<Element>().Any(child => child.ClassName == OouiMenus.OverlayClassName));
            session.Dispose();
        }
    }

    [TestMethod]
    public void ACellsContextActionsAreAMenu()
    {
        var deleted = new List<object?>();
        var list = new ListView
        {
            ItemsSource = new[] { "One", "Two" },
            ItemTemplate = new DataTemplate(() =>
            {
                var cell = new TextCell();
                cell.SetBinding(TextCell.TextProperty, ".");
                var delete = new Microsoft.Maui.Controls.MenuItem { Text = "Delete", IsDestructive = true };
                delete.Clicked += (sender, _) => deleted.Add(((Microsoft.Maui.Controls.MenuItem)sender!).BindingContext);
                cell.ContextActions.Add(delete);
                return cell;
            }),
        };
        var (session, _, scope) = Start(new ContentPage { Content = list });
        using (scope)
        {
            var cells = Descendants((Element)list.Handler!.PlatformView!).Where(child => child.ClassName == OouiCells.CellClassName).ToList();
            Send(cells[1], "contextmenu", Pointer(10, 10, type: "mouse"));
            var item = MenuItems(MenuOverlay(session)).Single();
            Assert.AreEqual("true", item.GetAttribute("data-destructive"));
            Send(item, "click");
            CollectionAssert.AreEqual(new object?[] { "Two" }, deleted);
            session.Dispose();
        }
    }

    [TestMethod]
    public void APagesMenuBarItemsAreAMenuBar()
    {
        var chosen = 0;
        var page = new ContentPage { Content = new MauiLabel { Text = "Desk" } };
        var file = new MenuBarItem { Text = "File" };
        file.Add(new MenuFlyoutItem { Text = "New ticket", Command = new Command(() => chosen++), KeyboardAccelerators = { new KeyboardAccelerator { Modifiers = KeyboardAcceleratorModifiers.Ctrl, Key = "N" } } });
        page.MenuBarItems.Add(file);
        var (session, _, scope) = Start(page);
        using (scope)
        {
            var handler = (WindowHandler)page.Window!.Handler!;
            WaitUntil(() => handler.MenuBar is not null, "the bar appears");
            Assert.AreEqual("true", session.GetAttribute("data-menubar"));
            var button = handler.MenuBar!.Children.OfType<Ooui.Button>().Single();
            Assert.AreEqual("File", button.Text);
            Send(button, "click");
            Assert.AreEqual("true", button.GetAttribute("aria-expanded"));
            var item = MenuItems(MenuOverlay(session)).Single();
            StringAssert.Contains(item.Text, "Ctrl+N");
            Send(item, "click");
            Assert.AreEqual(1, chosen);
            Assert.AreEqual("false", button.GetAttribute("aria-expanded"));

            Assert.AreEqual("ctrl+n", handler.MenuBar.GetAttribute("data-ooui-accelerators"));
            Send(handler.MenuBar, "oouiaccelerator", Detail(("key", "ctrl+n")));
            Assert.AreEqual(2, chosen, "the shortcut chooses the item");
            session.Dispose();
        }
    }

    // ----- Modal pages -----

    [TestMethod]
    public async Task AModalPageCoversTheWindowUntilItIsPopped()
    {
        var (session, page, scope) = Start(new ContentPage { Content = new MauiLabel { Text = "Desk" } });
        using (scope)
        {
            var modal = new ContentPage { Title = "New ticket", Content = new MauiLabel { Text = "Subject" } };
            await page.Navigation.PushModalAsync(modal);
            var layer = session.Children.OfType<Element>().Single(child => child.ClassName == OouiModalNavigation.LayerClassName);
            Assert.AreEqual("dialog", layer.GetAttribute("role"));
            Assert.AreEqual("New ticket", layer.GetAttribute("aria-label"));
            StringAssert.Contains(layer.Text, "Subject");
            Assert.IsNotNull(session.WindowContent.GetAttribute("inert"), "the page underneath is inert");

            Send(layer, "keydown", "Escape");
            WaitUntil(() => page.Navigation.ModalStack.Count == 0, "Escape goes back");
            Assert.IsFalse(session.Children.Contains(layer));
            Assert.IsNull(session.WindowContent.GetAttribute("inert"));

            await page.Navigation.PushModalAsync(new NavigationPage(new ContentPage { Content = new MauiLabel { Text = "Step 1" } }));
            Assert.AreEqual(1, session.Children.OfType<Element>().Count(child => child.ClassName == OouiModalNavigation.LayerClassName));
            await page.Navigation.PopModalAsync();
            Assert.AreEqual(0, session.Children.OfType<Element>().Count(child => child.ClassName == OouiModalNavigation.LayerClassName));
            session.Dispose();
        }
    }

    // ----- Gestures -----

    [TestMethod]
    public void PanReportsTheDistanceFromTheStart()
    {
        var box = new BoxView { WidthRequest = 200, HeightRequest = 100 };
        var seen = new List<string>();
        var pan = new PanGestureRecognizer();
        pan.PanUpdated += (_, args) => seen.Add($"{args.StatusType} {args.TotalX} {args.TotalY}");
        box.GestureRecognizers.Add(pan);
        var element = Render(box);
        Assert.AreEqual("true", element.GetAttribute("data-ooui-capture"));
        Assert.AreEqual("none", element.Style["touch-action"]);

        Send(element, "pointerdown", Pointer(10, 10));
        Send(element, "pointermove", Pointer(11, 10));
        Send(element, "pointermove", Pointer(40, 25));
        Send(element, "pointerup", Pointer(40, 25));
        CollectionAssert.AreEqual(new[] { "Started 0 0", "Running 30 15", "Completed 0 0" }, seen);
    }

    [TestMethod]
    public void ASwipeIsDecidedWhenThePointerLifts()
    {
        var box = new BoxView { WidthRequest = 200, HeightRequest = 100 };
        var swiped = new List<SwipeDirection>();
        var swipe = new SwipeGestureRecognizer { Direction = SwipeDirection.Left | SwipeDirection.Right };
        swipe.Swiped += (_, args) => swiped.Add(args.Direction);
        box.GestureRecognizers.Add(swipe);
        var element = Render(box);
        Assert.AreEqual("pan-y", element.Style["touch-action"]);

        Send(element, "pointerdown", Pointer(180, 50));
        Send(element, "pointermove", Pointer(100, 52));
        Send(element, "pointerup", Pointer(20, 54));
        CollectionAssert.AreEqual(new[] { SwipeDirection.Left }, swiped);

        Send(element, "pointerdown", Pointer(100, 50));
        Send(element, "pointerup", Pointer(130, 50));
        Assert.AreEqual(1, swiped.Count, "a short move is no swipe");
    }

    [TestMethod]
    public void TwoFingersPinch()
    {
        var box = new BoxView { WidthRequest = 200, HeightRequest = 100 };
        var seen = new List<string>();
        var pinch = new PinchGestureRecognizer();
        pinch.PinchUpdated += (_, args) => seen.Add(FormattableString.Invariant($"{args.Status} {args.Scale:0.##} {args.ScaleOrigin.X:0.##}"));
        box.GestureRecognizers.Add(pinch);
        var element = Render(box);

        Send(element, "pointerdown", Pointer(80, 50, id: 1));
        Send(element, "pointerdown", Pointer(120, 50, id: 2));
        Send(element, "pointermove", Pointer(160, 50, id: 2));
        Send(element, "pointerup", Pointer(160, 50, id: 2));
        Send(element, "pointerup", Pointer(80, 50, id: 1));
        CollectionAssert.AreEqual(new[] { "Started 1 0.5", "Running 2 0.6", "Completed 1 0" }, seen);
    }

    [TestMethod]
    public void ALongPressFiresAfterItsDuration()
    {
        var box = new BoxView { WidthRequest = 200, HeightRequest = 100 };
        var pressed = 0;
        var longPress = new LongPressGestureRecognizer { MinimumPressDuration = 50 };
        longPress.LongPressed += (_, _) => pressed++;
        box.GestureRecognizers.Add(longPress);
        var element = Render(box);

        Send(element, "pointerdown", Pointer(10, 10));
        Send(element, "pointerup", Pointer(10, 10));
        Thread.Sleep(150);
        Assert.AreEqual(0, pressed, "lifting early cancels it");

        Send(element, "pointerdown", Pointer(10, 10));
        WaitUntil(() => pressed == 1, "a long press fires");
        Assert.AreEqual(GestureStatus.Completed, longPress.State);
    }

    [TestMethod]
    public void DragAndDropCarriesTheDataPackage()
    {
        var source = new MauiLabel { Text = "Ticket #1042" };
        var drag = new DragGestureRecognizer();
        drag.DragStarting += (_, args) => args.Data.Text = "1042";
        var completed = 0;
        drag.DropCompleted += (_, _) => completed++;
        source.GestureRecognizers.Add(drag);
        var target = new Border { Content = new MauiLabel { Text = "Done" } };
        var drop = new DropGestureRecognizer();
        string? dropped = null;
        drop.Drop += async (_, args) => dropped = await args.Data.GetTextAsync();
        target.GestureRecognizers.Add(drop);
        var (session, _, scope) = Start(new ContentPage { Content = new VerticalStackLayout { source, target } });
        using (scope)
        {
            var from = (Element)source.Handler!.PlatformView!;
            var to = (Element)target.Handler!.PlatformView!;
            Assert.AreEqual("true", from.GetAttribute("draggable"));
            Assert.AreEqual("true", to.GetAttribute("data-ooui-drop"));

            Send(from, "dragstart", Pointer(5, 5, type: "mouse"));
            Send(to, "dragover", Pointer(5, 50, type: "mouse"));
            Send(to, "drop", Pointer(5, 50, type: "mouse"));
            Send(from, "dragend", Pointer(5, 50, type: "mouse"));
            WaitUntil(() => dropped == "1042", "the drop gets the dragged text");
            Assert.AreEqual(1, completed);
            session.Dispose();
        }
    }
}
