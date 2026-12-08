using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Ooui.Maui.Handlers;

public class ButtonHandler : OouiViewHandler<IButton, Button>, IButtonHandler
{
    public static readonly IPropertyMapper<IButton, ButtonHandler> Mapper =
        new PropertyMapper<IButton, ButtonHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IText.Text)] = MapText,
            [nameof(Microsoft.Maui.IImage.Source)] = MapImageSource,
            [nameof(Microsoft.Maui.Controls.Button.ImageSource)] = MapImageSource,
            [nameof(Microsoft.Maui.Controls.Button.ContentLayout)] = MapImageSource,
            [nameof(ITextStyle.TextColor)] = (handler, button) => OouiStyle.SetTextColor((Element)handler.PlatformView!, button as ITextStyle),
            [nameof(ITextStyle.Font)] = (handler, button) => OouiStyle.SetFont((Element)handler.PlatformView!, button as ITextStyle),
            [nameof(IButton.Padding)] = MapPadding,
            [nameof(IButtonStroke.StrokeThickness)] = MapStroke,
            [nameof(IButtonStroke.StrokeColor)] = MapStroke,
            [nameof(IButtonStroke.CornerRadius)] = MapStroke,
        };

    public ImageSourcePartLoader ImageSourceLoader { get; }

    IButton IButtonHandler.VirtualView => VirtualView;
    object IButtonHandler.PlatformView => PlatformView;
    ImageSourcePartLoader IButtonHandler.ImageSourceLoader => ImageSourceLoader;

    public ButtonHandler() : base(Mapper)
    {
        ImageSourceLoader = new ImageSourcePartLoader(new ImageSourceSetter(this));
    }

    sealed class ImageSourceSetter(ButtonHandler handler) : IImageSourcePartSetter
    {
        public IElementHandler Handler => handler;
        public IImageSourcePart? ImageSourcePart => handler.VirtualView as IImageSourcePart;
        public void SetImageSource(object? platformImage) { }
    }

    protected override Button CreatePlatformView() => new();

    bool isPressed;
    bool releasedByPointer;

    protected override void ConnectHandler(Button platformView)
    {
        base.ConnectHandler(platformView);
        platformView.Click += OnClick;
        platformView.AddEventListener("mousedown", OnPointerPressed);
        platformView.AddEventListener("mouseup", OnPointerReleased);
        platformView.AddEventListener("mouseleave", OnPointerCanceled);
    }

    protected override void DisconnectHandler(Button platformView)
    {
        platformView.Click -= OnClick;
        platformView.RemoveEventListener("mousedown", OnPointerPressed);
        platformView.RemoveEventListener("mouseup", OnPointerReleased);
        platformView.RemoveEventListener("mouseleave", OnPointerCanceled);
        isPressed = releasedByPointer = false;
        base.DisconnectHandler(platformView);
    }

    // Pressed and Released follow the mouse, so a Pressed visual state shows while the button is held down.
    void OnPointerPressed(object? sender, TargetEventArgs args)
    {
        releasedByPointer = false;
        if (isPressed) return;
        isPressed = true;
        VirtualView.Pressed();
    }

    void OnPointerReleased(object? sender, TargetEventArgs args)
    {
        if (!isPressed) return;
        isPressed = false;
        releasedByPointer = true;
        VirtualView.Released();
        OouiVisualStates.Refresh(PlatformView);
    }

    void OnPointerCanceled(object? sender, TargetEventArgs args)
    {
        if (!isPressed) return;
        isPressed = false;
        VirtualView.Released();
    }

    void OnClick(object? sender, TargetEventArgs args)
    {
        // A click from the keyboard (Enter, Space) or from script arrives without mouse events.
        if (!releasedByPointer)
        {
            VirtualView.Pressed();
            VirtualView.Released();
        }
        releasedByPointer = false;
        VirtualView.Clicked();
        OouiVisualStates.Refresh(PlatformView);
    }

    Element? icon;
    Span? label;

    public static void MapText(ButtonHandler handler, IButton button) => handler.UpdateContent();

    public static void MapImageSource(ButtonHandler handler, IButton button) => handler.UpdateContent();

    /// <summary>
    /// A button without an image is the browser button with its text. With an <c>ImageSource</c> it holds the
    /// icon and the text side by side as <c>ContentLayout</c> says: a <see cref="FontImageSource"/> becomes a
    /// glyph in its font, any other source an image.
    /// </summary>
    void UpdateContent()
    {
        var text = (VirtualView as IText)?.Text;
        var source = (VirtualView as Microsoft.Maui.Controls.Button)?.ImageSource;
        var iconElement = CreateIcon(source);
        if (iconElement is null)
        {
            icon = null;
            label = null;
            OouiStyle.SetDisplay(PlatformView, null);
            PlatformView.Style["flex-direction"] = null;
            PlatformView.Style["gap"] = null;
            PlatformView.Style["align-items"] = null;
            PlatformView.Style["justify-content"] = null;
            PlatformView.Text = text ?? string.Empty;
            return;
        }

        icon = iconElement;
        while (PlatformView.Children.Count > 0)
            PlatformView.RemoveChild(PlatformView.Children[0]);
        PlatformView.AppendChild(icon);
        if (!string.IsNullOrEmpty(text))
        {
            label = new Span { Text = text };
            PlatformView.AppendChild(label);
        }
        else
        {
            label = null;
        }

        var layout = (VirtualView as Microsoft.Maui.Controls.Button)?.ContentLayout;
        OouiStyle.SetDisplay(PlatformView, "inline-flex");
        PlatformView.Style["align-items"] = "center";
        PlatformView.Style["justify-content"] = "center";
        PlatformView.Style["flex-direction"] = layout?.Position switch
        {
            Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Top => "column",
            Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Right => "row-reverse",
            Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Bottom => "column-reverse",
            _ => "row",
        };
        OouiStyle.SetDimension(PlatformView.Style, "gap", layout?.Spacing ?? 10);
    }

    static Element? CreateIcon(Microsoft.Maui.Controls.ImageSource? source)
    {
        switch (source)
        {
            case Microsoft.Maui.Controls.FontImageSource font when !string.IsNullOrEmpty(font.Glyph):
                var glyph = new Span { Text = font.Glyph };
                glyph.SetAttribute("aria-hidden", "true");
                glyph.Style.FontFamily = string.IsNullOrEmpty(font.FontFamily) ? "inherit" : font.FontFamily;
                OouiStyle.SetDimension(glyph.Style, "font-size", font.Size);
                glyph.Style["line-height"] = "1";
                glyph.Style["font-style"] = "normal";
                glyph.Style["font-weight"] = "normal";
                glyph.Style.Color = OouiStyle.ToCss(font.Color);
                return glyph;
            case not null when ImageSources.ToUrl(source) is { } url:
                var image = new Image { Source = url };
                image.SetAttribute("alt", "");
                image.Style["height"] = "1.25em";
                return image;
            default:
                return null;
        }
    }

    public static void MapPadding(ButtonHandler handler, IButton button) => OouiStyle.SetThickness(handler.PlatformView.Style, button.Padding);

    public static void MapStroke(ButtonHandler handler, IButton button)
    {
        // A MAUI button has an outline only with a stroke; "none" also removes the browser's outset border.
        handler.PlatformView.Style.BorderWidth = button.StrokeThickness;
        handler.PlatformView.Style.BorderStyle = button.StrokeThickness > 0 ? "solid" : "none";
        handler.PlatformView.Style.BorderColor = OouiStyle.ToCss(button.StrokeColor as Microsoft.Maui.Graphics.Color);
        handler.PlatformView.Style.BorderRadius = button.CornerRadius;
    }
}
