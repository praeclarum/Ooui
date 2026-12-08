using Microsoft.Maui;
using Microsoft.Maui.Controls;
using MauiSwipeItem = Microsoft.Maui.Controls.SwipeItem;
using ISwipeItem = Microsoft.Maui.ISwipeItem;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Renders a <see cref="SwipeView"/>: the content slides with a pointer drag (finger, pen or mouse) and uncovers
/// the swipe items behind it. <see cref="SwipeMode.Reveal"/> items stay open past half their width,
/// <see cref="SwipeMode.Execute"/> items run their command when dragged past the threshold. While open, a tap on
/// the content closes it. From the keyboard, the arrow keys open the items of that side and Escape closes them.
/// <see cref="SwipeView.Open"/>, <see cref="SwipeView.Close"/> and the Swipe… events work as on the platforms.
/// Swipe items are 80 points wide unless a <see cref="SwipeItemView"/> asks for another width.
/// </summary>
public class SwipeViewHandler : OouiViewHandler<ISwipeView, Div>
{
    public static readonly IPropertyMapper<ISwipeView, SwipeViewHandler> Mapper =
        new PropertyMapper<ISwipeView, SwipeViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IContentView.Content)] = MapContent,
            [nameof(ISwipeView.LeftItems)] = MapItems,
            [nameof(ISwipeView.RightItems)] = MapItems,
            [nameof(ISwipeView.TopItems)] = MapItems,
            [nameof(ISwipeView.BottomItems)] = MapItems,
        };

    public static readonly CommandMapper<ISwipeView, SwipeViewHandler> CommandMapper = new(OouiViewMapper.CommandMapper)
    {
        [nameof(ISwipeView.RequestOpen)] = MapRequestOpen,
        [nameof(ISwipeView.RequestClose)] = MapRequestClose,
    };

    public const string ClassName = "ooui-swipe";
    public const double DefaultItemWidth = 80;
    const double StartDistance = 10;

    readonly Dictionary<SwipeDirection, Div> trays = new();
    Div content = null!;
    Div shield = null!;
    Element? contentElement;

    // The open side and how far the content is moved (positive: right or down).
    SwipeDirection? openDirection;
    double offset;

    // A drag in progress.
    bool tracking;
    SwipeDirection? dragDirection;
    double startX;
    double startY;
    double startOffset;

    public SwipeViewHandler() : base(Mapper, CommandMapper) { }

    protected override Div CreatePlatformView()
    {
        foreach (var direction in new[] { SwipeDirection.Right, SwipeDirection.Left, SwipeDirection.Down, SwipeDirection.Up })
        {
            var tray = new Div { ClassName = $"{ClassName}-tray" };
            tray.SetAttribute("data-side", SideOf(direction));
            trays[direction] = tray;
        }
        // The shield lies over the content while the items are open: a tap there closes them instead of reaching
        // the content.
        shield = new Div { ClassName = $"{ClassName}-shield" };
        content = new Div(shield) { ClassName = $"{ClassName}-content" };
        var root = new Div(trays[SwipeDirection.Right], trays[SwipeDirection.Left], trays[SwipeDirection.Down], trays[SwipeDirection.Up], content)
        {
            ClassName = ClassName,
        };
        return root;
    }

    /// <summary>The side whose items a swipe in this direction uncovers: a swipe to the right shows the left items.</summary>
    static string SideOf(SwipeDirection direction) => direction switch
    {
        SwipeDirection.Right => "left",
        SwipeDirection.Left => "right",
        SwipeDirection.Down => "top",
        _ => "bottom",
    };

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        platformView.AddEventListener("pointerdown", OnPointerDown);
        platformView.AddEventListener("pointermove", OnPointerMove);
        platformView.AddEventListener("pointerup", OnPointerUp);
        platformView.AddEventListener("pointercancel", OnPointerCancel);
        platformView.AddEventListener("keydown", OnKeyDown);
        shield.Click += OnShieldClicked;
        MapContent(this, VirtualView);
        MapItems(this, VirtualView);
    }

    protected override void DisconnectHandler(Div platformView)
    {
        platformView.RemoveEventListener("pointerdown", OnPointerDown);
        platformView.RemoveEventListener("pointermove", OnPointerMove);
        platformView.RemoveEventListener("pointerup", OnPointerUp);
        platformView.RemoveEventListener("pointercancel", OnPointerCancel);
        platformView.RemoveEventListener("keydown", OnKeyDown);
        shield.Click -= OnShieldClicked;
        base.DisconnectHandler(platformView);
    }

    public static void MapContent(SwipeViewHandler handler, ISwipeView view)
    {
        if (handler.MauiContext is not { } context)
            return;
        var next = view.PresentedContent is IView presented ? presented.ToOouiElement(context) : null;
        if (ReferenceEquals(next, handler.contentElement))
            return;
        if (handler.contentElement is not null && handler.content.Children.Contains(handler.contentElement))
            handler.content.RemoveChild(handler.contentElement);
        handler.contentElement = next;
        if (next is not null)
            handler.content.InsertBefore(next, handler.shield);
    }

    public static void MapItems(SwipeViewHandler handler, ISwipeView view) => handler.RenderItems();

    public static void MapRequestOpen(SwipeViewHandler handler, ISwipeView view, object? args)
    {
        if (args is not SwipeViewOpenRequest request)
            return;
        var direction = request.OpenSwipeItem switch
        {
            OpenSwipeItem.LeftItems => SwipeDirection.Right,
            OpenSwipeItem.RightItems => SwipeDirection.Left,
            OpenSwipeItem.TopItems => SwipeDirection.Down,
            _ => SwipeDirection.Up,
        };
        handler.Open(direction, request.Animated);
    }

    public static void MapRequestClose(SwipeViewHandler handler, ISwipeView view, object? args) =>
        handler.Close(args is SwipeViewCloseRequest { Animated: false } ? false : true);

    public override void PlatformArrange(Microsoft.Maui.Graphics.Rect frame) { }

    // ----- Items -----

    ISwipeItems? ItemsFor(SwipeDirection direction) => direction switch
    {
        SwipeDirection.Right => VirtualView.LeftItems,
        SwipeDirection.Left => VirtualView.RightItems,
        SwipeDirection.Down => VirtualView.TopItems,
        _ => VirtualView.BottomItems,
    };

    static bool IsHorizontal(SwipeDirection direction) => direction is SwipeDirection.Left or SwipeDirection.Right;

    static int Sign(SwipeDirection direction) => direction is SwipeDirection.Right or SwipeDirection.Down ? 1 : -1;

    IEnumerable<ISwipeItem> VisibleItems(SwipeDirection direction) =>
        (ItemsFor(direction) ?? Enumerable.Empty<ISwipeItem>()).Where(item => item is not MauiSwipeItem { IsVisible: false } and not View { IsVisible: false });

    /// <summary>How far the content moves to uncover all items of a side.</summary>
    internal double Extent(SwipeDirection direction) =>
        VisibleItems(direction).Sum(item => IsHorizontal(direction) ? ItemWidth(item) : ItemHeight(item));

    static double ItemWidth(ISwipeItem item) => item is View { WidthRequest: > 0 } view ? view.WidthRequest : DefaultItemWidth;

    static double ItemHeight(ISwipeItem item) => item is View { HeightRequest: > 0 } view ? view.HeightRequest : DefaultItemWidth;

    void RenderItems()
    {
        if (MauiContext is not { } context)
            return;
        var touchAction = new List<string>();
        foreach (var (direction, tray) in trays)
        {
            foreach (var child in tray.Children.ToArray())
                tray.RemoveChild(child);
            foreach (var item in VisibleItems(direction))
                tray.AppendChild(CreateItem(item, direction, context));
            var size = Extent(direction);
            tray.Style[IsHorizontal(direction) ? "width" : "height"] = $"{Css(size)}px";
            if (size > 0)
                touchAction.Add(IsHorizontal(direction) ? "pan-y" : "pan-x");
        }
        // The browser keeps the gestures of the other axis (page scrolling); this handler takes the swipes.
        PlatformView.Style["touch-action"] = touchAction.Distinct().Count() switch
        {
            0 => null,
            1 => touchAction[0],
            _ => "none",
        };
    }

    Element CreateItem(ISwipeItem item, SwipeDirection direction, IMauiContext context)
    {
        Element element;
        if (item is SwipeItemView view)
        {
            element = new Div(view.ToOouiElement(context)) { ClassName = $"{ClassName}-item" };
        }
        else
        {
            var button = new Button { Type = ButtonType.Button, ClassName = $"{ClassName}-item" };
            if (item is MauiSwipeItem swipe)
            {
                if (ImageSources.CreateIcon(swipe.IconImageSource) is { } icon)
                    button.AppendChild(icon);
                if (!string.IsNullOrEmpty(swipe.Text))
                    button.AppendChild(new Span { Text = swipe.Text });
                button.SetAttribute("aria-label", swipe.Text ?? string.Empty);
                var background = swipe.BackgroundColor;
                if (background is not null)
                {
                    button.Style.BackgroundColor = OouiStyle.ToCss(background);
                    // Light text on dark colors and the other way round, as the platforms pick it.
                    button.Style.Color = background.GetLuminosity() < 0.6 ? "#ffffff" : "#111111";
                }
                button.IsDisabled = !swipe.IsEnabled;
            }
            element = button;
        }
        var horizontal = IsHorizontal(direction);
        element.Style[horizontal ? "width" : "height"] = $"{Css(horizontal ? ItemWidth(item) : ItemHeight(item))}px";
        element.Click += (_, _) => Invoke(item, direction);
        return element;
    }

    void Invoke(ISwipeItem item, SwipeDirection direction)
    {
        item.OnInvoked();
        var behavior = ItemsFor(direction)?.SwipeBehaviorOnInvoked ?? SwipeBehaviorOnInvoked.Auto;
        if (behavior != SwipeBehaviorOnInvoked.RemainOpen)
            Close(animated: true);
    }

    // ----- Moving -----

    void Move(double value, bool animated)
    {
        offset = value;
        var horizontal = dragDirection is { } drag ? IsHorizontal(drag) : openDirection is not { } open || IsHorizontal(open);
        content.Style["transition"] = animated ? "transform .2s ease" : "none";
        content.Style["transform"] = value == 0 ? null : horizontal ? $"translateX({Css(value)}px)" : $"translateY({Css(value)}px)";
        var visible = dragDirection ?? openDirection;
        foreach (var (direction, tray) in trays)
            tray.SetAttribute("data-visible", value != 0 && direction == visible ? "true" : "false");
        PlatformView.SetAttribute("data-open", openDirection is not null ? "true" : "false");
    }

    internal void Open(SwipeDirection direction, bool animated = true)
    {
        var extent = Extent(direction);
        if (extent <= 0)
            return;
        openDirection = direction;
        dragDirection = null;
        Move(Sign(direction) * extent, animated);
        VirtualView.IsOpen = true;
        VirtualView.SwipeEnded(new SwipeViewSwipeEnded(direction, true));
    }

    internal void Close(bool animated = true)
    {
        var wasOpen = openDirection;
        openDirection = null;
        dragDirection = null;
        Move(0, animated);
        if (wasOpen is { } direction)
        {
            VirtualView.IsOpen = false;
            VirtualView.SwipeEnded(new SwipeViewSwipeEnded(direction, false));
        }
    }

    void OnShieldClicked(object? sender, TargetEventArgs args) => Close();

    void OnKeyDown(object? sender, TargetEventArgs args)
    {
        switch (args.Value)
        {
            case "Escape":
                Close();
                break;
            case "ArrowLeft":
                OpenFromKeyboard(SwipeDirection.Left);
                break;
            case "ArrowRight":
                OpenFromKeyboard(SwipeDirection.Right);
                break;
        }
    }

    // The opposite arrow closes an open side, as dragging back would.
    void OpenFromKeyboard(SwipeDirection direction)
    {
        if (openDirection is { } open && Sign(open) != Sign(direction))
            Close();
        else if (Extent(direction) > 0)
            Open(direction);
    }

    void OnPointerDown(object? sender, TargetEventArgs args)
    {
        if (!VirtualView.IsEnabled)
            return;
        tracking = true;
        dragDirection = null;
        startX = args.ClientX;
        startY = args.ClientY;
        startOffset = offset;
    }

    void OnPointerMove(object? sender, TargetEventArgs args)
    {
        if (!tracking)
            return;
        var dx = args.ClientX - startX;
        var dy = args.ClientY - startY;
        if (dragDirection is null)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) < StartDistance)
                return;
            var horizontal = Math.Abs(dx) >= Math.Abs(dy);
            var direction = openDirection ?? (horizontal
                ? dx > 0 ? SwipeDirection.Right : SwipeDirection.Left
                : dy > 0 ? SwipeDirection.Down : SwipeDirection.Up);
            if (IsHorizontal(direction) != horizontal || Extent(direction) <= 0)
            {
                // Nothing to uncover this way: leave the gesture to the page.
                tracking = false;
                return;
            }
            dragDirection = direction;
            // From here on the pointer belongs to the swipe, also outside the view, and its click is not a tap.
            if (args.PointerId >= 0)
                PlatformView.Call("setPointerCapture", args.PointerId);
            VirtualView.SwipeStarted(new SwipeViewSwipeStarted(direction));
        }

        var drag = dragDirection.Value;
        var delta = IsHorizontal(drag) ? dx : dy;
        var extent = Extent(drag);
        var mode = ItemsFor(drag)?.Mode ?? SwipeMode.Reveal;
        // Execute items can be pulled a little further than their width, to show that letting go runs them.
        var limit = mode == SwipeMode.Execute ? extent * 1.5 : extent;
        var value = Math.Clamp(startOffset + delta, Sign(drag) > 0 ? 0 : -limit, Sign(drag) > 0 ? limit : 0);
        Move(value, animated: false);
        VirtualView.SwipeChanging(new SwipeViewSwipeChanging(drag, Math.Abs(value)));
    }

    void OnPointerUp(object? sender, TargetEventArgs args)
    {
        if (!tracking)
            return;
        tracking = false;
        if (dragDirection is not { } drag)
            return;
        var distance = Math.Abs(offset);
        var extent = Extent(drag);
        var items = ItemsFor(drag);
        var threshold = VirtualView.Threshold > 0 ? VirtualView.Threshold : extent / 2;
        if (items?.Mode == SwipeMode.Execute)
        {
            var executeThreshold = VirtualView.Threshold > 0 ? VirtualView.Threshold : extent * 0.8;
            if (distance >= executeThreshold && VisibleItems(drag).FirstOrDefault() is { } first)
            {
                dragDirection = null;
                Invoke(first, drag);
                openDirection = drag;
                Close();
                return;
            }
            dragDirection = null;
            openDirection = drag;
            Close();
            return;
        }
        dragDirection = null;
        if (distance >= threshold)
            Open(drag);
        else
        {
            openDirection ??= drag;
            Close();
        }
    }

    void OnPointerCancel(object? sender, TargetEventArgs args)
    {
        if (!tracking)
            return;
        tracking = false;
        var drag = dragDirection;
        dragDirection = null;
        if (openDirection is { } open)
            Move(Sign(open) * Extent(open), animated: true);
        else
            Move(0, animated: true);
        if (drag is { } direction)
            VirtualView.SwipeEnded(new SwipeViewSwipeEnded(direction, openDirection is not null));
    }

    static string Css(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
