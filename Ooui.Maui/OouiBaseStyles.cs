namespace Ooui.Maui;

/// <summary>
/// The few rules an inline style cannot express: hover and focus states of Ooui's own chrome, and the
/// tab bar's phone layout. Handlers mark their elements with these class names; app styles stay inline.
/// </summary>
public static class OouiBaseStyles
{
    public const string TabBarClassName = "ooui-tabbar";
    public const string TabClassName = "ooui-tab";
    public const string TabLabelClassName = "ooui-tab-label";

    public const string ShellClassName = "ooui-shell";
    public const string ShellFlyoutClassName = "ooui-shell-flyout";
    public const string ShellFlyoutHeaderClassName = "ooui-shell-flyout-header";
    public const string ShellFlyoutItemsClassName = "ooui-shell-flyout-items";
    public const string ShellFlyoutFooterClassName = "ooui-shell-flyout-footer";
    public const string ShellFlyoutItemClassName = "ooui-shell-flyout-item";
    public const string ShellFlyoutSeparatorClassName = "ooui-shell-flyout-separator";
    public const string ShellBackdropClassName = "ooui-shell-backdrop";
    public const string ShellMainClassName = "ooui-shell-main";
    public const string ShellNavBarClassName = "ooui-shell-navbar";
    public const string ShellMenuButtonClassName = "ooui-shell-menu";
    public const string ShellTitleClassName = "ooui-shell-title";
    public const string ShellToolbarClassName = "ooui-shell-toolbar";
    public const string ShellToolbarItemClassName = "ooui-shell-toolbar-item";
    public const string ShellTabBarClassName = "ooui-shell-tabbar";
    public const string ShellTopTabsClassName = "ooui-shell-toptabs";
    public const string ShellTabClassName = "ooui-shell-tab";
    public const string ShellPageClassName = "ooui-shell-page";

    /// <summary>
    /// From this width a <see cref="Microsoft.Maui.FlyoutBehavior.Flyout"/> flyout is a sidebar, below it a drawer
    /// behind a menu button (the widths at which WinUI's NavigationView, which MAUI uses on Windows, does the same).
    /// </summary>
    public const int SidebarMinWidth = 1008;

    /// <summary>Below this width the tabs share the bar evenly, with the icon above a smaller title.</summary>
    public const int CompactTabsMaxWidth = 600;

    const string Line = "color-mix(in srgb,currentColor 12%,transparent)";
    const string Hover = "color-mix(in srgb,currentColor 8%,transparent)";
    const string Accent = "var(--ooui-shell-accent,#2563eb)";

    static string ShellCss => string.Join("", new[]
    {
        $".{ShellClassName}{{display:flex;align-items:stretch;min-height:100vh;position:relative}}",
        $".{ShellFlyoutClassName}{{flex:0 0 var(--ooui-flyout-width,280px);width:var(--ooui-flyout-width,280px);box-sizing:border-box;position:sticky;top:0;height:100vh;overflow-y:auto;display:flex;flex-direction:column;background:var(--ooui-flyout-background,Canvas);border-right:1px solid {Line};z-index:30}}",
        $".{ShellFlyoutItemsClassName}{{display:flex;flex-direction:column;gap:2px;padding:8px;flex:1 1 auto}}",
        $".{ShellFlyoutSeparatorClassName}{{height:1px;margin:6px 8px;background:{Line}}}",
        $".{ShellFlyoutItemClassName}{{display:flex;align-items:center;width:100%;text-align:start;font:inherit;color:inherit;background:transparent;border:none;border-radius:8px;padding:10px 12px;cursor:pointer}}",
        $".{ShellFlyoutItemClassName}>span{{display:inline-flex;align-items:center;gap:12px;min-width:0}}",
        $".{ShellFlyoutItemClassName}:hover{{background:{Hover}}}",
        $".{ShellFlyoutItemClassName}[data-checked=true]{{background:color-mix(in srgb,{Accent} 14%,transparent);color:{Accent};font-weight:600}}",
        $".{ShellFlyoutItemClassName}:focus-visible,.{ShellTabClassName}:focus-visible,.{ShellNavBarClassName}>button:focus-visible{{outline:2px solid currentColor;outline-offset:-2px}}",
        $".{ShellBackdropClassName}{{display:none}}",
        $".{ShellMainClassName}{{flex:1 1 auto;min-width:0;display:flex;flex-direction:column}}",
        $".{ShellNavBarClassName}{{order:0;position:sticky;top:0;z-index:20;display:flex;align-items:center;gap:8px;min-height:52px;padding:0 12px;box-sizing:border-box;background:var(--ooui-shell-bar,Canvas);color:var(--ooui-shell-bar-text,inherit);border-bottom:1px solid {Line}}}",
        $".{ShellNavBarClassName}>button{{flex:0 0 auto;font:inherit;font-size:20px;line-height:1;color:var(--ooui-shell-bar-icons,inherit);background:transparent;border:none;border-radius:8px;width:40px;height:40px;cursor:pointer;display:inline-flex;align-items:center;justify-content:center}}",
        $".{ShellNavBarClassName}>button:hover{{background:{Hover}}}",
        $".{ShellMenuButtonClassName}[data-hidden=true]{{display:none!important}}",
        $".{ShellTitleClassName}{{flex:1 1 auto;min-width:0;font-weight:600;font-size:17px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}}",
        $".{ShellToolbarClassName}{{display:flex;align-items:center;gap:4px}}",
        $".{ShellToolbarItemClassName}{{font:inherit;color:var(--ooui-shell-bar-icons,inherit);background:transparent;border:none;border-radius:8px;padding:8px 10px;cursor:pointer;display:inline-flex;align-items:center;gap:6px}}",
        $".{ShellToolbarItemClassName}:hover:not(:disabled){{background:{Hover}}}",
        $".{ShellTabBarClassName},.{ShellTopTabsClassName}{{display:flex;gap:4px;padding:0 8px;overflow-x:auto;scrollbar-width:none;background:var(--ooui-shell-tabs,Canvas);border-bottom:1px solid {Line}}}",
        $".{ShellTabBarClassName}{{order:1}}.{ShellTopTabsClassName}{{order:2}}.{ShellPageClassName}{{order:3;flex:1 1 auto;min-width:0}}",
        $".{ShellTabClassName}{{flex:0 0 auto;display:inline-flex;align-items:center;gap:8px;font:inherit;font-size:14px;white-space:nowrap;color:var(--ooui-shell-tab-unselected,inherit);opacity:.8;background:transparent;border:none;border-bottom:2px solid transparent;padding:10px 14px;cursor:pointer}}",
        $".{ShellTabClassName}:hover{{background:{Hover}}}",
        $".{ShellTabClassName}[aria-selected=true]{{opacity:1;color:var(--ooui-shell-tab-selected,{Accent});border-bottom-color:currentColor;font-weight:600}}",
        $".{ShellClassName}[data-flyout=disabled] .{ShellFlyoutClassName},.{ShellClassName}[data-flyout=disabled] .{ShellMenuButtonClassName},.{ShellClassName}[data-flyout=locked] .{ShellMenuButtonClassName}{{display:none}}",
        $"@media (min-width:{SidebarMinWidth}px){{.{ShellClassName}[data-flyout=flyout] .{ShellMenuButtonClassName}{{display:none}}}}",
        $"@media (max-width:{SidebarMinWidth - 1}px){{{Drawer("flyout")}}}",
        // A popover flyout (FlyoutPage) is a drawer at every width.
        Drawer("popover"),
        $"@media (max-width:{CompactTabsMaxWidth}px){{",
        $".{ShellTabBarClassName}{{order:10;position:sticky;bottom:0;z-index:20;gap:0;padding:0;border-bottom:none;border-top:1px solid {Line}}}",
        $".{ShellTabBarClassName} .{ShellTabClassName}{{flex:1 1 0;min-width:0;flex-direction:column;gap:3px;padding:8px 2px 6px;font-size:11.5px;border-bottom:none;border-top:2px solid transparent}}",
        $".{ShellTabBarClassName} .{ShellTabClassName}[aria-selected=true]{{border-top-color:currentColor}}",
        "}",
        $"@media (prefers-reduced-motion:reduce){{.{ShellFlyoutClassName}{{transition:none!important}}}}",
    });

    static string Drawer(string mode) => string.Join("", new[]
    {
        $".{ShellClassName}[data-flyout={mode}] .{ShellFlyoutClassName}{{position:fixed;left:0;top:0;bottom:0;height:auto;max-width:85vw;transform:translateX(-100%);visibility:hidden;transition:transform .2s ease,visibility .2s;z-index:50}}",
        $".{ShellClassName}[data-flyout={mode}][data-open=true] .{ShellFlyoutClassName}{{transform:none;visibility:visible;box-shadow:0 10px 40px rgba(0,0,0,.25)}}",
        $".{ShellClassName}[data-flyout={mode}][data-open=true] .{ShellBackdropClassName}{{display:block;position:fixed;inset:0;background:var(--ooui-flyout-backdrop,rgba(0,0,0,.35));z-index:45}}",
    });

    public static string Css { get; } = string.Join("", new[]
    {
        $".{TabBarClassName}::-webkit-scrollbar{{display:none}}",
        $".{TabClassName}{{transition:color .15s ease,background-color .15s ease}}",
        $".{TabClassName}:hover{{background-color:color-mix(in srgb,currentColor 7%,transparent)!important}}",
        $".{TabClassName}:focus-visible{{outline:2px solid currentColor;outline-offset:-4px}}",
        $"@media (max-width:{CompactTabsMaxWidth}px){{",
        $".{TabBarClassName}{{padding:0!important;gap:0!important}}",
        $".{TabClassName}{{flex:1 1 0!important;min-width:0!important;flex-direction:column!important;justify-content:center!important;gap:3px!important;padding:8px 2px 6px!important;font-size:11.5px!important;line-height:1.2}}",
        $".{TabLabelClassName}{{max-width:100%;overflow:hidden;text-overflow:ellipsis}}",
        "}",
        ShellCss,
        $".{Handlers.RefreshViewHandler.ButtonClassName}{{transition:background-color .15s ease,opacity .15s ease}}",
        $".{Handlers.RefreshViewHandler.ButtonClassName}:hover:not(:disabled){{background-color:color-mix(in srgb,currentColor 8%,transparent)!important}}",
        $".{Handlers.RefreshViewHandler.ButtonClassName}:disabled{{opacity:.55;cursor:default!important}}",
    });
}
