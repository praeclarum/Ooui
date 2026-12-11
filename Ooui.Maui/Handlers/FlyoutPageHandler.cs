using System.ComponentModel;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using MauiPage = Microsoft.Maui.Controls.Page;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Renders a <see cref="FlyoutPage"/> with the same sidebar and drawer as <see cref="ShellHandler"/>. Where the
/// flyout goes follows MAUI: beside the detail for <see cref="FlyoutLayoutBehavior.Split"/>, and for the default
/// behavior in a landscape window that is not a phone; a drawer behind a menu button otherwise.
/// The menu button sits in the detail's navigation bar when the detail is a <see cref="NavigationPage"/>, as on the
/// platforms, and in a bar of its own otherwise.
/// </summary>
public class FlyoutPageHandler : OouiViewHandler<IFlyoutView, Div>
{
    public static readonly IPropertyMapper<IFlyoutView, FlyoutPageHandler> Mapper =
        new PropertyMapper<IFlyoutView, FlyoutPageHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IFlyoutView.Flyout)] = MapContent,
            [nameof(IFlyoutView.Detail)] = MapContent,
            [nameof(IFlyoutView.IsPresented)] = MapState,
            [nameof(IFlyoutView.FlyoutWidth)] = MapState,
        };

    Div flyout = null!;
    Div backdrop = null!;
    Div navBar = null!;
    Button menuButton = null!;
    Span title = null!;
    Div detailHost = null!;
    Element? flyoutElement;
    Element? detailElement;
    MauiPage? observedDetail;

    public FlyoutPageHandler() : base(Mapper) { }

    FlyoutPage? Page => VirtualView as FlyoutPage;

    protected override Div CreatePlatformView()
    {
        flyout = new Div { ClassName = OouiBaseStyles.ShellFlyoutClassName };
        backdrop = new Div { ClassName = OouiBaseStyles.ShellBackdropClassName };
        menuButton = new Button("☰") { Type = ButtonType.Button, ClassName = OouiBaseStyles.ShellMenuButtonClassName };
        menuButton.SetAttribute("aria-label", "Open the menu");
        title = new Span { ClassName = OouiBaseStyles.ShellTitleClassName };
        navBar = new Div(menuButton, title) { ClassName = OouiBaseStyles.ShellNavBarClassName };
        detailHost = new Div { ClassName = OouiBaseStyles.ShellPageClassName };
        var main = new Div(navBar, detailHost) { ClassName = OouiBaseStyles.ShellMainClassName };
        return new Div(flyout, backdrop, main) { ClassName = OouiBaseStyles.ShellClassName };
    }

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        menuButton.Click += OnMenuClicked;
        backdrop.Click += OnBackdropClicked;
        platformView.AddEventListener("keydown", OnKeyDown);
        if (Page is { } page)
        {
            page.PropertyChanged += OnPagePropertyChanged;
            if (page.Window is { } window)
                window.SizeChanged += OnWindowSizeChanged;
        }
        Render();
    }

    protected override void DisconnectHandler(Div platformView)
    {
        menuButton.Click -= OnMenuClicked;
        backdrop.Click -= OnBackdropClicked;
        platformView.RemoveEventListener("keydown", OnKeyDown);
        if (Page is { } page)
        {
            page.PropertyChanged -= OnPagePropertyChanged;
            if (page.Window is { } window)
                window.SizeChanged -= OnWindowSizeChanged;
        }
        ObserveDetail(null);
        base.DisconnectHandler(platformView);
    }

    public static void MapContent(FlyoutPageHandler handler, IFlyoutView view) => handler.Render();

    public static void MapState(FlyoutPageHandler handler, IFlyoutView view) => handler.UpdateState();

    void Render()
    {
        if (MauiContext is not { } context || Page is not { } page)
            return;
        flyoutElement = Swap(flyout, flyoutElement, page.Flyout, context);
        detailElement = Swap(detailHost, detailElement, page.Detail, context);
        ObserveDetail(page.Detail);
        UpdateBar();
        UpdateState();
    }

    static Element? Swap(Div host, Element? current, MauiPage? page, IMauiContext context)
    {
        var next = page?.ToOouiElement(context);
        if (ReferenceEquals(current, next))
            return current;
        if (current is not null && host.Children.Contains(current))
            host.RemoveChild(current);
        if (next is not null)
            host.AppendChild(next);
        return next;
    }

    void UpdateBar()
    {
        // A NavigationPage detail shows the menu button in its own bar.
        var detail = Page?.Detail;
        OouiStyle.SetVisible(navBar, detail is not null and not NavigationPage);
        title.Text = detail?.Title ?? string.Empty;
    }

    bool split;

    /// <summary>
    /// Whether the flyout stands beside the detail follows MAUI's own rule (<c>ShouldShowSplitMode</c>): a split
    /// layout, or the default one in a landscape window that is not a phone. Otherwise it is a drawer.
    /// </summary>
    void UpdateState()
    {
        if (Page is not { } page)
            return;
        var wasSplit = split;
        split = IsSplit(page);
        if (wasSplit && !split)
            Toggle(page, false);
        PlatformView.SetAttribute("data-flyout", split ? "locked" : "popover");
        var open = !split && page.IsPresented;
        PlatformView.SetAttribute("data-open", open ? "true" : "false");
        menuButton.SetAttribute("aria-expanded", open ? "true" : "false");
        var width = ((IFlyoutView)page).FlyoutWidth;
        PlatformView.Style["--ooui-flyout-width"] = width > 0 ? $"{width.ToString(System.Globalization.CultureInfo.InvariantCulture)}px" : null;
    }

    static bool IsSplit(FlyoutPage page)
    {
        try
        {
            return ((IFlyoutPageController)page).ShouldShowSplitMode;
        }
        catch (NotImplementedException)
        {
            return page.FlyoutLayoutBehavior == FlyoutLayoutBehavior.Split;
        }
    }

    void OnWindowSizeChanged(object? sender, EventArgs args) => UpdateState();

    void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(FlyoutPage.FlyoutLayoutBehavior) or nameof(FlyoutPage.IsPresented))
            UpdateState();
        else if (args.PropertyName == "Window" && Page?.Window is { } window)
        {
            window.SizeChanged -= OnWindowSizeChanged;
            window.SizeChanged += OnWindowSizeChanged;
            UpdateState();
        }
    }

    void ObserveDetail(MauiPage? detail)
    {
        if (ReferenceEquals(observedDetail, detail))
            return;
        if (observedDetail is not null)
            observedDetail.PropertyChanged -= OnDetailPropertyChanged;
        observedDetail = detail;
        if (observedDetail is not null)
            observedDetail.PropertyChanged += OnDetailPropertyChanged;
    }

    void OnDetailPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(MauiPage.Title))
            UpdateBar();
    }

    void OnMenuClicked(object? sender, TargetEventArgs args) => SetPresented(!(Page?.IsPresented ?? false));

    void OnBackdropClicked(object? sender, TargetEventArgs args) => SetPresented(false);

    void OnKeyDown(object? sender, TargetEventArgs args)
    {
        if (args.Value is "Escape" && Page?.IsPresented == true)
            SetPresented(false);
    }

    void SetPresented(bool presented) => Toggle(Page, presented);

    /// <summary>Opens or closes a flyout page's drawer; a split layout cannot be closed, so it stays as it is.</summary>
    internal static void Toggle(FlyoutPage? page, bool presented)
    {
        if (page is null || page.IsPresented == presented)
            return;
        try
        {
            page.IsPresented = presented;
        }
        catch (InvalidOperationException)
        {
            // FlyoutPage refuses to close a flyout it shows split.
        }
    }
}
