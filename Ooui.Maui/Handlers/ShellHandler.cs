using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using MauiPage = Microsoft.Maui.Controls.Page;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Renders a <see cref="Shell"/>. MAUI's Shell already does the work that is not drawing: routes,
/// <c>GoToAsync</c> with query parameters, the page stack of every section, the navigation events. This handler
/// draws that model the way the platforms do, as a web page:
/// <list type="bullet">
/// <item>the flyout: a sidebar on wide windows, a drawer behind a menu button on narrow ones (always a sidebar when
/// <see cref="FlyoutBehavior.Locked"/>, none when <see cref="FlyoutBehavior.Disabled"/>);</item>
/// <item>a navigation bar with the menu or back button, the page title or <c>Shell.TitleView</c> and the toolbar items;</item>
/// <item>the tabs of the current item (bottom on narrow windows, top on wide ones) and the top tabs of the current section;</item>
/// <item>the browser address: the current route is the URL hash (<c>#//inbox/ticket?number=1042</c>), so the back
/// button, bookmarks and a reload land on the same page.</item>
/// </list>
/// The layout that depends on the window width is CSS (see <see cref="OouiBaseStyles"/>), so it follows resizes.
/// </summary>
public class ShellHandler : OouiViewHandler<IView, Div>
{
    public static readonly IPropertyMapper<IView, ShellHandler> Mapper =
        new PropertyMapper<IView, ShellHandler>(OouiViewMapper.Mapper);

    readonly Dictionary<MauiPage, Element> pageElements = new();
    readonly List<ShellSection> observedSections = new();

    Div flyout = null!;
    Div flyoutHeader = null!;
    Div flyoutItems = null!;
    Div flyoutFooter = null!;
    Div backdrop = null!;
    Div navBar = null!;
    Button menuButton = null!;
    Button backButton = null!;
    Div titleHost = null!;
    Div toolbar = null!;
    Div tabBar = null!;
    Div topTabs = null!;
    Div pageHost = null!;

    Shell? shell;
    MauiPage? observedPage;
    Ooui.Window? browserWindow;
    string currentHash = "";
    string? pendingTarget;
    ShellNavigationSource pendingSource;
    bool hashScheduled;
    bool browserNavigation;
    bool urlSynced;
    bool rendering;
    Element? titleViewElement;
    Element? headerElement;
    Element? footerElement;
    Element? flyoutContentElement;

    public ShellHandler() : base(Mapper) { }

    Shell Shell => shell ?? throw new InvalidOperationException("The handler is not connected to a Shell.");

    protected override Div CreatePlatformView()
    {
        flyoutHeader = new Div { ClassName = OouiBaseStyles.ShellFlyoutHeaderClassName };
        flyoutItems = new Div { ClassName = OouiBaseStyles.ShellFlyoutItemsClassName };
        flyoutItems.SetAttribute("role", "navigation");
        flyoutFooter = new Div { ClassName = OouiBaseStyles.ShellFlyoutFooterClassName };
        flyout = new Div(flyoutHeader, flyoutItems, flyoutFooter) { ClassName = OouiBaseStyles.ShellFlyoutClassName };
        flyout.SetAttribute("aria-label", "Menu");

        backdrop = new Div { ClassName = OouiBaseStyles.ShellBackdropClassName };

        menuButton = ChromeButton("☰", "Open the menu");
        menuButton.ClassName = OouiBaseStyles.ShellMenuButtonClassName;
        backButton = ChromeButton("←", "Back");
        titleHost = new Div { ClassName = OouiBaseStyles.ShellTitleClassName };
        toolbar = new Div { ClassName = OouiBaseStyles.ShellToolbarClassName };
        navBar = new Div(menuButton, backButton, titleHost, toolbar) { ClassName = OouiBaseStyles.ShellNavBarClassName };
        navBar.SetAttribute("role", "toolbar");

        tabBar = new Div { ClassName = OouiBaseStyles.ShellTabBarClassName };
        tabBar.SetAttribute("role", "tablist");
        topTabs = new Div { ClassName = OouiBaseStyles.ShellTopTabsClassName };
        topTabs.SetAttribute("role", "tablist");
        pageHost = new Div { ClassName = OouiBaseStyles.ShellPageClassName };

        var main = new Div(navBar, tabBar, topTabs, pageHost) { ClassName = OouiBaseStyles.ShellMainClassName };
        var root = new Div(flyout, backdrop, main) { ClassName = OouiBaseStyles.ShellClassName };
        return root;
    }

    static Button ChromeButton(string text, string label)
    {
        var button = new Button(text) { Type = ButtonType.Button };
        button.SetAttribute("aria-label", label);
        return button;
    }

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        shell = VirtualView as Shell;
        if (shell is null)
            return;
        shell.PropertyChanged += OnShellPropertyChanged;
        shell.Navigating += OnNavigating;
        shell.Navigated += OnNavigated;
        ((IShellController)shell).StructureChanged += OnStructureChanged;
        ((IShellController)shell).FlyoutItemsChanged += OnStructureChanged;
        menuButton.Click += OnMenuClicked;
        backButton.Click += OnBackClicked;
        backdrop.Click += OnBackdropClicked;
        platformView.AddEventListener("keydown", OnKeyDown);
        browserWindow = platformView.Document.Window;
        browserWindow.AddEventListener("hashchange", OnHashChanged);
        RenderAll();
    }

    protected override void DisconnectHandler(Div platformView)
    {
        if (shell is not null)
        {
            shell.PropertyChanged -= OnShellPropertyChanged;
            shell.Navigating -= OnNavigating;
            shell.Navigated -= OnNavigated;
            ((IShellController)shell).StructureChanged -= OnStructureChanged;
            ((IShellController)shell).FlyoutItemsChanged -= OnStructureChanged;
        }
        menuButton.Click -= OnMenuClicked;
        backButton.Click -= OnBackClicked;
        backdrop.Click -= OnBackdropClicked;
        platformView.RemoveEventListener("keydown", OnKeyDown);
        if (browserWindow is not null)
        {
            browserWindow.RemoveEventListener("hashchange", OnHashChanged);
            browserWindow = null;
        }
        ObserveSections([]);
        ObservePage(null);
        foreach (var page in pageElements.Keys.ToArray())
            page.DisconnectHandlers();
        pageElements.Clear();
        shell = null;
        base.DisconnectHandler(platformView);
    }

    // ----- What is shown -----

    internal ShellItem? CurrentItem => shell?.CurrentItem;
    internal ShellSection? CurrentSection => shell?.CurrentItem?.CurrentItem;
    internal ShellContent? CurrentContent => CurrentSection?.CurrentItem;

    /// <summary>The page on top of the current section: a pushed page, or the content's own page.</summary>
    internal MauiPage? CurrentPage
    {
        get
        {
            if (CurrentSection is not { } section)
                return null;
            if (section.Stack.Count > 1 && section.Stack[^1] is { } pushed)
                return pushed;
            return CurrentContent is IShellContentController content ? content.GetOrCreateContent() : null;
        }
    }

    void RenderAll()
    {
        if (shell is null || rendering)
            return;
        rendering = true;
        try
        {
            ObserveSections(Shell.Items.SelectMany(item => item.Items).ToArray());
            RenderFlyout();
            RenderContent();
        }
        finally
        {
            rendering = false;
        }
    }

    void RenderContent()
    {
        var page = CurrentPage;
        var element = page is null ? null : GetPageElement(page);
        foreach (var child in pageHost.Children.ToArray())
        {
            if (!ReferenceEquals(child, element))
                pageHost.RemoveChild(child);
        }
        if (element is not null && !pageHost.Children.Contains(element))
            pageHost.AppendChild(element);
        ObservePage(page);
        RenderNavBar(page);
        RenderTabs(page);
        RenderTopTabs();
        ApplyAppearance(page);
        UpdateFlyoutState();
        RemoveUnusedPages();
    }

    // ----- Flyout -----

    void RenderFlyout()
    {
        var controller = (IShellController)Shell;
        headerElement = SwapChrome(flyoutHeader, headerElement, controller.FlyoutHeader);
        footerElement = SwapChrome(flyoutFooter, footerElement, controller.FlyoutFooter);

        foreach (var child in flyoutItems.Children.ToArray())
            flyoutItems.RemoveChild(child);
        if (controller.FlyoutContent is { } custom)
        {
            flyoutContentElement = custom.ToOouiElement(MauiContextOrThrow);
            flyoutItems.AppendChild(flyoutContentElement);
            UpdateFlyoutState();
            return;
        }

        var first = true;
        foreach (var group in controller.GenerateFlyoutGrouping())
        {
            if (group.Count == 0)
                continue;
            if (!first)
                flyoutItems.AppendChild(new Div { ClassName = OouiBaseStyles.ShellFlyoutSeparatorClassName });
            first = false;
            foreach (var element in group)
                flyoutItems.AppendChild(CreateFlyoutEntry(element));
        }
        UpdateFlyoutState();
    }

    Element? SwapChrome(Div host, Element? current, View? view)
    {
        if (current is not null && host.Children.Contains(current))
            host.RemoveChild(current);
        if (view is null)
        {
            OouiStyle.SetVisible(host, false);
            return null;
        }
        var element = view.ToOouiElement(MauiContextOrThrow);
        host.AppendChild(element);
        OouiStyle.SetVisible(host, true);
        return element;
    }

    Element CreateFlyoutEntry(Microsoft.Maui.Controls.Element element)
    {
        // A custom Shell.ItemTemplate or MenuItemTemplate draws the entry; otherwise icon and title.
        var template = element is MenuItem
            ? Shell.GetMenuItemTemplate(element) ?? Shell.MenuItemTemplate
            : Shell.GetItemTemplate(element) ?? Shell.ItemTemplate;
        Element content;
        if (template is not null && template.CreateContent() is View view)
        {
            view.BindingContext = element;
            content = view.ToOouiElement(MauiContextOrThrow);
        }
        else
        {
            var (title, icon) = element switch
            {
                BaseShellItem item => (item.Title, item.FlyoutIcon ?? item.Icon),
                MenuItem menu => (menu.Text, menu.IconImageSource),
                _ => (element.ToString(), null),
            };
            var label = new Span { Text = title ?? string.Empty };
            var row = new Span();
            if (ImageSources.CreateIcon(icon) is { } iconElement)
                row.AppendChild(iconElement);
            row.AppendChild(label);
            content = row;
        }

        var button = new Button { Type = ButtonType.Button, ClassName = OouiBaseStyles.ShellFlyoutItemClassName };
        button.AppendChild(content);
        if (element is BaseShellItem { IsChecked: true })
        {
            button.SetAttribute("aria-current", "page");
            button.SetAttribute("data-checked", "true");
        }
        button.Click += (_, _) => OnFlyoutEntryClicked(element);
        return button;
    }

    void OnFlyoutEntryClicked(Microsoft.Maui.Controls.Element element)
    {
        if (shell is null)
            return;
        // Shell navigates (or runs the menu item's command) and closes a drawer flyout.
        ((IShellController)shell).OnFlyoutItemSelected(element);
        if (shell.FlyoutIsPresented && EffectiveFlyoutBehavior != FlyoutBehavior.Locked)
            shell.FlyoutIsPresented = false;
    }

    FlyoutBehavior EffectiveFlyoutBehavior => shell?.FlyoutBehavior ?? FlyoutBehavior.Disabled;

    void UpdateFlyoutState()
    {
        var root = PlatformView;
        root.SetAttribute("data-flyout", EffectiveFlyoutBehavior switch
        {
            FlyoutBehavior.Locked => "locked",
            FlyoutBehavior.Flyout => "flyout",
            _ => "disabled",
        });
        var open = shell?.FlyoutIsPresented == true;
        root.SetAttribute("data-open", open ? "true" : "false");
        menuButton.SetAttribute("aria-expanded", open ? "true" : "false");
        if (shell is not null)
        {
            SetVariable(root, "--ooui-flyout-width", shell.FlyoutWidth > 0 ? $"{shell.FlyoutWidth.ToString(System.Globalization.CultureInfo.InvariantCulture)}px" : null);
            SetVariable(root, "--ooui-flyout-background", OouiStyle.ToCss(shell.FlyoutBackground) ?? OouiStyle.ToCss(shell.FlyoutBackgroundColor));
            SetVariable(root, "--ooui-flyout-backdrop", OouiStyle.ToCss(shell.FlyoutBackdrop));
            // Entries are text on the flyout's background, not on the page's: they take a color that reads on it.
            var background = shell.FlyoutBackgroundColor ?? (shell.FlyoutBackground as SolidColorBrush)?.Color;
            SetVariable(root, "--ooui-flyout-text", background is null || background.Alpha < 0.5f
                ? null
                : background.GetLuminosity() < 0.5f ? "#F1F4F9" : "#141B2B");
        }
    }

    static void SetVariable(Element element, string name, string? value)
    {
        if (value is null)
            element.Style[name] = null;
        else
            element.Style[name] = value;
    }

    void OnMenuClicked(object? sender, TargetEventArgs args)
    {
        if (shell is not null)
            shell.FlyoutIsPresented = !shell.FlyoutIsPresented;
    }

    void OnBackdropClicked(object? sender, TargetEventArgs args)
    {
        if (shell is not null)
            shell.FlyoutIsPresented = false;
    }

    void OnKeyDown(object? sender, TargetEventArgs args)
    {
        if (args.Value is "Escape" && shell is { FlyoutIsPresented: true })
            shell.FlyoutIsPresented = false;
    }

    // ----- Navigation bar -----

    void RenderNavBar(MauiPage? page)
    {
        var section = CurrentSection;
        var depth = section?.Stack.Count ?? 1;
        var visible = page is null || Shell.GetNavBarIsVisible(page);
        OouiStyle.SetVisible(navBar, visible);

        var behavior = page is null ? null : Shell.GetBackButtonBehavior(page);
        var canGoBack = depth > 1 && (behavior?.IsVisible ?? true);
        OouiStyle.SetVisible(backButton, canGoBack);
        backButton.IsDisabled = behavior is not null && !behavior.IsEnabled;
        foreach (var child in backButton.Children.ToArray())
            backButton.RemoveChild(child);
        if (ImageSources.CreateIcon(behavior?.IconOverride) is { } icon)
            backButton.AppendChild(icon);
        else
            backButton.AppendChild(new Span { Text = string.IsNullOrEmpty(behavior?.TextOverride) ? "←" : behavior!.TextOverride });
        // The menu button stands where the back button would, as on the platforms.
        menuButton.SetAttribute("data-hidden", canGoBack ? "true" : "false");

        if (titleViewElement is not null && titleHost.Children.Contains(titleViewElement))
            titleHost.RemoveChild(titleViewElement);
        titleViewElement = null;
        foreach (var child in titleHost.Children.ToArray())
            titleHost.RemoveChild(child);
        if (EffectiveTitleView(page) is { } titleView)
        {
            titleViewElement = titleView.ToOouiElement(MauiContextOrThrow);
            titleHost.AppendChild(titleViewElement);
        }
        else
        {
            var heading = new Span { Text = page?.Title ?? section?.Title ?? string.Empty };
            heading.SetAttribute("role", "heading");
            heading.SetAttribute("aria-level", "1");
            titleHost.AppendChild(heading);
        }

        foreach (var child in toolbar.Children.ToArray())
            toolbar.RemoveChild(child);
        if (page is not null)
        {
            foreach (var item in page.ToolbarItems)
                toolbar.AppendChild(CreateToolbarButton(item));
        }
    }

    Element CreateToolbarButton(ToolbarItem item)
    {
        var button = new Button { Type = ButtonType.Button, ClassName = OouiBaseStyles.ShellToolbarItemClassName };
        if (ImageSources.CreateIcon(item.IconImageSource) is { } icon)
        {
            button.AppendChild(icon);
            button.SetAttribute("aria-label", item.Text ?? string.Empty);
            button.Title = item.Text ?? string.Empty;
        }
        else
        {
            button.AppendChild(new Span { Text = item.Text ?? string.Empty });
        }
        button.IsDisabled = !item.IsEnabled;
        button.Click += (_, _) => ((IMenuItemController)item).Activate();
        return button;
    }

    void OnBackClicked(object? sender, TargetEventArgs args)
    {
        // Runs BackButtonBehavior.Command or the page's OnBackButtonPressed, otherwise pops, as the platforms do.
        shell?.SendBackButtonPressed();
    }

    // ----- Tabs -----

    void RenderTabs(MauiPage? page)
    {
        foreach (var child in tabBar.Children.ToArray())
            tabBar.RemoveChild(child);
        var item = CurrentItem;
        IReadOnlyList<ShellSection> sections = item is null ? [] : ((IShellItemController)item).GetItems();
        var show = sections.Count > 1 && (page is null || Shell.GetTabBarIsVisible(page));
        OouiStyle.SetVisible(tabBar, show);
        if (!show || item is null)
            return;
        foreach (var section in sections)
        {
            var tab = CreateTab(section.Title, section.Icon, ReferenceEquals(section, item.CurrentItem));
            tab.Click += (_, _) => SelectSection(item, section);
            tabBar.AppendChild(tab);
        }
    }

    void RenderTopTabs()
    {
        foreach (var child in topTabs.Children.ToArray())
            topTabs.RemoveChild(child);
        var section = CurrentSection;
        IReadOnlyList<ShellContent> contents = section is null ? [] : ((IShellSectionController)section).GetItems();
        var show = contents.Count > 1 && section!.Stack.Count <= 1;
        OouiStyle.SetVisible(topTabs, show);
        if (!show)
            return;
        foreach (var content in contents)
        {
            var tab = CreateTab(content.Title, null, ReferenceEquals(content, section!.CurrentItem));
            tab.Click += (_, _) => SelectContent(section!, content);
            topTabs.AppendChild(tab);
        }
    }

    static Button CreateTab(string? title, ImageSource? iconSource, bool selected)
    {
        var tab = new Button { Type = ButtonType.Button, ClassName = OouiBaseStyles.ShellTabClassName };
        if (ImageSources.CreateIcon(iconSource) is { } icon)
            tab.AppendChild(icon);
        tab.AppendChild(new Span { Text = title ?? string.Empty, ClassName = OouiBaseStyles.TabLabelClassName });
        tab.SetAttribute("role", "tab");
        tab.SetAttribute("aria-selected", selected ? "true" : "false");
        return tab;
    }

    static void SelectSection(ShellItem item, ShellSection section)
    {
        if (ReferenceEquals(item.CurrentItem, section))
        {
            // A second tap on the current tab goes back to its root, as on the platforms.
            if (section.Stack.Count > 1)
                _ = section.Navigation.PopToRootAsync();
            return;
        }
        if (((IShellItemController)item).ProposeSection(section, setValue: false))
            ((IElementController)item).SetValueFromRenderer(ShellItem.CurrentItemProperty, section);
    }

    static void SelectContent(ShellSection section, ShellContent content)
    {
        if (!ReferenceEquals(section.CurrentItem, content))
            ((IElementController)section).SetValueFromRenderer(ShellSection.CurrentItemProperty, content);
    }

    // ----- Colors -----

    void ApplyAppearance(MauiPage? page)
    {
        var root = PlatformView;
        SetVariable(root, "--ooui-shell-bar", Appearance(page, Shell.BackgroundColorProperty));
        SetVariable(root, "--ooui-shell-bar-text", Appearance(page, Shell.TitleColorProperty) ?? Appearance(page, Shell.ForegroundColorProperty));
        SetVariable(root, "--ooui-shell-bar-icons", Appearance(page, Shell.ForegroundColorProperty));
        SetVariable(root, "--ooui-shell-tabs", Appearance(page, Shell.TabBarBackgroundColorProperty) ?? Appearance(page, Shell.BackgroundColorProperty));
        SetVariable(root, "--ooui-shell-tab-selected", Appearance(page, Shell.TabBarTitleColorProperty) ?? Appearance(page, Shell.TabBarForegroundColorProperty) ?? Appearance(page, Shell.ForegroundColorProperty));
        SetVariable(root, "--ooui-shell-tab-unselected", Appearance(page, Shell.TabBarUnselectedColorProperty) ?? Appearance(page, Shell.UnselectedColorProperty));
        // The selected tab's color also marks the current flyout entry.
        SetVariable(root, "--ooui-shell-accent", Appearance(page, Shell.TabBarTitleColorProperty) ?? Appearance(page, Shell.TabBarForegroundColorProperty));
    }

    /// <summary>
    /// An appearance property as Shell resolves it: set on the page, else on its content, section, item or the Shell.
    /// </summary>
    string? Appearance(MauiPage? page, BindableProperty property)
    {
        IEnumerable<BindableObject?> chain = [page, CurrentContent, CurrentSection, CurrentItem, shell];
        foreach (var element in chain)
        {
            if (element is not null && element.IsSet(property) && element.GetValue(property) is Microsoft.Maui.Graphics.Color color)
                return OouiStyle.ToCss(color);
        }
        return null;
    }

    // ----- Events -----

    void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        switch (args.PropertyName)
        {
            case nameof(Shell.FlyoutIsPresented):
            case nameof(Shell.FlyoutBehavior):
            case nameof(Shell.FlyoutWidth):
            case nameof(Shell.FlyoutBackground):
            case nameof(Shell.FlyoutBackgroundColor):
            case nameof(Shell.FlyoutBackdrop):
                UpdateFlyoutState();
                break;
            case nameof(Shell.FlyoutHeader):
            case nameof(Shell.FlyoutHeaderTemplate):
            case nameof(Shell.FlyoutFooter):
            case nameof(Shell.FlyoutFooterTemplate):
            case nameof(Shell.FlyoutContent):
            case nameof(Shell.FlyoutContentTemplate):
            case nameof(Shell.ItemTemplate):
            case nameof(Shell.MenuItemTemplate):
                RenderAll();
                break;
            case nameof(Shell.CurrentItem):
                RenderAll();
                break;
            case nameof(Shell.CurrentState):
                RenderAll();
                ScheduleHash();
                break;
            default:
                if (args.PropertyName is { } name && name.Contains("Color", StringComparison.Ordinal))
                    ApplyAppearance(CurrentPage);
                break;
        }
    }

    void OnStructureChanged(object? sender, EventArgs args) => RenderAll();

    void ObserveSections(IReadOnlyList<ShellSection> sections)
    {
        foreach (var section in observedSections)
        {
            ((IShellSectionController)section).NavigationRequested -= OnSectionNavigationRequested;
            section.PropertyChanged -= OnSectionPropertyChanged;
        }
        observedSections.Clear();
        foreach (var section in sections)
        {
            ((IShellSectionController)section).NavigationRequested += OnSectionNavigationRequested;
            section.PropertyChanged += OnSectionPropertyChanged;
            observedSections.Add(section);
        }
    }

    // A push or pop in a section (Navigation.PushAsync on a page, or a GoToAsync that changes the stack).
    void OnSectionNavigationRequested(object? sender, Microsoft.Maui.Controls.Internals.NavigationRequestedEventArgs args) => RenderAll();

    void OnSectionPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(ShellSection.CurrentItem) or nameof(BaseShellItem.Title))
            RenderAll();
    }

    void ObservePage(MauiPage? page)
    {
        if (ReferenceEquals(observedPage, page))
            return;
        if (observedPage is not null)
        {
            observedPage.PropertyChanged -= OnPagePropertyChanged;
            if (observedPage.ToolbarItems is INotifyCollectionChanged items)
                items.CollectionChanged -= OnToolbarItemsChanged;
        }
        observedPage = page;
        if (observedPage is not null)
        {
            observedPage.PropertyChanged += OnPagePropertyChanged;
            if (observedPage.ToolbarItems is INotifyCollectionChanged items)
                items.CollectionChanged += OnToolbarItemsChanged;
        }
    }

    // As in MAUI's ShellToolbar: the page's Shell.TitleView, else the nearest one set on its content, section,
    // item or the Shell itself, so one title view on the Shell serves every page.
    View? EffectiveTitleView(MauiPage? page)
    {
        for (Microsoft.Maui.Controls.Element? element = page; element is not null; element = element.Parent)
        {
            if (element.IsSet(Shell.TitleViewProperty))
                return Shell.GetTitleView(element);
            if (ReferenceEquals(element, shell))
                return null;
        }
        return shell is null ? null : Shell.GetTitleView(shell);
    }

    void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        // Title, and Shell's attached properties set on the page (NavBarIsVisible, TabBarIsVisible, TitleView,
        // BackButtonBehavior, the colors).
        if (args.PropertyName is nameof(MauiPage.Title) or "NavBarIsVisible" or "TabBarIsVisible" or "TitleView" or "BackButtonBehavior"
            || (args.PropertyName?.Contains("Color", StringComparison.Ordinal) ?? false))
        {
            var page = CurrentPage;
            RenderNavBar(page);
            RenderTabs(page);
            ApplyAppearance(page);
        }
    }

    void OnToolbarItemsChanged(object? sender, NotifyCollectionChangedEventArgs args) => RenderNavBar(CurrentPage);

    // ----- Pages -----

    Element GetPageElement(MauiPage page)
    {
        if (!pageElements.TryGetValue(page, out var element))
        {
            element = page.ToOouiElement(MauiContextOrThrow);
            pageElements[page] = element;
        }
        return element;
    }

    /// <summary>
    /// Pages that left every section's stack (popped, or replaced by an absolute route) are disconnected.
    /// The content pages stay: Shell keeps them for the next visit of their tab.
    /// </summary>
    void RemoveUnusedPages()
    {
        if (shell is null)
            return;
        var alive = new HashSet<MauiPage>();
        foreach (var item in shell.Items)
        {
            foreach (var section in item.Items)
            {
                foreach (var page in section.Stack)
                {
                    if (page is not null)
                        alive.Add(page);
                }
                foreach (var content in section.Items)
                {
                    if (((IShellContentController)content).Page is { } contentPage)
                        alive.Add(contentPage);
                }
            }
        }
        foreach (var page in pageElements.Keys.ToArray())
        {
            if (alive.Contains(page))
                continue;
            pageElements.Remove(page);
            page.DisconnectHandlers();
        }
    }

    IMauiContext MauiContextOrThrow => MauiContext ?? throw new InvalidOperationException("The Shell is not connected to an Ooui context.");

    // ----- Browser address -----

    void OnNavigating(object? sender, ShellNavigatingEventArgs args)
    {
        pendingTarget = args.Target?.Location?.OriginalString;
        pendingSource = args.Source;
    }

    void OnNavigated(object? sender, ShellNavigatedEventArgs args)
    {
        RenderAll();
        WriteHash(args.Current?.Location?.OriginalString, args.Source);
        pendingTarget = null;
    }

    // Shell raises Navigated only once the page has appeared, which can come late (or, for a window that never
    // appears, never). The address follows the current state as soon as a navigation has settled instead: the
    // write is posted, so the steps of one GoToAsync end up as one history entry.
    void ScheduleHash()
    {
        if (hashScheduled || !urlSynced)
            return;
        hashScheduled = true;
        var dispatcher = shell?.Dispatcher;
        if (dispatcher is null || !dispatcher.Dispatch(WriteScheduledHash))
            WriteScheduledHash();
    }

    void WriteScheduledHash()
    {
        hashScheduled = false;
        WriteHash(shell?.CurrentState?.Location?.OriginalString, pendingSource);
    }

    void WriteHash(string? location, ShellNavigationSource source)
    {
        var hash = HashOf(location, pendingTarget);
        // The first write after a navigation the browser asked for belongs to that navigation.
        var replace = browserNavigation;
        browserNavigation = false;
        if (!urlSynced || browserWindow is null || hash == currentHash)
        {
            currentHash = urlSynced ? hash : currentHash;
            return;
        }
        currentHash = hash;
        // The browser already has an entry for an address it navigated to itself; Shell's spelling of it replaces it.
        if (replace || source is ShellNavigationSource.Pop or ShellNavigationSource.PopToRoot or ShellNavigationSource.Remove)
            browserWindow.ReplaceHash(hash);
        else
            browserWindow.SetHash(hash);
    }

    /// <summary>
    /// The URL hash of a Shell location. The location Shell reports has no query, so the query of the route that
    /// was asked for is kept when that route ends where the location ends.
    /// </summary>
    public static string HashOf(string? location, string? target)
    {
        if (string.IsNullOrEmpty(location))
            return "";
        // A page pushed without a registered route (a modal page, PushAsync of a page object) has an implicit
        // route that GoToAsync cannot reach again: the address stops at the last page that has a real one.
        var implicitRoute = location.IndexOf("/D_FAULT_", StringComparison.Ordinal);
        if (implicitRoute > 0)
            location = location[..implicitRoute];
        var hash = "#" + location;
        if (target is not null && target.IndexOf('?') is var query and > 0)
        {
            var targetPath = target[..query].TrimEnd('/');
            var lastSegment = targetPath[(targetPath.LastIndexOf('/') + 1)..];
            if (lastSegment.Length > 0 && location.TrimEnd('/').EndsWith("/" + lastSegment, StringComparison.Ordinal))
                hash += target[query..];
        }
        return hash;
    }

    internal string CurrentLocationHash => HashOf(shell?.CurrentState?.Location?.OriginalString, null);

    void OnHashChanged(object? sender, TargetEventArgs args)
    {
        if (shell is null || browserWindow is null)
            return;
        var value = args.Value as string ?? "";
        var hash = Uri.UnescapeDataString(value);
        if (!urlSynced)
        {
            // The browser's first report: its address at load time. A route there is a deep link (a bookmark or a
            // reload); otherwise the address takes the Shell's current route.
            urlSynced = true;
            if (IsRoute(hash) && hash != CurrentLocationHash)
            {
                _ = GoToAsync(hash);
                return;
            }
            currentHash = CurrentLocationHash;
            browserWindow.ReplaceHash(currentHash);
            return;
        }
        if (hash == currentHash || !IsRoute(hash))
            return;
        // The back or forward button, or an edited address.
        currentHash = hash;
        _ = GoToAsync(hash);
    }

    static bool IsRoute(string hash) => hash.StartsWith("#/", StringComparison.Ordinal) && hash.Length > 2;

    async Task GoToAsync(string hash)
    {
        if (shell is null)
            return;
        try
        {
            browserNavigation = true;
            await shell.GoToAsync(hash[1..], animate: false);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            browserNavigation = false;
            // Not a route of this app: show where the app is instead.
            currentHash = CurrentLocationHash;
            browserWindow?.ReplaceHash(currentHash);
        }
    }
}
