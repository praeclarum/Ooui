using System.Collections;
using System.Collections.Specialized;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using MauiLabel = Microsoft.Maui.Controls.Label;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Renders a <see cref="CarouselView"/> as a horizontal (or vertical) strip with CSS scroll snapping: touch
/// screens and trackpads swipe natively, a mouse drags, the arrow keys step, and <see cref="CarouselView.Position"/>
/// and <see cref="CarouselView.CurrentItem"/> follow in both directions. <see cref="CarouselView.PeekAreaInsets"/>
/// shows the neighbours, <see cref="LinearItemsLayout.ItemSpacing"/> separates the items, and
/// <see cref="CarouselView.Loop"/> wraps the arrow keys and indicator from the last item to the first (the strip
/// itself does not repeat).
/// </summary>
public class CarouselViewHandler : OouiViewHandler<CarouselView, Div>
{
    public static readonly IPropertyMapper<CarouselView, CarouselViewHandler> Mapper =
        new PropertyMapper<CarouselView, CarouselViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(ItemsView.ItemsSource)] = MapItems,
            [nameof(ItemsView.ItemTemplate)] = MapItems,
            [nameof(CarouselView.Position)] = MapPosition,
            [nameof(CarouselView.CurrentItem)] = MapCurrentItem,
            [nameof(CarouselView.PeekAreaInsets)] = MapLayout,
            [nameof(CarouselView.ItemsLayout)] = MapLayout,
            [nameof(CarouselView.IsSwipeEnabled)] = MapLayout,
            [nameof(CarouselView.IsScrollAnimated)] = MapLayout,
        };

    public const string ClassName = "ooui-carousel";
    public const string ItemClassName = "ooui-carousel-item";

    readonly List<(object? Item, Div Element)> slides = new();
    INotifyCollectionChanged? observed;
    int shownPosition = -1;
    double dragStartX;
    double dragStartY;
    bool dragging;

    public CarouselViewHandler() : base(Mapper) { }

    protected override Div CreatePlatformView()
    {
        var strip = new Div { ClassName = ClassName };
        strip.SetAttribute("tabindex", "0");
        strip.SetAttribute("role", "region");
        strip.SetAttribute("aria-roledescription", "carousel");
        return strip;
    }

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        platformView.AddEventListener("scroll", OnScrolled);
        platformView.AddEventListener("keydown", OnKeyDown);
        platformView.AddEventListener("pointerdown", OnPointerDown);
        platformView.AddEventListener("pointerup", OnPointerUp);
        platformView.AddEventListener("pointercancel", OnPointerCancel);
        VirtualView.ScrollToRequested += OnScrollToRequested;
        UpdateLayout();
        Rebuild();
    }

    protected override void DisconnectHandler(Div platformView)
    {
        platformView.RemoveEventListener("scroll", OnScrolled);
        platformView.RemoveEventListener("keydown", OnKeyDown);
        platformView.RemoveEventListener("pointerdown", OnPointerDown);
        platformView.RemoveEventListener("pointerup", OnPointerUp);
        platformView.RemoveEventListener("pointercancel", OnPointerCancel);
        VirtualView.ScrollToRequested -= OnScrollToRequested;
        Observe(null);
        slides.Clear();
        base.DisconnectHandler(platformView);
    }

    // The strip is laid out by CSS; an explicit frame would freeze its width.
    public override void PlatformArrange(Microsoft.Maui.Graphics.Rect frame) { }

    public static void MapItems(CarouselViewHandler handler, CarouselView view) => handler.Rebuild();

    public static void MapLayout(CarouselViewHandler handler, CarouselView view) => handler.UpdateLayout();

    public static void MapPosition(CarouselViewHandler handler, CarouselView view)
    {
        handler.SyncCurrentItem();
        handler.Show(view.Position, view.IsScrollAnimated);
    }

    public static void MapCurrentItem(CarouselViewHandler handler, CarouselView view)
    {
        var index = handler.IndexOf(view.CurrentItem);
        if (index >= 0 && index != view.Position)
            ((IElementController)view).SetValueFromRenderer(CarouselView.PositionProperty, index);
    }

    internal int Count => slides.Count;

    bool IsVertical => VirtualView.ItemsLayout is LinearItemsLayout { Orientation: ItemsLayoutOrientation.Vertical };

    void UpdateLayout()
    {
        var style = PlatformView.Style;
        var vertical = IsVertical;
        var peek = VirtualView.PeekAreaInsets;
        var spacing = VirtualView.ItemsLayout is LinearItemsLayout linear ? linear.ItemSpacing : 0;
        style["flex-direction"] = vertical ? "column" : "row";
        style["gap"] = $"{Css(spacing)}px";
        style["padding"] = vertical ? $"{Css(peek.Top)}px 0 {Css(peek.Bottom)}px" : $"0 {Css(peek.Right)}px 0 {Css(peek.Left)}px";
        style["scroll-padding"] = vertical ? $"{Css(peek.Top)}px 0 {Css(peek.Bottom)}px" : $"0 {Css(peek.Right)}px 0 {Css(peek.Left)}px";
        style["overflow-x"] = vertical ? "hidden" : VirtualView.IsSwipeEnabled ? "auto" : "hidden";
        style["overflow-y"] = vertical ? VirtualView.IsSwipeEnabled ? "auto" : "hidden" : "hidden";
        style["scroll-snap-type"] = vertical ? "y mandatory" : "x mandatory";
        style["scroll-behavior"] = VirtualView.IsScrollAnimated ? "smooth" : "auto";
        PlatformView.SetAttribute("data-orientation", vertical ? "vertical" : "horizontal");
    }

    static string Css(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    void Rebuild()
    {
        Observe(VirtualView.ItemsSource as INotifyCollectionChanged);
        foreach (var child in PlatformView.Children.ToArray())
            PlatformView.RemoveChild(child);
        slides.Clear();
        shownPosition = -1;
        if (MauiContext is null)
            return;
        var items = VirtualView.ItemsSource is IEnumerable source ? source.Cast<object?>().ToList() : [];
        for (var i = 0; i < items.Count; i++)
        {
            var slide = new Div { ClassName = ItemClassName };
            slide.SetAttribute("role", "group");
            slide.SetAttribute("aria-roledescription", "slide");
            slide.SetAttribute("aria-label", $"{i + 1} of {items.Count}");
            slide.AppendChild(CreateItemView(items[i]).ToOouiElement(MauiContext));
            PlatformView.AppendChild(slide);
            slides.Add((items[i], slide));
        }
        if (slides.Count == 0)
            return;
        var position = Math.Clamp(VirtualView.Position, 0, slides.Count - 1);
        if (position != VirtualView.Position)
            ((IElementController)VirtualView).SetValueFromRenderer(CarouselView.PositionProperty, position);
        SyncCurrentItem();
        Show(position, animated: false);
    }

    View CreateItemView(object? item)
    {
        var template = VirtualView.ItemTemplate is DataTemplateSelector selector
            ? selector.SelectTemplate(item, VirtualView)
            : VirtualView.ItemTemplate;
        if (template?.CreateContent() is View view)
        {
            view.BindingContext = item;
            return view;
        }
        return item as View ?? new MauiLabel { Text = item?.ToString() ?? string.Empty };
    }

    int IndexOf(object? item) => slides.FindIndex(slide => Equals(slide.Item, item));

    void SyncCurrentItem()
    {
        if (slides.Count == 0)
            return;
        var item = slides[Math.Clamp(VirtualView.Position, 0, slides.Count - 1)].Item;
        if (!Equals(VirtualView.CurrentItem, item))
            ((IElementController)VirtualView).SetValueFromRenderer(CarouselView.CurrentItemProperty, item);
    }

    /// <summary>Scrolls the strip to an item, unless it is already there (the user scrolled it there).</summary>
    void Show(int position, bool animated)
    {
        if (position < 0 || position >= slides.Count)
            return;
        for (var i = 0; i < slides.Count; i++)
            slides[i].Element.SetAttribute("aria-current", i == position ? "true" : "false");
        if (position == shownPosition)
            return;
        shownPosition = position;
        if (position == 0)
        {
            // The start of the strip; scrollTo on the strip itself never moves the page.
            PlatformView.Call("scrollTo", 0, 0);
            return;
        }
        // "nearest" keeps the page where it is when the carousel is in view.
        slides[position].Element.Call("scrollIntoView", new Dictionary<string, object>
        {
            ["behavior"] = animated ? "smooth" : "instant",
            ["block"] = "nearest",
            ["inline"] = "center",
        });
    }

    void OnScrolled(object? sender, TargetEventArgs args)
    {
        if (slides.Count == 0)
            return;
        var vertical = IsVertical;
        var offset = vertical ? args.ScrollY : args.ScrollX;
        var content = vertical ? args.ContentHeight : args.ContentWidth;
        // Equal slides: the offset over the scroll range says which one is in the middle.
        var range = content / slides.Count;
        if (range <= 0)
            return;
        var index = Math.Clamp((int)Math.Round(offset / range), 0, slides.Count - 1);
        VirtualView.IsScrolling = true;
        shownPosition = index;
        if (index != VirtualView.Position)
            ((IElementController)VirtualView).SetValueFromRenderer(CarouselView.PositionProperty, index);
        VirtualView.IsScrolling = false;
    }

    void OnKeyDown(object? sender, TargetEventArgs args)
    {
        var step = (args.Value, IsVertical) switch
        {
            ("ArrowRight", false) or ("ArrowDown", true) => 1,
            ("ArrowLeft", false) or ("ArrowUp", true) => -1,
            ("Home", _) => int.MinValue,
            ("End", _) => int.MaxValue,
            _ => 0,
        };
        if (step != 0)
            Step(step);
    }

    internal void Step(int step)
    {
        if (slides.Count == 0)
            return;
        var target = step switch
        {
            int.MinValue => 0,
            int.MaxValue => slides.Count - 1,
            _ => VirtualView.Position + step,
        };
        if (VirtualView.Loop)
            target = ((target % slides.Count) + slides.Count) % slides.Count;
        target = Math.Clamp(target, 0, slides.Count - 1);
        if (target != VirtualView.Position)
            VirtualView.Position = target;
    }

    // A mouse cannot swipe a scroll container, so a drag of more than a few pixels steps to the neighbour.
    void OnPointerDown(object? sender, TargetEventArgs args)
    {
        if (args.PointerType is "touch" || !VirtualView.IsSwipeEnabled)
            return;
        dragging = true;
        dragStartX = args.ClientX;
        dragStartY = args.ClientY;
        VirtualView.SetIsDragging(true);
    }

    void OnPointerUp(object? sender, TargetEventArgs args)
    {
        if (!dragging)
            return;
        dragging = false;
        VirtualView.SetIsDragging(false);
        var delta = IsVertical ? args.ClientY - dragStartY : args.ClientX - dragStartX;
        if (Math.Abs(delta) >= 40)
            Step(delta < 0 ? 1 : -1);
    }

    void OnPointerCancel(object? sender, TargetEventArgs args)
    {
        if (!dragging)
            return;
        dragging = false;
        VirtualView.SetIsDragging(false);
    }

    void OnScrollToRequested(object? sender, ScrollToRequestEventArgs args)
    {
        var index = args.Mode == ScrollToMode.Element ? IndexOf(args.Item) : args.Index;
        if (index >= 0 && index < slides.Count)
            ((IElementController)VirtualView).SetValueFromRenderer(CarouselView.PositionProperty, index);
        Show(index, args.IsAnimated);
    }

    void Observe(INotifyCollectionChanged? source)
    {
        if (ReferenceEquals(observed, source))
            return;
        if (observed is not null)
            observed.CollectionChanged -= OnItemsChanged;
        observed = source;
        if (observed is not null)
            observed.CollectionChanged += OnItemsChanged;
    }

    void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs args) => Rebuild();
}
