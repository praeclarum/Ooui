using Microsoft.Maui.Handlers;

namespace Ooui.Maui.Handlers;

public class ContentViewHandler : OouiViewHandler<IContentView, Div>, IContentViewHandler
{
    public static readonly IPropertyMapper<IContentView, ContentViewHandler> Mapper =
        new PropertyMapper<IContentView, ContentViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IContentView.Content)] = MapContent,
            [nameof(IPadding.Padding)] = MapPadding,
            [nameof(ITitledElement.Title)] = MapTitle,
        };

    Element? content;
    IView? observedContent;

    public ContentViewHandler() : base(Mapper) { }

    protected ContentViewHandler(IPropertyMapper<IContentView, ContentViewHandler> mapper) : base(mapper) { }

    IContentView IContentViewHandler.VirtualView => VirtualView;
    object IContentViewHandler.PlatformView => PlatformView;

    protected override Div CreatePlatformView()
    {
        // A column flex box gives the single child MAUI's Fill semantics: it stretches across and, when the
        // content view is taller than its content (a stretched grid cell, a fixed height), down as well.
        var div = new Div();
        OouiStyle.SetDisplay(div, "flex");
        div.Style["flex-direction"] = "column";
        return div;
    }

    public static void MapContent(ContentViewHandler handler, IContentView view) => handler.UpdateContent();

    public static void MapPadding(ContentViewHandler handler, IContentView view) => OouiStyle.SetThickness(handler.PlatformView.Style, view.Padding);

    /// <summary>
    /// A page's title names it for screen readers. Only pages have one: a border or content view keeps the
    /// <c>aria-label</c> its <c>SemanticProperties.Description</c> gave it.
    /// </summary>
    public static void MapTitle(ContentViewHandler handler, IContentView view)
    {
        if (view is not ITitledElement titled)
            return;
        var label = string.IsNullOrEmpty(titled.Title) ? view.Semantics?.Description : titled.Title;
        if (string.IsNullOrEmpty(label)) handler.PlatformView.RemoveAttribute("aria-label");
        else handler.PlatformView.SetAttribute("aria-label", label);
    }

    void UpdateContent()
    {
        ObserveContent(null);
        if (content is not null && PlatformView.Children.Contains(content))
            PlatformView.RemoveChild(content);
        content = null;
        if (VirtualView.PresentedContent is IView view && MauiContext is not null)
        {
            content = view.ToOouiElement(MauiContext);
            PlatformView.AppendChild(content);
            ObserveContent(view);
            UpdateContentAlignment();
        }
    }

    void ObserveContent(IView? view)
    {
        if (observedContent is System.ComponentModel.INotifyPropertyChanged previous)
            previous.PropertyChanged -= OnContentPropertyChanged;
        observedContent = view;
        if (view is System.ComponentModel.INotifyPropertyChanged next)
            next.PropertyChanged += OnContentPropertyChanged;
    }

    void OnContentPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName is "HorizontalOptions" or "VerticalOptions")
            UpdateContentAlignment();
    }

    /// <summary>
    /// HorizontalOptions place the child across (align-self); VerticalOptions either let it fill the height
    /// (flex-grow) or move it to the top, centre or bottom of a taller content view (justify-content).
    /// </summary>
    void UpdateContentAlignment()
    {
        if (content is null || observedContent is null)
            return;
        var vertical = observedContent.VerticalLayoutAlignment;
        content.Style["align-self"] = OouiStyle.ToCss(observedContent.HorizontalLayoutAlignment);
        content.Style["flex-grow"] = vertical == Microsoft.Maui.Primitives.LayoutAlignment.Fill ? 1 : null;
        PlatformView.Style["justify-content"] = vertical switch
        {
            Microsoft.Maui.Primitives.LayoutAlignment.Center => "center",
            Microsoft.Maui.Primitives.LayoutAlignment.End => "flex-end",
            _ => null,
        };
    }

    protected override void DisconnectHandler(Div platformView)
    {
        ObserveContent(null);
        content = null;
        base.DisconnectHandler(platformView);
    }
}
