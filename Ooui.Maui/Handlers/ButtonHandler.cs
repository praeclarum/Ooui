using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;

namespace Ooui.Maui.Handlers;

public class ButtonHandler : OouiViewHandler<IButton, Button>, IButtonHandler
{
    public static readonly IPropertyMapper<IButton, ButtonHandler> Mapper =
        new PropertyMapper<IButton, ButtonHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IText.Text)] = MapText,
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

    public static void MapText(ButtonHandler handler, IButton button) => handler.PlatformView.Text = (button as IText)?.Text;

    public static void MapPadding(ButtonHandler handler, IButton button) => OouiStyle.SetThickness(handler.PlatformView.Style, button.Padding);

    public static void MapStroke(ButtonHandler handler, IButton button)
    {
        handler.PlatformView.Style.BorderWidth = button.StrokeThickness;
        handler.PlatformView.Style.BorderStyle = button.StrokeThickness > 0 ? "solid" : null;
        handler.PlatformView.Style.BorderColor = OouiStyle.ToCss(button.StrokeColor as Microsoft.Maui.Graphics.Color);
        handler.PlatformView.Style.BorderRadius = button.CornerRadius;
    }
}
