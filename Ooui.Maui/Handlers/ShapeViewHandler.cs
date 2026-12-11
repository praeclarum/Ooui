using System.Numerics;
using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using Shapes = Microsoft.Maui.Controls.Shapes;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Renders the shapes (<c>Rectangle</c>, <c>RoundRectangle</c>, <c>Ellipse</c>, <c>Line</c>, <c>Polyline</c>,
/// <c>Polygon</c> and <c>Path</c>) the way MAUI draws them on Windows: MAUI's own <see cref="ShapeDrawable"/> draws
/// the shape into a <see cref="BrowserCanvas"/>, and the browser replays it on a canvas that fills the view. The view
/// is a box of its own, so a shape stretches like any other view; a shape without a requested size and with a
/// geometry of its own (a line, a polygon, a path) takes the size of its geometry, as in MAUI's measure.
/// </summary>
public class ShapeViewHandler : OouiViewHandler<IShapeView, Div>
{
    public static readonly IPropertyMapper<IShapeView, ShapeViewHandler> Mapper =
        new PropertyMapper<IShapeView, ShapeViewHandler>(OouiViewMapper.Mapper)
        {
            // The shape draws its own background (a Fill wins over it), so the box stays transparent.
            [nameof(IView.Background)] = MapBackground,
            [nameof(IShapeView.Shape)] = MapShape,
            [nameof(IShapeView.Aspect)] = MapShape,
            [nameof(IShapeView.Fill)] = MapBackground,
            [nameof(IStroke.Stroke)] = MapRedraw,
            [nameof(IStroke.StrokeThickness)] = MapShape,
            [nameof(IStroke.StrokeDashPattern)] = MapRedraw,
            [nameof(IStroke.StrokeDashOffset)] = MapRedraw,
            [nameof(IStroke.StrokeLineCap)] = MapRedraw,
            [nameof(IStroke.StrokeLineJoin)] = MapRedraw,
            [nameof(IStroke.StrokeMiterLimit)] = MapRedraw,
            [nameof(IView.Width)] = MapSize,
            [nameof(IView.Height)] = MapSize,
        };

    public const string ClassName = "ooui-shape";

    readonly Canvas canvas = new() { ClassName = ClassName + "-canvas" };
    SizeF size;

    public ShapeViewHandler() : base(Mapper) { }

    /// <summary>The size the browser last reported, in CSS pixels.</summary>
    public SizeF Size => size;

    /// <summary>The commands of the last drawing.</summary>
    public BrowserCanvas? LastDrawing { get; private set; }

    protected override Div CreatePlatformView()
    {
        var box = new Div { ClassName = ClassName };
        box.AppendChild(canvas);
        return box;
    }

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        canvas.AddEventListener("oouiresize", OnResized);
    }

    protected override void DisconnectHandler(Div platformView)
    {
        canvas.RemoveEventListener("oouiresize", OnResized);
        base.DisconnectHandler(platformView);
    }

    // MAUI measures a shape from its geometry when the platform reports no size of its own.
    public override Microsoft.Maui.Graphics.Size GetDesiredSize(double widthConstraint, double heightConstraint) =>
        Microsoft.Maui.Graphics.Size.Zero;

    public override void PlatformArrange(Rect frame) { }

    public static void MapRedraw(ShapeViewHandler handler, IShapeView view) => handler.Draw();

    /// <summary>
    /// As on the other platforms, the background fills the shape when it has no <c>Fill</c>; with a <c>Fill</c>, the
    /// background is the box behind the shape.
    /// </summary>
    public static void MapBackground(ShapeViewHandler handler, IShapeView view)
    {
        OouiStyle.SetBackground(handler.PlatformView.Style, view.Fill is null ? null : view.Background);
        handler.Draw();
    }

    public static void MapShape(ShapeViewHandler handler, IShapeView view)
    {
        handler.UpdateNaturalSize();
        handler.Draw();
    }

    public static void MapSize(ShapeViewHandler handler, IShapeView view)
    {
        OouiStyle.SetSize(handler.PlatformView.Style, "width", view.Width);
        OouiStyle.SetSize(handler.PlatformView.Style, "height", view.Height);
        handler.UpdateNaturalSize();
        handler.Draw();
    }

    /// <summary>Sets the size, as the browser reports it. Tests call this instead of a browser.</summary>
    public void Resize(float width, float height)
    {
        if (width == size.Width && height == size.Height)
            return;
        size = new SizeF(width, height);
        Draw();
    }

    void OnResized(object? sender, TargetEventArgs args) => Resize((float)args.ClientWidth, (float)args.ClientHeight);

    /// <summary>A line, polyline, polygon or path without a requested size is as large as its geometry.</summary>
    void UpdateNaturalSize()
    {
        if (PlatformView is null || VirtualView is not Shapes.Shape shape)
            return;
        var geometric = shape is Shapes.Line or Shapes.Polyline or Shapes.Polygon or Shapes.Path;
        Microsoft.Maui.Graphics.Size natural = default;
        if (geometric && (shape.WidthRequest < 0 || shape.HeightRequest < 0))
        {
            try
            {
                var bounds = shape.GetPath().GetBoundsByFlattening(1);
                natural = new Microsoft.Maui.Graphics.Size(
                    Math.Max(0, bounds.Right) + shape.StrokeThickness,
                    Math.Max(0, bounds.Bottom) + shape.StrokeThickness);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NullReferenceException)
            {
                natural = default;
            }
        }
        var style = PlatformView.Style;
        style["min-width"] = shape.WidthRequest < 0 && natural.Width > 0 ? natural.Width : null;
        style["min-height"] = shape.HeightRequest < 0 && natural.Height > 0 ? natural.Height : null;
    }

    void Draw()
    {
        if (PlatformView is null || VirtualView is null)
            return;
        var width = size.Width > 0 ? size.Width : (float)Math.Max(0, VirtualView.Width is > 0 and var w ? w : 0);
        var height = size.Height > 0 ? size.Height : (float)Math.Max(0, VirtualView.Height is > 0 and var h ? h : 0);
        if (width <= 0 || height <= 0)
            return;
        var drawable = new ShapeDrawable(VirtualView);
        drawable.UpdateWindingMode(WindingOf(VirtualView));
        drawable.UpdateRenderTransform(TransformOf(VirtualView));
        var recorder = new BrowserCanvas();
        drawable.Draw(recorder, new RectF(0, 0, width, height));
        LastDrawing = recorder;
        canvas.Call("oouiDraw", recorder.Commands);
    }

    static WindingMode WindingOf(IShapeView view)
    {
        var rule = view switch
        {
            Shapes.Polygon polygon => polygon.FillRule,
            Shapes.Polyline polyline => polyline.FillRule,
            Shapes.Path { Data: Shapes.PathGeometry geometry } => geometry.FillRule,
            Shapes.Path { Data: Shapes.GeometryGroup group } => group.FillRule,
            _ => Shapes.FillRule.Nonzero,
        };
        return rule == Shapes.FillRule.EvenOdd ? WindingMode.EvenOdd : WindingMode.NonZero;
    }

    static Matrix3x2? TransformOf(IShapeView view)
    {
        if (view is not Shapes.Path { RenderTransform: { } transform })
            return null;
        var m = transform.Value;
        return new Matrix3x2((float)m.M11, (float)m.M12, (float)m.M21, (float)m.M22, (float)m.OffsetX, (float)m.OffsetY);
    }
}
