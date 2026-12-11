using System.Globalization;
using System.Numerics;
using System.Text;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Text;
using MauiColor = Microsoft.Maui.Graphics.Color;
using IImage = Microsoft.Maui.Graphics.IImage;

namespace Ooui.Maui.Handlers;

/// <summary>
/// An <see cref="ICanvas"/> that records drawing commands for an HTML canvas. A whole drawing goes to the browser in
/// one message, which replays it on the canvas's 2D context (see <c>oouiDraw</c> in the Ooui client), scaled to the
/// device pixel ratio so lines stay sharp.
/// </summary>
/// <remarks>
/// MAUI's conventions carry over: arc angles in degrees counter-clockwise, dash patterns in multiples of the stroke
/// width, <see cref="DrawString(string, float, float, HorizontalAlignment)"/> at the baseline. Text cannot be
/// measured without the browser, so <see cref="GetStringSize(string, IFont, float)"/> estimates. Images are drawn
/// from their encoded bytes (MAUI's non-platform <c>PlatformImage</c>, or any image that can save itself as PNG).
/// </remarks>
public sealed class BrowserCanvas : ICanvas
{
    sealed class State
    {
        public float StrokeSize = 1;
        public float[]? Dash;
        public float DashOffset;
        public string FontFamily = "";
        public int FontWeight = 400;
        public FontStyleType FontStyle = FontStyleType.Normal;
        public float FontSize = 12;
        public MauiColor FontColor = Microsoft.Maui.Graphics.Colors.Black;

        public State Copy() => (State)MemberwiseClone();
    }

    readonly List<object?[]> commands = new();
    readonly Stack<State> saved = new();
    State state = new();

    /// <summary>The recorded commands, for the browser.</summary>
    public IReadOnlyList<object?[]> Commands => commands;

    public float DisplayScale { get; set; } = 1;

    void Add(params object?[] command) => commands.Add(command);

    void Set(string property, object? value) => Add("set", property, value);

    static string Css(MauiColor? color) => color is null ? "rgba(0,0,0,0)" : color.ToRgbaHex(includeAlpha: true);

    public float StrokeSize
    {
        set
        {
            state.StrokeSize = value;
            Set("lineWidth", value);
            ApplyDash();
        }
    }

    public float MiterLimit { set => Set("miterLimit", value); }

    public MauiColor StrokeColor { set => Set("strokeStyle", Css(value)); }

    public Microsoft.Maui.Graphics.LineCap StrokeLineCap
    {
        set => Set("lineCap", value switch { Microsoft.Maui.Graphics.LineCap.Round => "round", Microsoft.Maui.Graphics.LineCap.Square => "square", _ => "butt" });
    }

    public Microsoft.Maui.Graphics.LineJoin StrokeLineJoin
    {
        set => Set("lineJoin", value switch { Microsoft.Maui.Graphics.LineJoin.Round => "round", Microsoft.Maui.Graphics.LineJoin.Bevel => "bevel", _ => "miter" });
    }

    public float[] StrokeDashPattern
    {
        set
        {
            state.Dash = value;
            ApplyDash();
        }
    }

    public float StrokeDashOffset
    {
        set
        {
            state.DashOffset = value;
            ApplyDash();
        }
    }

    // MAUI measures dashes in stroke widths, the canvas in pixels.
    void ApplyDash()
    {
        var size = Math.Max(state.StrokeSize, 0.0001f);
        var pattern = state.Dash is { Length: > 0 } dash ? dash.Select(value => value * size).ToArray() : [];
        Add("dash", pattern, state.DashOffset * size);
    }

    public MauiColor FillColor { set => Set("fillStyle", Css(value)); }

    public MauiColor FontColor { set => state.FontColor = value ?? Microsoft.Maui.Graphics.Colors.Black; }

    public IFont Font
    {
        set
        {
            state.FontFamily = value?.Name ?? "";
            state.FontWeight = value?.Weight ?? 400;
            state.FontStyle = value?.StyleType ?? FontStyleType.Normal;
        }
    }

    public float FontSize { set => state.FontSize = value; }

    public float Alpha { set => Set("globalAlpha", value); }

    public bool Antialias { set => Set("imageSmoothingEnabled", value); }

    public BlendMode BlendMode
    {
        set => Set("globalCompositeOperation", value switch
        {
            BlendMode.Normal => "source-over",
            BlendMode.Clear => "destination-out",
            BlendMode.Copy => "copy",
            BlendMode.SourceIn => "source-in",
            BlendMode.SourceOut => "source-out",
            BlendMode.SourceAtop => "source-atop",
            BlendMode.DestinationOver => "destination-over",
            BlendMode.DestinationIn => "destination-in",
            BlendMode.DestinationOut => "destination-out",
            BlendMode.DestinationAtop => "destination-atop",
            BlendMode.Xor => "xor",
            BlendMode.PlusDarker => "darken",
            BlendMode.PlusLighter => "lighter",
            BlendMode.ColorDodge => "color-dodge",
            BlendMode.ColorBurn => "color-burn",
            BlendMode.SoftLight => "soft-light",
            BlendMode.HardLight => "hard-light",
            _ => value.ToString().ToLowerInvariant(),
        });
    }

    // ----- Paths -----

    void AddPath(PathF path)
    {
        Add("beginPath");
        for (var segment = 0; segment < path.OperationCount; segment++)
        {
            var operation = path.GetSegmentInfo(segment, out _, out var arcAngleIndex, out var arcClockwiseIndex);
            var points = path.GetPointsForSegment(segment);
            switch (operation)
            {
                case PathOperation.Move when points.Length > 0:
                    Add("moveTo", points[0].X, points[0].Y);
                    break;
                case PathOperation.Line when points.Length > 0:
                    Add("lineTo", points[0].X, points[0].Y);
                    break;
                case PathOperation.Quad when points.Length > 1:
                    Add("quadraticCurveTo", points[0].X, points[0].Y, points[1].X, points[1].Y);
                    break;
                case PathOperation.Cubic when points.Length > 2:
                    Add("bezierCurveTo", points[0].X, points[0].Y, points[1].X, points[1].Y, points[2].X, points[2].Y);
                    break;
                case PathOperation.Arc when points.Length > 1:
                    AddArc(points[0].X, points[0].Y, points[1].X - points[0].X, points[1].Y - points[0].Y,
                        path.GetArcAngle(arcAngleIndex), path.GetArcAngle(arcAngleIndex + 1), path.GetArcClockwise(arcClockwiseIndex));
                    break;
                case PathOperation.Close:
                    Add("closePath");
                    break;
            }
        }
    }

    // MAUI: degrees, counter-clockwise from the x axis. Canvas: radians, clockwise (its y axis points down).
    void AddArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise)
    {
        var start = -startAngle * MathF.PI / 180f;
        var end = -endAngle * MathF.PI / 180f;
        Add("ellipse", x + width / 2, y + height / 2, Math.Abs(width / 2), Math.Abs(height / 2), 0, start, end, !clockwise);
    }

    void AddRoundedRectangle(float x, float y, float width, float height, float radius)
    {
        var r = Math.Max(0, Math.Min(radius, Math.Min(Math.Abs(width), Math.Abs(height)) / 2));
        Add("beginPath");
        Add("moveTo", x + r, y);
        Add("arcTo", x + width, y, x + width, y + height, r);
        Add("arcTo", x + width, y + height, x, y + height, r);
        Add("arcTo", x, y + height, x, y, r);
        Add("arcTo", x, y, x + width, y, r);
        Add("closePath");
    }

    public void DrawPath(PathF path)
    {
        if (path is null)
            return;
        AddPath(path);
        Add("stroke");
    }

    public void FillPath(PathF path, WindingMode windingMode)
    {
        if (path is null)
            return;
        AddPath(path);
        Add("fill", windingMode == WindingMode.EvenOdd ? "evenodd" : "nonzero");
    }

    public void SubtractFromClip(float x, float y, float width, float height) => Add("clipOut", x, y, width, height);

    public void ClipPath(PathF path, WindingMode windingMode = WindingMode.NonZero)
    {
        if (path is null)
            return;
        AddPath(path);
        Add("clip", windingMode == WindingMode.EvenOdd ? "evenodd" : "nonzero");
    }

    public void ClipRectangle(float x, float y, float width, float height)
    {
        Add("beginPath");
        Add("rect", x, y, width, height);
        Add("clip");
    }

    public void DrawLine(float x1, float y1, float x2, float y2)
    {
        Add("beginPath");
        Add("moveTo", x1, y1);
        Add("lineTo", x2, y2);
        Add("stroke");
    }

    public void DrawArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise, bool closed)
    {
        Add("beginPath");
        AddArc(x, y, width, height, startAngle, endAngle, clockwise);
        if (closed)
            Add("closePath");
        Add("stroke");
    }

    public void FillArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise)
    {
        Add("beginPath");
        Add("moveTo", x + width / 2, y + height / 2);
        AddArc(x, y, width, height, startAngle, endAngle, clockwise);
        Add("closePath");
        Add("fill");
    }

    public void DrawRectangle(float x, float y, float width, float height) => Add("strokeRect", x, y, width, height);

    public void FillRectangle(float x, float y, float width, float height) => Add("fillRect", x, y, width, height);

    public void DrawRoundedRectangle(float x, float y, float width, float height, float cornerRadius)
    {
        AddRoundedRectangle(x, y, width, height, cornerRadius);
        Add("stroke");
    }

    public void FillRoundedRectangle(float x, float y, float width, float height, float cornerRadius)
    {
        AddRoundedRectangle(x, y, width, height, cornerRadius);
        Add("fill");
    }

    public void DrawEllipse(float x, float y, float width, float height)
    {
        Add("beginPath");
        Add("ellipse", x + width / 2, y + height / 2, Math.Abs(width / 2), Math.Abs(height / 2), 0, 0, MathF.PI * 2);
        Add("stroke");
    }

    public void FillEllipse(float x, float y, float width, float height)
    {
        Add("beginPath");
        Add("ellipse", x + width / 2, y + height / 2, Math.Abs(width / 2), Math.Abs(height / 2), 0, 0, MathF.PI * 2);
        Add("fill");
    }

    // ----- Text -----

    string FontCss()
    {
        var family = string.IsNullOrWhiteSpace(state.FontFamily) ? "inherit" : $"\"{state.FontFamily.Replace("\"", "", StringComparison.Ordinal)}\"";
        var style = state.FontStyle switch { FontStyleType.Italic => "italic ", FontStyleType.Oblique => "oblique ", _ => "" };
        return string.Create(CultureInfo.InvariantCulture, $"{style}{state.FontWeight} {state.FontSize}px {family}");
    }

    void TextStyle(string align, string baseline)
    {
        Add("font", FontCss());
        Set("textAlign", align);
        Set("textBaseline", baseline);
    }

    static string Align(HorizontalAlignment alignment) => alignment switch
    {
        HorizontalAlignment.Center => "center",
        HorizontalAlignment.Right => "right",
        _ => "left",
    };

    public void DrawString(string value, float x, float y, HorizontalAlignment horizontalAlignment)
    {
        if (string.IsNullOrEmpty(value))
            return;
        Add("save");
        TextStyle(Align(horizontalAlignment), "alphabetic");
        Set("fillStyle", Css(state.FontColor));
        var line = 0;
        foreach (var text in value.Split('\n'))
            Add("fillText", text, x, y + line++ * state.FontSize * 1.2f);
        Add("restore");
    }

    public void DrawString(string value, float x, float y, float width, float height, HorizontalAlignment horizontalAlignment,
        VerticalAlignment verticalAlignment, TextFlow textFlow = TextFlow.ClipBounds, float lineSpacingAdjustment = 0)
    {
        if (string.IsNullOrEmpty(value))
            return;
        var lines = value.Split('\n');
        var lineHeight = state.FontSize * 1.2f + lineSpacingAdjustment;
        var blockHeight = lines.Length * lineHeight;
        var top = verticalAlignment switch
        {
            VerticalAlignment.Center => y + (height - blockHeight) / 2,
            VerticalAlignment.Bottom => y + height - blockHeight,
            _ => y,
        };
        var left = horizontalAlignment switch
        {
            HorizontalAlignment.Center => x + width / 2,
            HorizontalAlignment.Right => x + width,
            _ => x,
        };
        Add("save");
        if (textFlow == TextFlow.ClipBounds)
        {
            Add("beginPath");
            Add("rect", x, y, width, height);
            Add("clip");
        }
        TextStyle(Align(horizontalAlignment), "middle");
        Set("fillStyle", Css(state.FontColor));
        for (var i = 0; i < lines.Length; i++)
            Add("fillText", lines[i], left, top + i * lineHeight + lineHeight / 2);
        Add("restore");
    }

    /// <summary>Draws the attributed text's plain text in the current font.</summary>
    public void DrawText(IAttributedText value, float x, float y, float width, float height)
    {
        if (value?.Text is { } text)
            DrawString(text, x, y, width, height, HorizontalAlignment.Left, VerticalAlignment.Top, TextFlow.ClipBounds);
    }

    // ----- Transforms and state -----

    public void Rotate(float degrees, float x, float y)
    {
        Add("translate", x, y);
        Add("rotate", degrees * MathF.PI / 180f);
        Add("translate", -x, -y);
    }

    public void Rotate(float degrees) => Add("rotate", degrees * MathF.PI / 180f);

    public void Scale(float sx, float sy) => Add("scale", sx, sy);

    public void Translate(float tx, float ty) => Add("translate", tx, ty);

    public void ConcatenateTransform(Matrix3x2 transform) =>
        Add("transform", transform.M11, transform.M12, transform.M21, transform.M22, transform.M31, transform.M32);

    public void SaveState()
    {
        saved.Push(state.Copy());
        Add("save");
    }

    public bool RestoreState()
    {
        if (saved.Count == 0)
            return false;
        state = saved.Pop();
        Add("restore");
        return true;
    }

    public void ResetState()
    {
        while (saved.Count > 0)
        {
            saved.Pop();
            Add("restore");
        }
        state = new State();
        Add("reset");
    }

    public void SetShadow(SizeF offset, float blur, MauiColor color)
    {
        Set("shadowOffsetX", offset.Width);
        Set("shadowOffsetY", offset.Height);
        Set("shadowBlur", blur);
        Set("shadowColor", Css(color));
    }

    public void SetFillPaint(Paint paint, RectF rectangle)
    {
        switch (paint)
        {
            case SolidPaint solid:
                Set("fillStyle", Css(solid.Color));
                break;
            case LinearGradientPaint linear:
                Add("linearGradient",
                    rectangle.X + (float)linear.StartPoint.X * rectangle.Width, rectangle.Y + (float)linear.StartPoint.Y * rectangle.Height,
                    rectangle.X + (float)linear.EndPoint.X * rectangle.Width, rectangle.Y + (float)linear.EndPoint.Y * rectangle.Height,
                    Stops(linear));
                break;
            case RadialGradientPaint radial:
                var cx = rectangle.X + (float)radial.Center.X * rectangle.Width;
                var cy = rectangle.Y + (float)radial.Center.Y * rectangle.Height;
                var r = (float)radial.Radius * Math.Max(rectangle.Width, rectangle.Height);
                Add("radialGradient", cx, cy, 0f, cx, cy, r, Stops(radial));
                break;
            case GradientPaint gradient:
                Set("fillStyle", Css(gradient.GradientStops.FirstOrDefault()?.Color));
                break;
            case not null when paint.ForegroundColor is { } color:
                Set("fillStyle", Css(color));
                break;
        }
    }

    static object?[][] Stops(GradientPaint gradient) =>
        gradient.GetSortedStops().Select(stop => new object?[] { Math.Clamp(stop.Offset, 0, 1), Css(stop.Color) }).ToArray();

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IImage, string> dataUrls = new();

    /// <summary>
    /// Draws an image from its encoded bytes: MAUI's non-platform <c>PlatformImage</c> keeps them, any other image
    /// is asked to save itself as PNG. The browser decodes it once and draws it again when it has loaded.
    /// </summary>
    public void DrawImage(IImage image, float x, float y, float width, float height)
    {
        if (image is null)
            return;
        if (!dataUrls.TryGetValue(image, out var url))
        {
            url = DataUrl(image);
            if (url is null)
                return;
            dataUrls.AddOrUpdate(image, url);
        }
        Add("image", url, x, y, width, height);
    }

    static string? DataUrl(IImage image)
    {
        byte[] bytes;
        try
        {
            if (image is Microsoft.Maui.Graphics.Platform.PlatformImage platform)
                bytes = platform.Bytes;
            else
            {
                using var stream = new MemoryStream();
                image.Save(stream, ImageFormat.Png);
                bytes = stream.ToArray();
            }
        }
        catch (Exception ex) when (ex is NotImplementedException or NotSupportedException or PlatformNotSupportedException or InvalidOperationException)
        {
            return null;
        }
        if (bytes is not { Length: > 4 })
            return null;
        var type = bytes[0] == 0xFF && bytes[1] == 0xD8 ? "image/jpeg"
            : bytes[0] == (byte)'G' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' ? "image/gif"
            : bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F' ? "image/webp"
            : bytes[0] == (byte)'<' ? "image/svg+xml"
            : "image/png";
        return $"data:{type};base64,{Convert.ToBase64String(bytes)}";
    }

    /// <summary>An estimate, as the browser cannot be asked synchronously: half an em per character, 1.2 em high.</summary>
    public SizeF GetStringSize(string value, IFont font, float fontSize)
    {
        if (string.IsNullOrEmpty(value))
            return SizeF.Zero;
        var lines = value.Split('\n');
        return new SizeF(lines.Max(line => line.Length) * fontSize * 0.55f, lines.Length * fontSize * 1.2f);
    }

    public SizeF GetStringSize(string value, IFont font, float fontSize, HorizontalAlignment horizontalAlignment, VerticalAlignment verticalAlignment) =>
        GetStringSize(value, font, fontSize);

    /// <summary>The commands as JSON text, for tests and diagnostics.</summary>
    public override string ToString()
    {
        var text = new StringBuilder();
        foreach (var command in commands)
            text.Append(string.Join(' ', command.Select(part => Convert.ToString(part, CultureInfo.InvariantCulture)))).Append('\n');
        return text.ToString();
    }
}
