using Microsoft.Maui.Handlers;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Connects a MAUI window to its browser session. MAUI only treats a window as live when it has a handler:
/// without one, <c>DisplayAlertAsync</c>, <c>DisplayActionSheetAsync</c> and <c>DisplayPromptAsync</c> never find
/// a dialog implementation and their tasks never complete.
/// </summary>
public sealed class WindowHandler : ElementHandler<IWindow, OouiMauiSession>, IWindowHandler
{
    public static readonly IPropertyMapper<IWindow, WindowHandler> Mapper =
        new PropertyMapper<IWindow, WindowHandler>(ElementMapper);

    public static readonly CommandMapper<IWindow, WindowHandler> CommandMapper =
        new(ElementCommandMapper);

    readonly OouiMauiSession? session;

    public WindowHandler() : base(Mapper, CommandMapper) { }

    internal WindowHandler(OouiMauiSession session) : this() => this.session = session;

    object IWindowHandler.PlatformView => PlatformView;

    protected override OouiMauiSession CreatePlatformElement() =>
        session ?? throw new InvalidOperationException("A window handler is created by its OouiMauiSession.");
}
