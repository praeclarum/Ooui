using Microsoft.Maui.Controls;
using MauiMenuItem = Microsoft.Maui.Controls.MenuItem;

namespace Ooui.Maui;

/// <summary>An entry of a menu: a command, a separator or a submenu.</summary>
public sealed record OouiMenuEntry(string Text)
{
    public bool IsEnabled { get; init; } = true;
    public Action? Invoke { get; init; }
    public IReadOnlyList<OouiMenuEntry>? Children { get; init; }
    public bool IsSeparator { get; init; }
    public string? Accelerator { get; init; }
    public string? IconUrl { get; init; }
    public bool IsDestructive { get; init; }

    public static OouiMenuEntry Separator { get; } = new(string.Empty) { IsSeparator = true };
}

/// <summary>
/// Pop-up menus: context menus (<c>FlyoutBase.ContextFlyout</c>, a cell's <c>ContextActions</c>) and the menus of
/// a menu bar. A menu is a fixed panel above everything else, placed at the pointer and kept inside the window;
/// submenus open beside their entry on hover, click or the right arrow key. The arrow keys, Home and End move
/// between entries, Enter and Space choose one, Escape, Tab or a click elsewhere close the menu. The colors follow
/// the app theme.
/// </summary>
public static class OouiMenus
{
    public const string OverlayClassName = "ooui-menu-overlay";
    public const string MenuClassName = "ooui-menu";
    public const string ItemClassName = "ooui-menu-item";
    public const string SeparatorClassName = "ooui-menu-separator";
    public const string AcceleratorClassName = "ooui-menu-accelerator";

    sealed class OpenMenu
    {
        public required OouiMauiSession Session;
        public required Div Overlay;
        public Action? Closed;
        public bool IsClosed;
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<OouiMauiSession, OpenMenu> open = new();

    /// <summary>The session of a view (the browser window it is shown in), or null when it is not shown.</summary>
    public static OouiMauiSession? SessionOf(Microsoft.Maui.Controls.Element? element)
    {
        for (var current = element; current is not null; current = current.Parent)
            if (current is Microsoft.Maui.Controls.Window { Handler.PlatformView: OouiMauiSession session })
                return session;
        return null;
    }

    /// <summary>
    /// The session an Ooui element is shown in, found through the element tree. Views made from templates (list
    /// items, cells) often have no MAUI parent, but their elements are always inside the session.
    /// </summary>
    public static OouiMauiSession? SessionOf(Node? node)
    {
        for (var current = node; current is not null; current = current.ParentNode)
            if (current is OouiMauiSession session)
                return session;
        return null;
    }

    /// <summary>The session of a view, through its MAUI parents or, failing that, its element.</summary>
    public static OouiMauiSession? SessionOf(Microsoft.Maui.Controls.Element? view, Node? element) =>
        SessionOf(view) ?? SessionOf(element);

    /// <summary>The menu open in a session, if any (its panel is the overlay's first child).</summary>
    public static Div? OpenOverlay(OouiMauiSession session) =>
        open.TryGetValue(session, out var menu) && !menu.IsClosed ? menu.Overlay : null;

    /// <summary>Shows a menu at a point of the window (CSS pixels). An open menu closes first.</summary>
    public static void Show(OouiMauiSession session, IReadOnlyList<OouiMenuEntry> entries, double x, double y, string? label = null, Action? closed = null) =>
        Show(session, entries, panel => panel.Call("oouiPlace", x, y), label, closed);

    /// <summary>Shows a menu below an element (a menu bar's item).</summary>
    public static void ShowBelow(OouiMauiSession session, IReadOnlyList<OouiMenuEntry> entries, Element anchor, string? label = null, Action? closed = null) =>
        Show(session, entries, panel => panel.Call("oouiPlaceBelow", anchor), label, closed);

    static void Show(OouiMauiSession session, IReadOnlyList<OouiMenuEntry> entries, Action<Div> place, string? label, Action? closed)
    {
        ArgumentNullException.ThrowIfNull(session);
        Close(session);
        if (entries.Count == 0)
            return;

        var overlay = new Div { ClassName = OverlayClassName };
        var state = new OpenMenu { Session = session, Overlay = overlay, Closed = closed };
        open.AddOrUpdate(session, state);

        var panel = CreatePanel(state, entries, label);
        overlay.AppendChild(panel);
        overlay.Click += (_, _) => Close(session);
        overlay.AddEventListener("contextmenu", (_, _) => Close(session));
        session.AppendChild(overlay);
        place(panel);
    }

    /// <summary>Closes the session's menu, if one is open.</summary>
    public static void Close(OouiMauiSession session)
    {
        if (!open.TryGetValue(session, out var menu) || menu.IsClosed)
            return;
        menu.IsClosed = true;
        open.Remove(session);
        if (session.Children.Contains(menu.Overlay))
            session.RemoveChild(menu.Overlay);
        menu.Closed?.Invoke();
    }

    static Div CreatePanel(OpenMenu state, IReadOnlyList<OouiMenuEntry> entries, string? label)
    {
        var dark = Application.Current?.RequestedTheme == Microsoft.Maui.ApplicationModel.AppTheme.Dark;
        var panel = new Div { ClassName = MenuClassName };
        panel.SetAttribute("role", "menu");
        panel.SetAttribute("data-theme", dark ? "dark" : "light");
        if (!string.IsNullOrEmpty(label))
            panel.SetAttribute("aria-label", label);

        var items = new List<Div>();
        foreach (var entry in entries)
        {
            if (entry.IsSeparator)
            {
                var separator = new Div { ClassName = SeparatorClassName };
                separator.SetAttribute("role", "separator");
                panel.AppendChild(separator);
                continue;
            }
            var item = CreateItem(state, entry, items);
            items.Add(item);
            panel.AppendChild(item);
        }
        return panel;
    }

    static Div CreateItem(OpenMenu state, OouiMenuEntry entry, List<Div> siblings)
    {
        var item = new Div { ClassName = ItemClassName };
        item.SetAttribute("role", "menuitem");
        item.SetAttribute("tabindex", "-1");
        if (!entry.IsEnabled)
            item.SetAttribute("aria-disabled", "true");
        if (entry.IsDestructive)
            item.SetAttribute("data-destructive", "true");

        var icon = new Span();
        icon.SetAttribute("aria-hidden", "true");
        icon.ClassName = ItemClassName + "-icon";
        if (!string.IsNullOrEmpty(entry.IconUrl))
            icon.Style["background-image"] = $"url(\"{entry.IconUrl}\")";
        item.AppendChild(icon);
        item.AppendChild(new Span(entry.Text) { ClassName = ItemClassName + "-text" });

        Div? submenu = null;
        if (entry.Children is { Count: > 0 } children)
        {
            item.SetAttribute("aria-haspopup", "menu");
            item.SetAttribute("aria-expanded", "false");
            var arrow = new Span("›") { ClassName = AcceleratorClassName };
            arrow.SetAttribute("aria-hidden", "true");
            item.AppendChild(arrow);
            submenu = CreatePanel(state, children, entry.Text);
            item.AppendChild(submenu);
        }
        else if (!string.IsNullOrEmpty(entry.Accelerator))
        {
            item.AppendChild(new Span(entry.Accelerator) { ClassName = AcceleratorClassName });
        }

        void SetOpen(bool value) => item.SetAttribute("aria-expanded", value ? "true" : "false");

        void Choose()
        {
            if (!entry.IsEnabled)
                return;
            if (submenu is not null)
            {
                SetOpen(true);
                FocusFirst(submenu);
                return;
            }
            Close(state.Session);
            entry.Invoke?.Invoke();
        }

        item.Click += (_, _) => Choose();
        item.AddEventListener("keydown", (_, args) =>
        {
            var index = siblings.IndexOf(item);
            switch (args.Value)
            {
                case "ArrowDown":
                    siblings[(index + 1) % siblings.Count].Focus();
                    break;
                case "ArrowUp":
                    siblings[(index - 1 + siblings.Count) % siblings.Count].Focus();
                    break;
                case "Home":
                    siblings[0].Focus();
                    break;
                case "End":
                    siblings[^1].Focus();
                    break;
                case "Enter":
                case " ":
                    Choose();
                    break;
                case "ArrowRight" when submenu is not null:
                    SetOpen(true);
                    FocusFirst(submenu);
                    break;
                case "Escape":
                case "Tab":
                    Close(state.Session);
                    break;
            }
        });
        if (submenu is not null)
        {
            // Left in a submenu goes back to its entry.
            submenu.AddEventListener("keydown", (_, args) =>
            {
                if (args.Value is "ArrowLeft")
                {
                    SetOpen(false);
                    item.Focus();
                }
            });
        }
        return item;
    }

    static void FocusFirst(Div panel)
    {
        if (panel.Children.OfType<Div>().FirstOrDefault(child => child.ClassName == ItemClassName && child.GetAttribute("aria-disabled") is null) is { } first)
            first.Focus();
    }

    /// <summary>The entries of a MAUI menu: <c>MenuFlyoutItem</c>, <c>MenuFlyoutSubItem</c> and <c>MenuFlyoutSeparator</c>.</summary>
    public static IReadOnlyList<OouiMenuEntry> EntriesOf(IEnumerable<IMenuElement> elements)
    {
        var entries = new List<OouiMenuEntry>();
        foreach (var element in elements)
        {
            switch (element)
            {
                case IMenuFlyoutSeparator:
                    entries.Add(OouiMenuEntry.Separator);
                    break;
                case IMenuFlyoutSubItem sub:
                    entries.Add(new OouiMenuEntry(sub.Text ?? string.Empty)
                    {
                        IsEnabled = sub.IsEnabled,
                        Children = EntriesOf(sub),
                        IconUrl = IconUrl(sub),
                    });
                    break;
                case IMenuFlyoutItem item:
                    entries.Add(new OouiMenuEntry(item.Text ?? string.Empty)
                    {
                        IsEnabled = item.IsEnabled,
                        Invoke = item.Clicked,
                        Accelerator = Accelerator(item),
                        IconUrl = IconUrl(item),
                    });
                    break;
            }
        }
        return entries;
    }

    /// <summary>The entries of a cell's <c>ContextActions</c>; a destructive action is shown in red.</summary>
    public static IReadOnlyList<OouiMenuEntry> EntriesOfActions(IEnumerable<MauiMenuItem> actions) =>
        actions.Select(action => new OouiMenuEntry(action.Text ?? string.Empty)
        {
            IsEnabled = action.IsEnabled,
            IsDestructive = action.IsDestructive,
            Invoke = ((IMenuItemController)action).Activate,
            IconUrl = Handlers.ImageSources.ToUrl(action.IconImageSource),
        }).ToList();

    static string? IconUrl(IMenuElement element) =>
        element is IImageSourcePart { Source: ImageSource source } ? Handlers.ImageSources.ToUrl(source) : null;

    /// <summary>The first keyboard accelerator as text, such as <c>Ctrl+S</c>.</summary>
    static string? Accelerator(IMenuFlyoutItem item)
    {
        if (item.KeyboardAccelerators is not { Count: > 0 } accelerators)
            return null;
        var accelerator = accelerators[0];
        var parts = new List<string>();
        var modifiers = accelerator.Modifiers;
        if (modifiers.HasFlag(Microsoft.Maui.KeyboardAcceleratorModifiers.Ctrl)) parts.Add("Ctrl");
        if (modifiers.HasFlag(Microsoft.Maui.KeyboardAcceleratorModifiers.Cmd)) parts.Add("⌘");
        if (modifiers.HasFlag(Microsoft.Maui.KeyboardAcceleratorModifiers.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(Microsoft.Maui.KeyboardAcceleratorModifiers.Shift)) parts.Add("Shift");
        if (!string.IsNullOrEmpty(accelerator.Key)) parts.Add(accelerator.Key.ToUpperInvariant());
        return string.Join("+", parts);
    }

    internal static string Css => string.Join("", new[]
    {
        $".{OverlayClassName}{{position:fixed;inset:0;z-index:1100}}",
        $".{MenuClassName}{{position:fixed;min-width:200px;max-width:min(360px,calc(100vw - 8px));max-height:calc(100vh - 8px);overflow-y:auto;box-sizing:border-box;padding:4px;border-radius:10px;font:inherit;font-size:14px;background:#ffffff;color:#141b2b;border:1px solid rgba(20,27,43,.12);box-shadow:0 12px 32px rgba(0,0,0,.18)}}",
        $".{MenuClassName}[data-theme=dark]{{background:#1b2331;color:#e8ecf3;border-color:rgba(232,236,243,.12)}}",
        $".{ItemClassName}{{position:relative;display:flex;align-items:center;gap:10px;padding:8px 10px;border-radius:6px;cursor:pointer;outline:none;white-space:nowrap}}",
        $".{ItemClassName}:hover,.{ItemClassName}:focus,.{ItemClassName}[aria-expanded=true]{{background:color-mix(in srgb,currentColor 10%,transparent)}}",
        $".{ItemClassName}[aria-disabled=true]{{opacity:.45;cursor:default}}",
        $".{ItemClassName}[data-destructive=true]{{color:#c0362c}}",
        $".{MenuClassName}[data-theme=dark] .{ItemClassName}[data-destructive=true]{{color:#ff7b70}}",
        $".{ItemClassName}-icon{{flex:0 0 16px;width:16px;height:16px;background:center/contain no-repeat}}",
        $".{ItemClassName}-text{{flex:1 1 auto;overflow:hidden;text-overflow:ellipsis}}",
        $".{AcceleratorClassName}{{flex:0 0 auto;opacity:.6;font-size:12px;margin-left:16px}}",
        $".{SeparatorClassName}{{height:1px;margin:4px 6px;background:color-mix(in srgb,currentColor 14%,transparent)}}",
        // A submenu opens beside its entry: on hover, or when the entry is expanded by click or keyboard.
        $".{ItemClassName}>.{MenuClassName}{{display:none;position:absolute;left:calc(100% - 4px);top:-5px}}",
        $".{ItemClassName}:hover>.{MenuClassName},.{ItemClassName}[aria-expanded=true]>.{MenuClassName}{{display:block}}",
    });
}
