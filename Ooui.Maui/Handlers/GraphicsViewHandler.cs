using Microsoft.Maui;
using Microsoft.Maui.Graphics;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Renders a <see cref="IGraphicsView"/> on an HTML canvas. The browser reports the canvas size (and every change
/// of it); the drawable then draws into a <see cref="BrowserCanvas"/>, and the recorded commands are replayed in
/// the browser in one go. <c>Invalidate()</c> draws again. Pointer input becomes MAUI's interactions: press, drag and
/// release (touch drags that go up or down scroll the page instead) and hover.
/// </summary>
public class GraphicsViewHandler : OouiViewHandler<IGraphicsView, Canvas>
{
    public static readonly IPropertyMapper<IGraphicsView, GraphicsViewHandler> Mapper =
        new PropertyMapper<IGraphicsView, GraphicsViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IGraphicsView.Drawable)] = MapDrawable,
        };

    public static readonly CommandMapper<IGraphicsView, GraphicsViewHandler> CommandMapper = new(OouiViewMapper.CommandMapper)
    {
        [nameof(IGraphicsView.Invalidate)] = MapInvalidate,
    };

    public const string ClassName = "ooui-graphics";

    SizeF size;
    bool pressed;

    public GraphicsViewHandler() : base(Mapper, CommandMapper) { }

    /// <summary>The size the browser last reported, in CSS pixels (MAUI's device-independent units).</summary>
    public SizeF Size => size;

    /// <summary>The commands of the last drawing.</summary>
    public BrowserCanvas? LastDrawing { get; private set; }

    protected override Canvas CreatePlatformView()
    {
        var canvas = new Canvas { ClassName = ClassName };
        canvas.SetAttribute("role", "img");
        return canvas;
    }

    protected override void ConnectHandler(Canvas platformView)
    {
        base.ConnectHandler(platformView);
        platformView.AddEventListener("oouiresize", OnResized);
        platformView.AddEventListener("pointerdown", OnPointerDown);
        platformView.AddEventListener("pointermove", OnPointerMove);
        platformView.AddEventListener("pointerup", OnPointerUp);
        platformView.AddEventListener("pointercancel", OnPointerCancel);
        platformView.AddEventListener("mouseenter", OnPointerEnter);
        platformView.AddEventListener("mouseleave", OnPointerLeave);
    }

    protected override void DisconnectHandler(Canvas platformView)
    {
        platformView.RemoveEventListener("oouiresize", OnResized);
        platformView.RemoveEventListener("pointerdown", OnPointerDown);
        platformView.RemoveEventListener("pointermove", OnPointerMove);
        platformView.RemoveEventListener("pointerup", OnPointerUp);
        platformView.RemoveEventListener("pointercancel", OnPointerCancel);
        platformView.RemoveEventListener("mouseenter", OnPointerEnter);
        platformView.RemoveEventListener("mouseleave", OnPointerLeave);
        base.DisconnectHandler(platformView);
    }

    public override void PlatformArrange(Rect frame) { }

    public static void MapDrawable(GraphicsViewHandler handler, IGraphicsView view) => handler.Draw();

    public static void MapInvalidate(GraphicsViewHandler handler, IGraphicsView view, object? args) => handler.Draw();

    /// <summary>Sets the size, as the browser reports it. Tests call this instead of a browser.</summary>
    public void Resize(float width, float height)
    {
        if (width == size.Width && height == size.Height)
            return;
        size = new SizeF(width, height);
        Draw();
    }

    void OnResized(object? sender, TargetEventArgs args) => Resize((float)args.ClientWidth, (float)args.ClientHeight);

    void Draw()
    {
        if (PlatformView is null || VirtualView?.Drawable is not { } drawable)
            return;
        // Before the browser knows the size, a requested size is the best guess.
        var width = size.Width > 0 ? size.Width : (float)Math.Max(0, VirtualView.Width is > 0 and var w ? w : 0);
        var height = size.Height > 0 ? size.Height : (float)Math.Max(0, VirtualView.Height is > 0 and var h ? h : 0);
        if (width <= 0 || height <= 0)
            return;
        var canvas = new BrowserCanvas();
        drawable.Draw(canvas, new RectF(0, 0, width, height));
        LastDrawing = canvas;
        PlatformView.Call("oouiDraw", canvas.Commands);
    }

    // The position in the canvas: from the window position and the canvas box when the browser sent them (offsetX
    // refers to whatever element is under the pointer), otherwise offsetX.
    static PointF Position(TargetEventArgs args) => args.Width > 0
        ? new PointF((float)(args.ClientX - args.Left), (float)(args.ClientY - args.Top))
        : new PointF((float)args.OffsetX, (float)args.OffsetY);

    static PointF[] Points(TargetEventArgs args) => [Position(args)];

    bool Inside(TargetEventArgs args)
    {
        var point = Position(args);
        return point.X >= 0 && point.Y >= 0 && (size.Width <= 0 || point.X <= size.Width) && (size.Height <= 0 || point.Y <= size.Height);
    }

    void OnPointerDown(object? sender, TargetEventArgs args)
    {
        if (!VirtualView.IsEnabled)
            return;
        pressed = true;
        // The drag stays with the drawing when the pointer leaves it.
        if (args.PointerId >= 0)
            PlatformView.Call("setPointerCapture", args.PointerId);
        VirtualView.StartInteraction(Points(args));
    }

    void OnPointerMove(object? sender, TargetEventArgs args)
    {
        if (pressed)
            VirtualView.DragInteraction(Points(args));
        else if (args.PointerType is not "touch")
            VirtualView.MoveHoverInteraction(Points(args));
    }

    void OnPointerUp(object? sender, TargetEventArgs args)
    {
        if (!pressed)
            return;
        pressed = false;
        VirtualView.EndInteraction(Points(args), Inside(args));
    }

    void OnPointerCancel(object? sender, TargetEventArgs args)
    {
        if (!pressed)
            return;
        pressed = false;
        VirtualView.CancelInteraction();
    }

    void OnPointerEnter(object? sender, TargetEventArgs args) => VirtualView.StartHoverInteraction(Points(args));

    void OnPointerLeave(object? sender, TargetEventArgs args) => VirtualView.EndHoverInteraction();
}
