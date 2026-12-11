using Microsoft.Maui.Controls;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Layouts;

namespace Ooui.Maui.Handlers;

public class BorderHandler : ContentViewHandler, IBorderHandler
{
    public new static readonly IPropertyMapper<IContentView, BorderHandler> Mapper =
        new PropertyMapper<IContentView, BorderHandler>(ContentViewHandler.Mapper)
        {
            [nameof(IBorderView.Padding)] = MapPadding,
            [nameof(IStroke.Stroke)] = MapStroke,
            [nameof(IStroke.StrokeThickness)] = MapStroke,
            [nameof(IBorderStroke.Shape)] = MapStroke,
        };

    public BorderHandler() : base(Mapper) { }

    IBorderView IBorderHandler.VirtualView => (IBorderView)VirtualView;
    object IBorderHandler.PlatformView => PlatformView;

    public static void MapPadding(BorderHandler handler, IContentView content) =>
        OouiStyle.SetThickness(handler.PlatformView.Style, content.Padding);

    public static void MapStroke(BorderHandler handler, IContentView content)
    {
        var border = (IBorderView)content;
        // Without a stroke brush MAUI draws no outline; a CSS border without a color would use the text color.
        var visible = border.StrokeThickness > 0 && border.Stroke is not null;
        handler.PlatformView.Style.BorderWidth = visible ? border.StrokeThickness : 0;
        handler.PlatformView.Style.BorderStyle = visible ? "solid" : "none";
        handler.PlatformView.Style.BorderColor = visible ? OouiStyle.ToCss(border.Stroke) : null;
        handler.PlatformView.Style.BorderRadius = border.Shape switch
        {
            Microsoft.Maui.Controls.Shapes.RoundRectangle rounded => FormattableString.Invariant($"{rounded.CornerRadius.TopLeft}px {rounded.CornerRadius.TopRight}px {rounded.CornerRadius.BottomRight}px {rounded.CornerRadius.BottomLeft}px"),
            Microsoft.Maui.Controls.Shapes.Rectangle rectangle => FormattableString.Invariant($"{rectangle.RadiusX}px {rectangle.RadiusY}px"),
            _ => null,
        };
        handler.PlatformView.Style.Overflow = border.Shape is Microsoft.Maui.Controls.Shapes.RoundRectangle or Microsoft.Maui.Controls.Shapes.Rectangle ? "hidden" : null;
    }
}
