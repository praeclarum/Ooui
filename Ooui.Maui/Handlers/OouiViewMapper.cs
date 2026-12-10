using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace Ooui.Maui.Handlers;

public static class OouiViewMapper
{
    static Element Element(IViewHandler handler) => (Element)handler.PlatformView!;

    public static readonly CommandMapper<IView, IViewHandler> CommandMapper = new(ViewHandler.ViewCommandMapper)
    {
        [nameof(IView.Focus)] = (handler, _, args) =>
        {
            Element(handler).Focus();
            if (args is RetrievePlatformValueRequest<bool> request) request.SetResult(true);
        },
    };

    public static readonly IPropertyMapper<IView, IViewHandler> Mapper =
        new PropertyMapper<IView, IViewHandler>(ViewHandler.ViewMapper)
        {
            [nameof(IView.AutomationId)] = MapAutomationId,
            [nameof(IView.Background)] = MapBackground,
            [nameof(IView.Shadow)] = MapShadow,
            [nameof(IView.Width)] = MapWidth,
            [nameof(IView.Height)] = MapHeight,
            [nameof(IView.MinimumWidth)] = MapMinimumWidth,
            [nameof(IView.MinimumHeight)] = MapMinimumHeight,
            [nameof(IView.MaximumWidth)] = MapMaximumWidth,
            [nameof(IView.MaximumHeight)] = MapMaximumHeight,
            [nameof(IView.Margin)] = MapMargin,
            [nameof(IView.IsEnabled)] = MapIsEnabled,
            [nameof(IView.Opacity)] = MapOpacity,
            [nameof(IView.Visibility)] = MapVisibility,
            [nameof(IView.InputTransparent)] = MapInputTransparent,
            [nameof(IToolTipElement.ToolTip)] = MapToolTip,
            [nameof(IView.TranslationX)] = MapTransform,
            [nameof(IView.TranslationY)] = MapTransform,
            [nameof(IView.Scale)] = MapTransform,
            [nameof(IView.ScaleX)] = MapTransform,
            [nameof(IView.ScaleY)] = MapTransform,
            [nameof(IView.Rotation)] = MapTransform,
            [nameof(IView.RotationX)] = MapTransform,
            [nameof(IView.RotationY)] = MapTransform,
            [VisualStateGroupsPropertyName] = MapVisualStateGroups,
            [nameof(IView.Semantics)] = MapSemantics,
            // The attached properties themselves, so a description that arrives later (from a binding in a template)
            // reaches the element without depending on MAUI's redirect to the Semantics key.
            ["Description"] = MapSemantics,
            ["Hint"] = MapSemantics,
            ["HeadingLevel"] = MapSemantics,
            [nameof(IContextFlyoutElement.ContextFlyout)] = MapContextFlyout,
        };

    // The attached property's name, which MAUI reports to the handler when a style or XAML sets the groups.
    const string VisualStateGroupsPropertyName = "VisualStateGroups";

    public static void MapAutomationId(IViewHandler handler, IView view)
    {
        if (string.IsNullOrEmpty(view.AutomationId)) Element(handler).RemoveAttribute("data-automation-id");
        else Element(handler).SetAttribute("data-automation-id", view.AutomationId);
    }

    // IView.Background is the Background brush or, without one, the BackgroundColor.
    public static void MapBackground(IViewHandler handler, IView view) =>
        OouiStyle.SetBackground(Element(handler).Style, view.Background);

    public static void MapShadow(IViewHandler handler, IView view) =>
        OouiStyle.SetShadow(Element(handler).Style, view.Shadow);

    public static void MapWidth(IViewHandler handler, IView view) => OouiStyle.SetSize(Element(handler).Style, "width", view.Width);
    public static void MapHeight(IViewHandler handler, IView view) => OouiStyle.SetSize(Element(handler).Style, "height", view.Height);
    public static void MapMinimumWidth(IViewHandler handler, IView view) => OouiStyle.SetSize(Element(handler).Style, "min-width", view.MinimumWidth);
    public static void MapMinimumHeight(IViewHandler handler, IView view) => OouiStyle.SetSize(Element(handler).Style, "min-height", view.MinimumHeight);
    public static void MapMaximumWidth(IViewHandler handler, IView view) => OouiStyle.SetSize(Element(handler).Style, "max-width", view.MaximumWidth);
    public static void MapMaximumHeight(IViewHandler handler, IView view) => OouiStyle.SetSize(Element(handler).Style, "max-height", view.MaximumHeight);

    public static void MapMargin(IViewHandler handler, IView view) =>
        OouiStyle.SetThickness(Element(handler).Style, view.Margin, padding: false);

    public static void MapIsEnabled(IViewHandler handler, IView view)
    {
        if (view.IsEnabled) Element(handler).RemoveAttribute("disabled");
        else Element(handler).SetAttribute("disabled", string.Empty);
    }

    public static void MapOpacity(IViewHandler handler, IView view) => Element(handler).Style.Opacity = view.Opacity;
    public static void MapVisibility(IViewHandler handler, IView view) => OouiStyle.SetVisible(Element(handler), view.Visibility == Visibility.Visible);
    public static void MapInputTransparent(IViewHandler handler, IView view) => Element(handler).Style["pointer-events"] = view.InputTransparent ? "none" : null;
    public static void MapToolTip(IViewHandler handler, IView view) => Element(handler).Title = (view as IToolTipElement)?.ToolTip?.ToString() ?? string.Empty;

    public static void MapSemantics(IViewHandler handler, IView view) =>
        OouiSemantics.Apply(Element(handler), view.Semantics);

    public static void MapVisualStateGroups(IViewHandler handler, IView view)
    {
        if (view is Microsoft.Maui.Controls.VisualElement visual)
            OouiVisualStates.Update(Element(handler), visual);
    }

    sealed class ContextMenuListener
    {
        public required IView View;
        public required TargetEventHandler Handler;
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Element, ContextMenuListener> contextMenus = new();

    /// <summary>
    /// <c>FlyoutBase.ContextFlyout</c>: a right click (a long press on touch screens, the context menu key) opens the
    /// <c>MenuFlyout</c> at the pointer instead of the browser's menu.
    /// </summary>
    public static void MapContextFlyout(IViewHandler handler, IView view)
    {
        var element = Element(handler);
        var hasMenu = (view as IContextFlyoutElement)?.ContextFlyout is IMenuFlyout;
        if (contextMenus.TryGetValue(element, out var listener))
        {
            if (hasMenu && ReferenceEquals(listener.View, view))
                return;
            element.RemoveEventListener("contextmenu", listener.Handler);
            contextMenus.Remove(element);
        }
        if (!hasMenu)
            return;
        var attached = new ContextMenuListener
        {
            View = view,
            Handler = (_, args) => ShowContextFlyout(view, element, args),
        };
        contextMenus.AddOrUpdate(element, attached);
        element.AddEventListener("contextmenu", attached.Handler);
    }

    static void ShowContextFlyout(IView view, Element element, TargetEventArgs args)
    {
        if ((view as IContextFlyoutElement)?.ContextFlyout is not IMenuFlyout flyout ||
            OouiMenus.SessionOf(view as Microsoft.Maui.Controls.Element, element) is not { } session)
            return;
        var (x, y) = MenuPoint(args);
        OouiMenus.Show(session, OouiMenus.EntriesOf(flyout), x, y);
    }

    /// <summary>Where a context menu opens: at the pointer, or below the element for the context menu key.</summary>
    internal static (double X, double Y) MenuPoint(TargetEventArgs args) =>
        args.ClientX == 0 && args.ClientY == 0 && args.Width > 0
            ? (args.Left, args.Top + args.Height)
            : (args.ClientX, args.ClientY);

    public static void MapTransform(IViewHandler handler, IView view)
    {
        var transforms = new List<string>();
        if (view.TranslationX != 0 || view.TranslationY != 0)
            transforms.Add(FormattableString.Invariant($"translate({view.TranslationX}px, {view.TranslationY}px)"));
        if (view.Rotation != 0) transforms.Add(FormattableString.Invariant($"rotate({view.Rotation}deg)"));
        if (view.RotationX != 0) transforms.Add(FormattableString.Invariant($"rotateX({view.RotationX}deg)"));
        if (view.RotationY != 0) transforms.Add(FormattableString.Invariant($"rotateY({view.RotationY}deg)"));
        var scale = view.Scale * view.ScaleX;
        var scaleY = view.Scale * view.ScaleY;
        if (scale != 1 || scaleY != 1) transforms.Add(FormattableString.Invariant($"scale({scale}, {scaleY})"));
        Element(handler).Style.Transform = transforms.Count == 0 ? null : string.Join(" ", transforms);
    }
}
