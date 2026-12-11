using Microsoft.Maui.Hosting;

namespace Ooui.Maui;

/// <summary>Owns the MAUI view hierarchy associated with one Ooui connection.</summary>
public sealed class OouiMauiSession : Div, IDisposable
{
    readonly IWindow window;
    readonly Element content;
    bool disposed;

    public OouiMauiSession(IApplication application, IMauiContext context)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(context);
        window = application.CreateWindow(new ActivationState(context));
        // The window gets its handler first: pages look for it when they connect, for example for dialogs.
        var windowHandler = new Handlers.WindowHandler(this);
        windowHandler.SetMauiContext(context);
        window.Handler = windowHandler;
        content = window.Content?.ToOouiElement(context)
            ?? throw new InvalidOperationException("The MAUI window has no content.");
        AppendChild(content);
        var css = OouiBaseStyles.Css;
        if (context.Services.GetService(typeof(IFontRegistrar)) is OouiFontRegistrar fonts &&
            context.Services.GetService(typeof(OouiOptions)) is OouiOptions options)
            css += fonts.CreateStyleSheet(options);
        AppendChild(new StyleSheetElement(css));
        window.Created();
        window.Activated();
        themedApplication = application as Microsoft.Maui.Controls.Application;
        if (themedApplication is not null)
        {
            themedApplication.RequestedThemeChanged += OnRequestedThemeChanged;
            ApplyColorScheme();
        }
    }

    public Element Content => this;

    /// <summary>The element of the window's page (menu bars, modal pages, dialogs and menus are its siblings).</summary>
    public Element WindowContent => content;

    readonly Microsoft.Maui.Controls.Application? themedApplication;

    void OnRequestedThemeChanged(object? sender, Microsoft.Maui.Controls.AppThemeChangedEventArgs args) => ApplyColorScheme();

    // Native controls (radio buttons, selects, date inputs, scroll bars) follow the app theme, not the browser's.
    void ApplyColorScheme() =>
        Style["color-scheme"] = themedApplication?.RequestedTheme == Microsoft.Maui.ApplicationModel.AppTheme.Dark ? "dark" : "light";

    /// <summary>The browser viewport size last reported for this session, or empty before the first report.</summary>
    public Microsoft.Maui.Graphics.Size ViewportSize { get; private set; }

    /// <summary>
    /// The browser reports its viewport size when the session starts and after every resize. Passing it to
    /// <see cref="IWindow.FrameChanged"/> gives MAUI the window size it has on every other platform, so
    /// <c>Window.Width</c>, <c>Window.SizeChanged</c> and <see cref="Microsoft.Maui.Controls.AdaptiveTrigger"/> work.
    /// </summary>
    protected override bool TriggerEventFromMessage(Ooui.Message message)
    {
        if (message is { TargetId: "window", Key: "resize" } && TryReadSize(message.Value, out var size))
            Resize(size);
        return base.TriggerEventFromMessage(message);
    }

    /// <summary>Applies a viewport size to the MAUI window.</summary>
    public void Resize(Microsoft.Maui.Graphics.Size size)
    {
        if (disposed || size.Width <= 0 || size.Height <= 0 || size == ViewportSize)
            return;
        ViewportSize = size;
        window.FrameChanged(new Microsoft.Maui.Graphics.Rect(0, 0, size.Width, size.Height));
    }

    static bool TryReadSize(object? value, out Microsoft.Maui.Graphics.Size size)
    {
        size = default;
        object? width = null, height = null;
        switch (value)
        {
            case Newtonsoft.Json.Linq.JObject json:
                width = (json["width"] as Newtonsoft.Json.Linq.JValue)?.Value;
                height = (json["height"] as Newtonsoft.Json.Linq.JValue)?.Value;
                break;
            case IDictionary<string, object?> dictionary:
                dictionary.TryGetValue("width", out width);
                dictionary.TryGetValue("height", out height);
                break;
        }
        if (width is null || height is null)
            return false;
        try
        {
            size = new Microsoft.Maui.Graphics.Size(
                Convert.ToDouble(width, System.Globalization.CultureInfo.InvariantCulture),
                Convert.ToDouble(height, System.Globalization.CultureInfo.InvariantCulture));
            return true;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (themedApplication is not null)
            themedApplication.RequestedThemeChanged -= OnRequestedThemeChanged;
        try
        {
            window.Deactivated();
            window.Destroying();
        }
        finally
        {
            window.Content?.DisconnectHandlers();
            window.Handler?.DisconnectHandler();
            RemoveChild(content);
        }
    }
}
