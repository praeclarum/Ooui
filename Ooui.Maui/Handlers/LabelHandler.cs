using Microsoft.Maui.Handlers;

namespace Ooui.Maui.Handlers;

public class LabelHandler : OouiViewHandler<ILabel, Span>, ILabelHandler
{
    public static readonly IPropertyMapper<ILabel, LabelHandler> Mapper =
        new PropertyMapper<ILabel, LabelHandler>(OouiViewMapper.Mapper)
        {
            [nameof(ILabel.Text)] = MapText,
            [nameof(Microsoft.Maui.Controls.Label.FormattedText)] = MapText,
            [nameof(ITextStyle.TextColor)] = MapTextColor,
            [nameof(ITextStyle.Font)] = MapFont,
            [nameof(ITextStyle.CharacterSpacing)] = MapCharacterSpacing,
            [nameof(ITextAlignment.HorizontalTextAlignment)] = MapHorizontalTextAlignment,
            [nameof(ILabel.LineHeight)] = MapLineHeight,
            [nameof(ILabel.Padding)] = MapPadding,
            [nameof(ILabel.TextDecorations)] = MapTextDecorations,
            [nameof(Microsoft.Maui.Controls.Label.LineBreakMode)] = MapLineBreakMode,
            [nameof(Microsoft.Maui.Controls.Label.MaxLines)] = MapLineBreakMode,
        };

    public LabelHandler() : base(Mapper) { }

    ILabel ILabelHandler.VirtualView => VirtualView;
    object ILabelHandler.PlatformView => PlatformView;

    protected override Span CreatePlatformView()
    {
        var span = new Span();
        OouiStyle.SetDisplay(span, "block");
        return span;
    }

    /// <summary>
    /// Plain text, or the spans of <c>FormattedText</c>: each span is an HTML span with its own color, background,
    /// font, decorations, spacing and line height (unset values come from the label), and a span with a
    /// <see cref="Microsoft.Maui.Controls.TapGestureRecognizer"/> is a link-like target of its own.
    /// </summary>
    public static void MapText(LabelHandler handler, ILabel label)
    {
        handler.ClearSpans();
        if (label is Microsoft.Maui.Controls.Label { FormattedText: { Spans.Count: > 0 } formatted } controlsLabel)
        {
            handler.PlatformView.Text = null;
            foreach (Node child in handler.PlatformView.Children.ToArray())
                handler.PlatformView.RemoveChild(child);
            foreach (var span in formatted.Spans)
                handler.PlatformView.AppendChild(handler.CreateSpan(controlsLabel, span));
        }
        else
        {
            handler.PlatformView.Text = label.Text;
        }
    }

    readonly List<(Element Element, string Event, TargetEventHandler Handler)> spanListeners = [];

    void ClearSpans()
    {
        foreach (var (element, name, listener) in spanListeners)
            element.RemoveEventListener(name, listener);
        spanListeners.Clear();
    }

    Span CreateSpan(Microsoft.Maui.Controls.Label label, Microsoft.Maui.Controls.Span span)
    {
        var element = new Span { Text = span.Text ?? string.Empty };
        var style = element.Style;
        if (span.TextColor is not null) style.Color = OouiStyle.ToCss(span.TextColor);
        if (span.BackgroundColor is not null) style.BackgroundColor = OouiStyle.ToCss(span.BackgroundColor);
        if (!string.IsNullOrEmpty(span.FontFamily)) style.FontFamily = span.FontFamily;
        if (span.IsSet(Microsoft.Maui.Controls.Span.FontSizeProperty) && span.FontSize > 0) style.FontSize = span.FontSize;
        if (span.FontAttributes.HasFlag(Microsoft.Maui.Controls.FontAttributes.Bold)) style.FontWeight = "700";
        if (span.FontAttributes.HasFlag(Microsoft.Maui.Controls.FontAttributes.Italic)) style.FontStyle = "italic";
        if (span.CharacterSpacing != 0) OouiStyle.SetDimension(style, "letter-spacing", span.CharacterSpacing);
        if (span.LineHeight >= 0) style.LineHeight = span.LineHeight;
        style.TextDecoration = span.TextDecorations switch
        {
            Microsoft.Maui.TextDecorations.Underline => "underline",
            Microsoft.Maui.TextDecorations.Strikethrough => "line-through",
            Microsoft.Maui.TextDecorations.Underline | Microsoft.Maui.TextDecorations.Strikethrough => "underline line-through",
            _ => null,
        };
        var taps = span.GestureRecognizers.OfType<Microsoft.Maui.Controls.TapGestureRecognizer>().ToList();
        if (taps.Count > 0)
        {
            element.SetAttribute("role", "link");
            element.SetAttribute("tabindex", "0");
            style["cursor"] = "pointer";
            void Tap() { foreach (var tap in taps) tap.SendTapped(label); }
            TargetEventHandler click = (_, _) => Tap();
            TargetEventHandler key = (_, args) => { if (args.Value is "Enter" or " ") Tap(); };
            element.Click += click;
            element.AddEventListener("keydown", key);
            spanListeners.Add((element, "click", click));
            spanListeners.Add((element, "keydown", key));
        }
        return element;
    }

    public static void MapTextColor(LabelHandler handler, ILabel label) =>
        handler.PlatformView.Style.Color = OouiStyle.ToCss(label.TextColor);

    public static void MapFont(LabelHandler handler, ILabel label) => OouiStyle.SetFont(handler.PlatformView, label);

    public static void MapCharacterSpacing(LabelHandler handler, ILabel label) =>
        OouiStyle.SetDimension(handler.PlatformView.Style, "letter-spacing", label.CharacterSpacing);

    public static void MapHorizontalTextAlignment(LabelHandler handler, ILabel label) =>
        handler.PlatformView.Style.TextAlign = label.HorizontalTextAlignment.ToString().ToLowerInvariant();

    public static void MapLineHeight(LabelHandler handler, ILabel label) =>
        handler.PlatformView.Style.LineHeight = label.LineHeight >= 0 ? label.LineHeight : null;

    public static void MapPadding(LabelHandler handler, ILabel label) => OouiStyle.SetThickness(handler.PlatformView.Style, label.Padding);

    /// <summary>
    /// Wrapping keeps the line breaks of the text, as MAUI does; the truncation modes end the single line with an
    /// ellipsis (head and middle truncation are shown as tail truncation); <c>MaxLines</c> clamps wrapped text.
    /// </summary>
    public static void MapLineBreakMode(LabelHandler handler, ILabel label)
    {
        var mode = (label as Microsoft.Maui.Controls.Label)?.LineBreakMode ?? LineBreakMode.WordWrap;
        var maxLines = (label as Microsoft.Maui.Controls.Label)?.MaxLines ?? -1;
        var style = handler.PlatformView.Style;
        var truncate = mode is LineBreakMode.HeadTruncation or LineBreakMode.MiddleTruncation or LineBreakMode.TailTruncation;
        var wraps = mode is LineBreakMode.WordWrap or LineBreakMode.CharacterWrap;
        var clamp = wraps && maxLines > 0;

        style["white-space"] = wraps ? "pre-line" : "pre";
        style["overflow-wrap"] = mode == LineBreakMode.WordWrap ? "break-word" : null;
        style["word-break"] = mode == LineBreakMode.CharacterWrap ? "break-all" : null;
        style["overflow"] = truncate || clamp ? "hidden" : null;
        style["text-overflow"] = truncate ? "ellipsis" : null;
        style["-webkit-line-clamp"] = clamp ? maxLines : null;
        style["-webkit-box-orient"] = clamp ? "vertical" : null;
        OouiStyle.SetDisplay(handler.PlatformView, clamp ? "-webkit-box" : "block");
    }

    public static void MapTextDecorations(LabelHandler handler, ILabel label) =>
        handler.PlatformView.Style.TextDecoration = label.TextDecorations switch
        {
            Microsoft.Maui.TextDecorations.Underline => "underline",
            Microsoft.Maui.TextDecorations.Strikethrough => "line-through",
            _ => null,
        };
}
