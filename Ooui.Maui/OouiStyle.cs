using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics;

namespace Ooui.Maui;

internal static class OouiStyle
{
    sealed class DisplayState
    {
        public string? Natural;
        public bool Hidden;
    }

    static readonly ConditionalWeakTable<Element, DisplayState> displays = new();

    /// <summary>
    /// Sets the CSS display a handler's element needs (flex for a stack, grid for a grid, block for a label).
    /// Handlers must use this instead of writing <c>Style.Display</c>: <see cref="SetVisible"/> hides an element
    /// with <c>display: none</c> and has to know which value to restore when MAUI makes it visible again.
    /// Writing <c>null</c> on show used to reset every stack to <c>display: inherit</c>, so spacing, direction and
    /// alignment were silently lost.
    /// </summary>
    public static void SetDisplay(Element element, string? display)
    {
        var state = displays.GetOrCreateValue(element);
        state.Natural = display;
        if (!state.Hidden)
            element.Style.Display = display;
    }

    /// <summary>Maps MAUI visibility to <c>display: none</c>, restoring the display set with <see cref="SetDisplay"/>.</summary>
    public static void SetVisible(Element element, bool visible)
    {
        var state = displays.GetOrCreateValue(element);
        state.Hidden = !visible;
        element.Style.Display = visible ? state.Natural : "none";
    }

    public static string? ToCss(Microsoft.Maui.Graphics.Color? color) => color?.ToRgbaHex(includeAlpha: true);

    /// <summary>A stroke can only carry one color in CSS; a gradient contributes its start color.</summary>
    public static string? ToCss(Paint? paint) => paint switch
    {
        SolidPaint solid => ToCss(solid.Color),
        GradientPaint gradient => ToCss(gradient.StartColor ?? gradient.GradientStops?.FirstOrDefault()?.Color),
        _ => null,
    };

    /// <summary>
    /// Turns a MAUI paint into the CSS that paints an element's background. A solid paint becomes a
    /// background color; gradients become background images. Unknown paints clear both, so switching
    /// from a gradient to a solid color (or back) never leaves the previous value behind.
    /// </summary>
    /// <summary>
    /// A text input with a MAUI background is drawn by the app, so the browser's own frame (the inset border
    /// and the search field look) goes. Without a background the input keeps the browser's default look,
    /// as it keeps the platform look on Android, iOS and Windows.
    /// </summary>
    public static void SetInputChrome(Element element, Paint? background)
    {
        var custom = background is not null;
        element.Style["border"] = custom ? "none" : null;
        element.Style["appearance"] = custom ? "none" : null;
        element.Style["-webkit-appearance"] = custom ? "none" : null;
    }

    public static void SetBackground(Style style, Paint? paint)
    {
        switch (paint)
        {
            case SolidPaint solid:
                style.BackgroundColor = ToCss(solid.Color);
                style["background-image"] = null;
                break;
            case GradientPaint gradient:
                style.BackgroundColor = null;
                style["background-image"] = ToCssGradient(gradient);
                break;
            default:
                style.BackgroundColor = null;
                style["background-image"] = null;
                break;
        }
    }

    static string? ToCssGradient(GradientPaint paint)
    {
        var stops = paint.GradientStops;
        if (stops is null || stops.Length == 0) return null;
        var cssStops = string.Join(", ", stops
            .Where(stop => stop is not null && stop.Color is not null)
            .OrderBy(stop => stop.Offset)
            .Select(stop => FormattableString.Invariant($"{ToCss(stop.Color)} {stop.Offset * 100:0.###}%")));
        if (cssStops.Length == 0) return null;
        return paint switch
        {
            // MAUI gradient points are fractions of the element box; CSS expects percentages.
            LinearGradientPaint linear => FormattableString.Invariant(
                $"linear-gradient({GradientAngle(linear.StartPoint, linear.EndPoint):0.###}deg, {cssStops})"),
            RadialGradientPaint radial => FormattableString.Invariant(
                $"radial-gradient(circle at {radial.Center.X * 100:0.###}% {radial.Center.Y * 100:0.###}%, {cssStops})"),
            _ => null,
        };
    }

    static double GradientAngle(Point start, Point end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        if (dx == 0 && dy == 0) return 180; // CSS default: top to bottom.
        return (Math.Atan2(dx, -dy) * 180 / Math.PI + 360) % 360;
    }

    /// <summary>Maps MAUI's radius/offset/opacity shadow onto a CSS box-shadow.</summary>
    public static void SetShadow(Style style, IShadow? shadow)
    {
        if (shadow is null || shadow.Paint is null)
        {
            style["box-shadow"] = null;
            return;
        }
        var color = ToCss(shadow.Paint);
        if (color is null)
        {
            style["box-shadow"] = null;
            return;
        }
        var opacity = Math.Clamp(shadow.Opacity, 0f, 1f);
        style["box-shadow"] = FormattableString.Invariant(
            $"{shadow.Offset.X:0.###}px {shadow.Offset.Y:0.###}px {Math.Max(0, shadow.Radius):0.###}px {WithOpacity(color, opacity)}");
    }

    static string WithOpacity(string color, float opacity)
    {
        var r = Convert.ToInt32(color.Substring(1, 2), 16);
        var g = Convert.ToInt32(color.Substring(3, 2), 16);
        var b = Convert.ToInt32(color.Substring(5, 2), 16);
        var a = color.Length >= 9 ? Convert.ToInt32(color.Substring(7, 2), 16) / 255f : 1f;
        return FormattableString.Invariant($"rgba({r}, {g}, {b}, {a * opacity:0.###})");
    }

    /// <summary>
    /// Writes a size request. MAUI uses -1 for "not requested", which has to clear the CSS value: a negative
    /// width is invalid CSS, so the browser would ignore the write and keep the previous size.
    /// </summary>
    public static void SetSize(Style style, string property, double value) =>
        SetDimension(style, property, value < 0 ? double.NaN : value);

    public static void SetDimension(Style style, string property, double value)
    {
        style[property] = double.IsNaN(value) || double.IsInfinity(value)
            ? null
            : value.ToString(System.Globalization.CultureInfo.InvariantCulture) + "px";
    }

    public static void SetThickness(Style style, Thickness thickness, bool padding = true)
    {
        var prefix = padding ? "padding" : "margin";
        SetDimension(style, $"{prefix}-top", thickness.Top);
        SetDimension(style, $"{prefix}-right", thickness.Right);
        SetDimension(style, $"{prefix}-bottom", thickness.Bottom);
        SetDimension(style, $"{prefix}-left", thickness.Left);
    }

    public static string ToCss(Microsoft.Maui.Primitives.LayoutAlignment alignment) => alignment switch
    {
        Microsoft.Maui.Primitives.LayoutAlignment.Start => "start",
        Microsoft.Maui.Primitives.LayoutAlignment.Center => "center",
        Microsoft.Maui.Primitives.LayoutAlignment.End => "end",
        _ => "stretch",
    };

    public static void SetTextColor(Element element, ITextStyle? text)
    {
        if (text is not null) element.Style.Color = ToCss(text.TextColor);
    }

    public static void SetFont(Element element, ITextStyle? text)
    {
        if (text is null) return;
        // Browsers give buttons and inputs their own system font; MAUI controls without a family use the app font.
        element.Style.FontFamily = string.IsNullOrEmpty(text.Font.Family) ? "inherit" : text.Font.Family;
        element.Style.FontSize = text.Font.Size > 0 ? text.Font.Size : null;
        element.Style.FontWeight = text.Font.Weight switch
        {
            FontWeight.Regular => null,
            var weight => ((int)weight).ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        element.Style.FontStyle = text.Font.Slant != FontSlant.Default ? "italic" : null;
    }

    public static bool HasCustomFormat(string? format, string defaultFormat) =>
        !string.IsNullOrEmpty(format) && format != defaultFormat;
    // Native date and time inputs always use the browser locale. A custom Format therefore needs a
    // visible text of its own with the still working native input laid transparently on top of it.
    public static void SetOverlay(Span display, Input input, bool custom, Paint? background = null)
    {
        // With a MAUI background the app draws the field, so neither the text nor the native input has a frame
        // of its own; without one the picker keeps a plain browser-like frame.
        var framed = background is null;
        display.Style["border"] = framed ? "1px solid #b0b0b0" : "none";
        display.Style["border-radius"] = framed ? "4px" : null;
        display.Style["background-color"] = framed ? "#ffffff" : "transparent";
        input.Style["border"] = framed ? null : "none";
        input.Style["background-color"] = framed ? null : "transparent";
        input.Style["font"] = null;
        if (custom)
        {
            display.Style["display"] = "flex";
            display.Style["align-items"] = "center";
            display.Style["box-sizing"] = "border-box";
            display.Style["height"] = "100%";
            display.Style["padding"] = framed ? "6px 10px" : "0 2px";
            input.Style["position"] = "absolute";
            input.Style["inset"] = "0";
            input.Style["width"] = "100%";
            input.Style["height"] = "100%";
            input.Style["opacity"] = "0";
            input.Style["cursor"] = "pointer";
        }
        else
        {
            display.Style["display"] = "none";
            display.Style["padding"] = null;
            input.Style["position"] = null;
            input.Style["inset"] = null;
            // The native input fills the picker, so a HeightRequest or a stretched width reaches it.
            input.Style["width"] = "100%";
            input.Style["height"] = "100%";
            input.Style["box-sizing"] = "border-box";
            input.Style["opacity"] = null;
            input.Style["cursor"] = null;
        }
    }
}
