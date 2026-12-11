using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Platform;

namespace Ooui.Maui;

/// <summary>
/// Gives MAUI's modal navigation a browser form through its <see cref="IModalNavigationPlatformFactory"/> hook:
/// <c>PushModalAsync</c> (and Shell's modal presentation) puts the page in a layer that covers the window, above
/// everything but dialogs and menus; <c>PopModalAsync</c> removes it. The pages underneath become inert, so focus
/// and screen readers stay in the modal page; Escape acts as the back button. An animated push slides the page up
/// (unless the browser asks for reduced motion).
/// </summary>
public sealed class OouiModalNavigationFactory : IModalNavigationPlatformFactory
{
    public IModalNavigationPlatform? CreateModalNavigationPlatform(IModalNavigationHost host) => new OouiModalNavigation(host);
}

/// <summary>The modal pages of one window.</summary>
public sealed class OouiModalNavigation : IModalNavigationPlatform
{
    public const string LayerClassName = "ooui-modal";

    sealed record Layer(Page Page, Div Element);

    readonly IModalNavigationHost host;
    readonly List<Layer> layers = [];

    public OouiModalNavigation(IModalNavigationHost host) => this.host = host;

    OouiMauiSession? Session => host.Window?.Handler?.PlatformView as OouiMauiSession;

    public bool IsReady => Session is not null;

    /// <summary>The layers that show modal pages, bottom first.</summary>
    public IReadOnlyList<Element> Layers => layers.Select(layer => (Element)layer.Element).ToList();

    public Task PushModalAsync(Page modal, bool animated)
    {
        var session = Session ?? throw new InvalidOperationException("The window is not shown in a browser session.");
        var layer = new Div { ClassName = LayerClassName };
        layer.SetAttribute("role", "dialog");
        layer.SetAttribute("aria-modal", "true");
        layer.SetAttribute("tabindex", "-1");
        if (!string.IsNullOrEmpty(modal.Title))
            layer.SetAttribute("aria-label", modal.Title);
        if (animated)
            layer.SetAttribute("data-animated", "true");
        layer.AppendChild(modal.ToOouiElement(host.MauiContext));
        layer.AddEventListener("keydown", (_, args) =>
        {
            if (args.Value is "Escape" && layers.Count > 0 && ReferenceEquals(layers[^1].Element, layer) &&
                !((Microsoft.Maui.IWindow)host.Window).BackButtonClicked())
                _ = host.Window.Navigation.PopModalAsync();
        });
        layers.Add(new Layer(modal, layer));
        session.AppendChild(layer);
        UpdateInert(session);
        layer.Focus();
        return Task.CompletedTask;
    }

    public Task PopModalAsync(Page modal, bool animated)
    {
        var index = layers.FindLastIndex(layer => ReferenceEquals(layer.Page, modal));
        if (index < 0)
            return Task.CompletedTask;
        var layer = layers[index];
        layers.RemoveAt(index);
        if (Session is { } session)
        {
            if (session.Children.Contains(layer.Element))
                session.RemoveChild(layer.Element);
            UpdateInert(session);
            if (layers.Count > 0)
                layers[^1].Element.Focus();
        }
        return Task.CompletedTask;
    }

    public void PageAttached() { }

    // Only the top layer is live: the content and lower modal pages are inert. Dialogs and menus come later in the
    // session and stay live.
    void UpdateInert(OouiMauiSession session)
    {
        var top = layers.Count > 0 ? layers[^1].Element : null;
        foreach (var child in session.Children.OfType<Element>())
        {
            if (child is StyleSheetElement || child.ClassName is OouiMenus.OverlayClassName)
                continue;
            var isModal = layers.Any(layer => ReferenceEquals(layer.Element, child));
            var inert = top is not null && !ReferenceEquals(child, top) && (isModal || IsContent(session, child));
            if (inert) child.SetAttribute("inert", string.Empty);
            else child.RemoveAttribute("inert");
        }
    }

    static bool IsContent(OouiMauiSession session, Element child) =>
        ReferenceEquals(child, session.WindowContent) || child.ClassName == Handlers.WindowHandler.MenuBarClassName;

    public void Dispose()
    {
        if (Session is { } session)
        {
            foreach (var layer in layers)
                if (session.Children.Contains(layer.Element))
                    session.RemoveChild(layer.Element);
            layers.Clear();
            UpdateInert(session);
        }
        layers.Clear();
    }
}
