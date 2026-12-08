using System.Collections.ObjectModel;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Ooui.Maui.Handlers;

namespace Ooui.Maui.Tests;

using MauiLabel = Microsoft.Maui.Controls.Label;
using MauiSwipeItem = Microsoft.Maui.Controls.SwipeItem;
using Colors = Microsoft.Maui.Graphics.Colors;
using Color = Microsoft.Maui.Graphics.Color;

/// <summary>CarouselView with IndicatorView, SwipeView and GraphicsView.</summary>
[TestClass]
public sealed class NewControlsTests
{
    static MauiApp app = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        app = MauiApp.CreateBuilder().UseMauiApp<Application>().UseOoui().Build();
    }

    static Element Render(View view) => view.ToOouiElement(new MauiContext(app.Services));

    // Bindings apply on the dispatcher thread.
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

    static void Send(Element element, string name, object? value = null) =>
        element.Receive(Message.Event(element.Id, name, value));

    static Newtonsoft.Json.Linq.JObject Pointer(double x, double y, string type = "mouse") => new(
        new Newtonsoft.Json.Linq.JProperty("offsetX", x), new Newtonsoft.Json.Linq.JProperty("offsetY", y),
        new Newtonsoft.Json.Linq.JProperty("clientX", x), new Newtonsoft.Json.Linq.JProperty("clientY", y),
        new Newtonsoft.Json.Linq.JProperty("pointerType", type), new Newtonsoft.Json.Linq.JProperty("pointerId", 1));

    static IEnumerable<Element> Descendants(Element element)
    {
        foreach (var child in element.Children.OfType<Element>())
        {
            yield return child;
            foreach (var nested in Descendants(child))
                yield return nested;
        }
    }

    // ----- CarouselView -----

    static CarouselView Carousel(IndicatorView? indicators = null)
    {
        var carousel = new CarouselView
        {
            ItemsSource = new ObservableCollection<string> { "One", "Two", "Three" },
            ItemTemplate = new DataTemplate(() =>
            {
                var label = new MauiLabel();
                label.SetBinding(MauiLabel.TextProperty, ".");
                return label;
            }),
            Loop = false,
        };
        if (indicators is not null)
            carousel.IndicatorView = indicators;
        return carousel;
    }

    [TestMethod]
    public void TheCarouselShowsOneSlidePerItem()
    {
        var carousel = Carousel();
        var strip = (Div)Render(carousel);
        var slides = strip.Children.OfType<Div>().ToArray();
        Assert.AreEqual(3, slides.Length);
        WaitUntil(() => slides[2].Text == "Three", "The item template was not bound.");
        CollectionAssert.AreEqual(new[] { "One", "Two", "Three" }, slides.Select(slide => slide.Text).ToArray());
        Assert.AreEqual("true", slides[0].GetAttribute("aria-current"));
        Assert.AreEqual("One", carousel.CurrentItem);
        Assert.AreEqual("x mandatory", strip.Style["scroll-snap-type"]);
    }

    [TestMethod]
    public void ScrollingMovesPositionAndCurrentItem()
    {
        var carousel = Carousel();
        var strip = (Div)Render(carousel);
        var positions = new List<int>();
        carousel.PositionChanged += (_, args) => positions.Add(args.CurrentPosition);

        // Three 400-pixel slides: scrolled by 800 the third is in view.
        Send(strip, "scroll", new Dictionary<string, object> { ["scrollLeft"] = 800.0, ["scrollTop"] = 0.0, ["scrollWidth"] = 1200.0, ["scrollHeight"] = 300.0 });

        Assert.AreEqual(2, carousel.Position);
        Assert.AreEqual("Three", carousel.CurrentItem);
        CollectionAssert.AreEqual(new[] { 2 }, positions);
    }

    [TestMethod]
    public void KeysStepAndCurrentItemSelects()
    {
        var carousel = Carousel();
        var strip = (Div)Render(carousel);

        Send(strip, "keydown", "ArrowRight");
        Assert.AreEqual(1, carousel.Position);
        Assert.AreEqual("Two", carousel.CurrentItem);

        Send(strip, "keydown", "End");
        Assert.AreEqual(2, carousel.Position);
        Send(strip, "keydown", "ArrowRight");
        Assert.AreEqual(2, carousel.Position, "without Loop the last slide stays");

        carousel.CurrentItem = "One";
        Assert.AreEqual(0, carousel.Position);
    }

    [TestMethod]
    public void AMouseDragStepsToTheNeighbour()
    {
        var carousel = Carousel();
        var strip = (Div)Render(carousel);
        Send(strip, "pointerdown", Pointer(300, 50));
        Send(strip, "pointerup", Pointer(200, 55));
        Assert.AreEqual(1, carousel.Position);
    }

    [TestMethod]
    public void IndicatorDotsFollowAndMoveTheCarousel()
    {
        var indicators = new IndicatorView { IndicatorColor = Colors.Gray, SelectedIndicatorColor = Colors.Blue };
        var carousel = Carousel(indicators);
        Render(carousel);
        var row = (Div)Render(indicators);

        WaitUntil(() => row.Children.OfType<Ooui.Button>().Count() == 3, "The indicator did not get the carousel's items.");
        var dots = row.Children.OfType<Ooui.Button>().ToArray();
        Assert.AreEqual("true", dots[0].GetAttribute("aria-selected"));

        Send(dots[2], "click");
        WaitUntil(() => carousel.Position == 2, "The dot did not move the carousel.");
        dots = row.Children.OfType<Ooui.Button>().ToArray();
        Assert.AreEqual("true", dots[2].GetAttribute("aria-selected"));
        Assert.AreEqual("#0000FFFF", dots[2].Style["background-color"]);
    }

    // ----- SwipeView -----

    static (SwipeView View, List<string> Invoked) Swipe(SwipeMode mode = SwipeMode.Reveal)
    {
        var invoked = new List<string>();
        var archive = new MauiSwipeItem { Text = "Archive", BackgroundColor = Colors.SeaGreen };
        archive.Invoked += (_, _) => invoked.Add("archive");
        var delete = new MauiSwipeItem { Text = "Delete", BackgroundColor = Colors.Crimson };
        delete.Invoked += (_, _) => invoked.Add("delete");
        var view = new SwipeView
        {
            RightItems = new SwipeItems { archive, delete },
            Content = new MauiLabel { Text = "Row" },
        };
        view.RightItems.Mode = mode;
        return (view, invoked);
    }

    static Div Part(Element root, string className) => Descendants(root).OfType<Div>().First(div => div.ClassName == className);

    [TestMethod]
    public void DraggingLeftRevealsTheRightItems()
    {
        var (view, _) = Swipe();
        var root = (Div)Render(view);
        var ended = new List<(SwipeDirection, bool)>();
        view.SwipeEnded += (_, args) => ended.Add((args.SwipeDirection, args.IsOpen));

        Send(root, "pointerdown", Pointer(300, 20));
        Send(root, "pointermove", Pointer(250, 22));
        Assert.AreEqual("translateX(-50px)", Part(root, "ooui-swipe-content").Style["transform"]);
        Send(root, "pointermove", Pointer(180, 22));
        Send(root, "pointerup", Pointer(180, 22));

        // Two items of 80 points: opened past half of 160.
        Assert.AreEqual("translateX(-160px)", Part(root, "ooui-swipe-content").Style["transform"]);
        Assert.AreEqual("true", root.GetAttribute("data-open"));
        CollectionAssert.AreEqual(new[] { (SwipeDirection.Left, true) }, ended);
    }

    [TestMethod]
    public void ASwipeItemRunsAndClosesTheView()
    {
        var (view, invoked) = Swipe();
        var root = (Div)Render(view);
        view.Open(OpenSwipeItem.RightItems);
        Assert.AreEqual("true", root.GetAttribute("data-open"));

        Send(Descendants(root).OfType<Ooui.Button>().Single(button => button.Text == "Delete"), "click");

        CollectionAssert.AreEqual(new[] { "delete" }, invoked);
        Assert.AreEqual("false", root.GetAttribute("data-open"));
    }

    [TestMethod]
    public void ExecuteItemsRunWhenDraggedFarEnough()
    {
        var (view, invoked) = Swipe(SwipeMode.Execute);
        var root = (Div)Render(view);
        Send(root, "pointerdown", Pointer(400, 20));
        Send(root, "pointermove", Pointer(380, 20));
        Send(root, "pointermove", Pointer(200, 20));
        Send(root, "pointerup", Pointer(200, 20));
        CollectionAssert.AreEqual(new[] { "archive" }, invoked);
        Assert.AreEqual("false", root.GetAttribute("data-open"));
    }

    [TestMethod]
    public void AVerticalDragIsLeftToThePageAndKeysOpen()
    {
        var (view, _) = Swipe();
        var root = (Div)Render(view);
        Send(root, "pointerdown", Pointer(300, 20));
        Send(root, "pointermove", Pointer(302, 80));
        Send(root, "pointerup", Pointer(302, 80));
        Assert.AreEqual("false", root.GetAttribute("data-open") ?? "false");
        Assert.AreEqual("pan-y", root.Style["touch-action"]);

        Send(root, "keydown", "ArrowLeft");
        Assert.AreEqual("true", root.GetAttribute("data-open"));
        Send(root, "keydown", "Escape");
        Assert.AreEqual("false", root.GetAttribute("data-open"));
    }

    // ----- GraphicsView -----

    sealed class BarsDrawable : IDrawable
    {
        public int Draws { get; private set; }
        public RectF LastRect { get; private set; }

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            Draws++;
            LastRect = dirtyRect;
            canvas.FillColor = Colors.Red;
            canvas.FillRoundedRectangle(10, 10, 50, 80, 4);
            canvas.StrokeSize = 2;
            canvas.StrokeDashPattern = [2, 1];
            canvas.DrawLine(0, 0, dirtyRect.Width, dirtyRect.Height);
            canvas.FontColor = Colors.Black;
            canvas.FontSize = 14;
            canvas.DrawString("42", 20, 20, HorizontalAlignment.Center);
            var path = new PathF();
            path.MoveTo(0, 0);
            path.LineTo(10, 10);
            path.AddArc(0, 0, 20, 20, 0, 90, false);
            path.Close();
            canvas.FillPath(path);
        }
    }

    [TestMethod]
    public void TheDrawableDrawsAtTheReportedSizeAndOnInvalidate()
    {
        var drawable = new BarsDrawable();
        var view = new GraphicsView { Drawable = drawable };
        var canvas = (Canvas)Render(view);
        var handler = (GraphicsViewHandler)view.Handler!;
        Assert.AreEqual(0, drawable.Draws, "nothing to draw on before the browser reports a size");

        Send(canvas, "oouiresize", new Newtonsoft.Json.Linq.JObject(
            new Newtonsoft.Json.Linq.JProperty("clientWidth", 320.0), new Newtonsoft.Json.Linq.JProperty("clientHeight", 180.0)));
        Assert.AreEqual(1, drawable.Draws);
        Assert.AreEqual(new RectF(0, 0, 320, 180), drawable.LastRect);

        view.Invalidate();
        Assert.AreEqual(2, drawable.Draws);

        var commands = handler.LastDrawing!.ToString();
        StringAssert.Contains(commands, "set fillStyle #FF0000FF");
        StringAssert.Contains(commands, "arcTo");
        StringAssert.Contains(commands, "fillText 42 20 20");
        StringAssert.Contains(commands, "set textAlign center");
        StringAssert.Contains(commands, "ellipse");
        Assert.IsTrue(handler.LastDrawing.Commands.Any(command => command[0] as string == "dash" && command[1] is float[] { Length: 2 } dash && dash[0] == 4 && dash[1] == 2),
            "dashes are measured in stroke widths");
    }

    [TestMethod]
    public void PointerInputBecomesInteractions()
    {
        var view = new GraphicsView { Drawable = new BarsDrawable() };
        var canvas = (Canvas)Render(view);
        var seen = new List<string>();
        view.StartInteraction += (_, args) => seen.Add($"start {args.Touches[0].X}");
        view.DragInteraction += (_, args) => seen.Add($"drag {args.Touches[0].X}");
        view.EndInteraction += (_, args) => seen.Add($"end {args.IsInsideBounds}");
        view.StartHoverInteraction += (_, _) => seen.Add("hover");

        Send(canvas, "mouseenter", Pointer(5, 5));
        Send(canvas, "pointerdown", Pointer(10, 10));
        Send(canvas, "pointermove", Pointer(30, 12));
        Send(canvas, "pointerup", Pointer(30, 12));

        CollectionAssert.AreEqual(new[] { "hover", "start 10", "drag 30", "end True" }, seen);
    }
}
