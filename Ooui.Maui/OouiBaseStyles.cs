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

    /// <summary>Below this width the tabs share the bar evenly, with the icon above a smaller title.</summary>
    public const int CompactTabsMaxWidth = 600;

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
        $".{Handlers.RefreshViewHandler.ButtonClassName}{{transition:background-color .15s ease,opacity .15s ease}}",
        $".{Handlers.RefreshViewHandler.ButtonClassName}:hover:not(:disabled){{background-color:color-mix(in srgb,currentColor 8%,transparent)!important}}",
        $".{Handlers.RefreshViewHandler.ButtonClassName}:disabled{{opacity:.55;cursor:default!important}}",
    });
}
