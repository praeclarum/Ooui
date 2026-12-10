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
        new PropertyMapper<IWindow, WindowHandler>(ElementMapper)
        {
            [nameof(IMenuBarElement.MenuBar)] = MapMenuBar,
        };

    public const string MenuBarClassName = "ooui-menubar";
    public const string MenuBarItemClassName = "ooui-menubar-item";

    Div? menuBar;

    /// <summary>
    /// The current page's <c>MenuBarItems</c> (MAUI's desktop menu bar) as a bar above the window's content: each
    /// item opens its menu below it on click or with the down arrow key; left and right move along the bar.
    /// </summary>
    public static void MapMenuBar(WindowHandler handler, IWindow window)
    {
        var session = handler.PlatformView;
        if (handler.menuBar is not null && session.Children.Contains(handler.menuBar))
            session.RemoveChild(handler.menuBar);
        handler.menuBar = null;
        if ((window as IMenuBarElement)?.MenuBar is not { Count: > 0 } items)
        {
            session.RemoveAttribute("data-menubar");
            return;
        }

        var bar = new Div { ClassName = MenuBarClassName };
        bar.SetAttribute("role", "menubar");
        var buttons = new List<Button>();
        foreach (var item in items)
        {
            var button = new Button(item.Text ?? string.Empty) { ClassName = MenuBarItemClassName };
            button.SetAttribute("type", "button");
            button.SetAttribute("role", "menuitem");
            button.SetAttribute("aria-haspopup", "menu");
            button.SetAttribute("aria-expanded", "false");
            if (!item.IsEnabled || !items.IsEnabled)
                button.SetAttribute("disabled", string.Empty);
            void Open()
            {
                button.SetAttribute("aria-expanded", "true");
                OouiMenus.ShowBelow(session, OouiMenus.EntriesOf(item), button, item.Text,
                    closed: () => button.SetAttribute("aria-expanded", "false"));
            }
            button.Click += (_, _) => Open();
            button.AddEventListener("keydown", (_, args) =>
            {
                var index = buttons.IndexOf(button);
                switch (args.Value)
                {
                    case "ArrowDown":
                        Open();
                        break;
                    case "ArrowRight":
                        buttons[(index + 1) % buttons.Count].Focus();
                        break;
                    case "ArrowLeft":
                        buttons[(index - 1 + buttons.Count) % buttons.Count].Focus();
                        break;
                }
            });
            buttons.Add(button);
            bar.AppendChild(button);
        }
        handler.menuBar = bar;
        session.SetAttribute("data-menubar", "true");
        if (session.Children.Count > 0)
            session.InsertBefore(bar, session.Children[0]);
        else
            session.AppendChild(bar);
    }

    /// <summary>The menu bar, when the current page has one.</summary>
    public Div? MenuBar => menuBar;

    public static readonly CommandMapper<IWindow, WindowHandler> CommandMapper =
        new(ElementCommandMapper);

    readonly OouiMauiSession? session;

    public WindowHandler() : base(Mapper, CommandMapper) { }

    internal WindowHandler(OouiMauiSession session) : this() => this.session = session;

    object IWindowHandler.PlatformView => PlatformView;

    protected override OouiMauiSession CreatePlatformElement() =>
        session ?? throw new InvalidOperationException("A window handler is created by its OouiMauiSession.");
}
