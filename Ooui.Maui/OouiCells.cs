using System.ComponentModel;
using Microsoft.Maui.Controls;
using MauiImageCell = Microsoft.Maui.Controls.ImageCell;

// The cells are deprecated in MAUI together with ListView and TableView, but existing apps still use them.
#pragma warning disable CS0618

namespace Ooui.Maui;

/// <summary>
/// Renders the cells of <c>ListView</c> and <c>TableView</c>: <c>TextCell</c> (text and detail), <c>ImageCell</c>
/// (with its image), <c>SwitchCell</c> (a switch), <c>EntryCell</c> (a label and a text field), and
/// <c>ViewCell</c> (any view). The rendering follows the cell's properties as they change; a cell with
/// <c>ContextActions</c> opens them as a menu on right click or long press.
/// </summary>
public static class OouiCells
{
    public const string CellClassName = "ooui-cell";
    public const string TextClassName = "ooui-cell-text";
    public const string DetailClassName = "ooui-cell-detail";
    public const string ImageClassName = "ooui-cell-image";
    public const string LabelClassName = "ooui-cell-label";
    public const string EntryClassName = "ooui-cell-entry";
    public const string SwitchClassName = "ooui-cell-switch";

    /// <summary>A rendered cell; disposing it stops following the cell.</summary>
    public sealed class RenderedCell : IDisposable
    {
        readonly Action dispose;
        internal RenderedCell(Element element, Action dispose)
        {
            Element = element;
            this.dispose = dispose;
        }

        public Element Element { get; }

        public void Dispose() => dispose();
    }

    /// <summary>
    /// Renders a cell. A <c>ViewCell</c> without a view gives an empty element. <paramref name="owner"/> is the list
    /// or table, for cells that have no parent of their own.
    /// </summary>
    public static RenderedCell Render(Cell cell, IMauiContext context, Microsoft.Maui.Controls.Element? owner = null)
    {
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(context);
        var element = new Div { ClassName = CellClassName };
        var cleanup = new List<Action>();

        switch (cell)
        {
            case ViewCell viewCell:
                if (viewCell.View is IView view)
                    element.AppendChild(view.ToOouiElement(context));
                break;

            case SwitchCell switchCell:
                RenderSwitch(element, switchCell, cleanup);
                break;

            case EntryCell entryCell:
                RenderEntry(element, entryCell, cleanup);
                break;

            case TextCell textCell:
                RenderText(element, textCell, cleanup);
                break;
        }

        void OnEnabled(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(Cell.IsEnabled))
                UpdateEnabled();
        }
        void UpdateEnabled()
        {
            if (cell.IsEnabled) element.RemoveAttribute("aria-disabled");
            else element.SetAttribute("aria-disabled", "true");
        }
        UpdateEnabled();
        cell.PropertyChanged += OnEnabled;
        cleanup.Add(() => cell.PropertyChanged -= OnEnabled);

        // Context actions: the app's menu instead of the browser's.
        TargetEventHandler contextMenu = (_, args) =>
        {
            if (!cell.HasContextActions || (OouiMenus.SessionOf(cell) ?? OouiMenus.SessionOf(owner) ?? OouiMenus.SessionOf(element)) is not { } session)
                return;
            OouiMenus.Show(session, OouiMenus.EntriesOfActions(cell.ContextActions), args.ClientX, args.ClientY);
        };
        element.AddEventListener("contextmenu", contextMenu);
        cleanup.Add(() => element.RemoveEventListener("contextmenu", contextMenu));

        return new RenderedCell(element, () =>
        {
            foreach (var action in cleanup)
                action();
        });
    }

    static void Follow(Cell cell, List<Action> cleanup, Action<string?> update)
    {
        PropertyChangedEventHandler handler = (_, args) => update(args.PropertyName);
        cell.PropertyChanged += handler;
        cleanup.Add(() => cell.PropertyChanged -= handler);
        update(null);
    }

    static void RenderText(Div element, TextCell cell, List<Action> cleanup)
    {
        element.SetAttribute("data-kind", cell is MauiImageCell ? "image" : "text");
        Element? image = null;
        if (cell is MauiImageCell)
        {
            image = new Image { ClassName = ImageClassName };
            image.SetAttribute("alt", "");
            element.AppendChild(image);
        }
        var texts = new Div();
        texts.Style["min-width"] = "0";
        var text = new Span { ClassName = TextClassName };
        var detail = new Span { ClassName = DetailClassName };
        texts.AppendChild(text);
        texts.AppendChild(detail);
        element.AppendChild(texts);

        Follow(cell, cleanup, property =>
        {
            text.Text = cell.Text ?? string.Empty;
            text.Style.Color = OouiStyle.ToCss(cell.TextColor);
            detail.Text = cell.Detail ?? string.Empty;
            detail.Style.Color = OouiStyle.ToCss(cell.DetailColor);
            OouiStyle.SetVisible(detail, !string.IsNullOrEmpty(cell.Detail));
            if (image is not null && cell is MauiImageCell imageCell)
            {
                var url = Handlers.ImageSources.ToUrl(imageCell.ImageSource);
                if (string.IsNullOrEmpty(url)) image.RemoveAttribute("src");
                else image.SetAttribute("src", url);
                OouiStyle.SetVisible(image, !string.IsNullOrEmpty(url));
            }
        });
    }

    static void RenderSwitch(Div element, SwitchCell cell, List<Action> cleanup)
    {
        element.SetAttribute("data-kind", "switch");
        var label = new Label { ClassName = LabelClassName };
        var toggle = new Input(InputType.Checkbox) { ClassName = "ooui-switch " + SwitchClassName };
        toggle.SetAttribute("role", "switch");
        label.AppendChild(new Span { ClassName = TextClassName });
        label.AppendChild(toggle);
        element.AppendChild(label);
        var text = (Span)label.Children[0];

        TargetEventHandler changed = (_, _) => cell.On = toggle.IsChecked;
        toggle.Change += changed;
        cleanup.Add(() => toggle.Change -= changed);

        Follow(cell, cleanup, _ =>
        {
            text.Text = cell.Text ?? string.Empty;
            toggle.IsChecked = cell.On;
            toggle.Style["accent-color"] = OouiStyle.ToCss(cell.OnColor);
            if (cell.IsEnabled) toggle.RemoveAttribute("disabled");
            else toggle.SetAttribute("disabled", string.Empty);
        });
    }

    static void RenderEntry(Div element, EntryCell cell, List<Action> cleanup)
    {
        element.SetAttribute("data-kind", "entry");
        var label = new Label { ClassName = LabelClassName };
        var caption = new Span { ClassName = TextClassName };
        var input = new TextInput { ClassName = EntryClassName };
        label.AppendChild(caption);
        label.AppendChild(input);
        element.AppendChild(label);

        TargetEventHandler typed = (_, _) => cell.Text = input.Value;
        TargetEventHandler key = (_, args) =>
        {
            if (args.Value is "Enter")
                ((IEntryCellController)cell).SendCompleted();
        };
        input.Input += typed;
        input.AddEventListener("keydown", key);
        cleanup.Add(() =>
        {
            input.Input -= typed;
            input.RemoveEventListener("keydown", key);
        });

        Follow(cell, cleanup, property =>
        {
            caption.Text = cell.Label ?? string.Empty;
            caption.Style.Color = OouiStyle.ToCss(cell.LabelColor);
            // While typing the field already shows the text; setting it again would move the caret.
            if (property is null or nameof(EntryCell.Text) && input.Value != (cell.Text ?? string.Empty))
                input.Value = cell.Text ?? string.Empty;
            input.Placeholder = cell.Placeholder ?? string.Empty;
            input.Style.TextAlign = cell.HorizontalTextAlignment.ToString().ToLowerInvariant();
            input.SetAttribute("inputmode", cell.Keyboard == Keyboard.Numeric ? "decimal"
                : cell.Keyboard == Keyboard.Telephone ? "tel"
                : cell.Keyboard == Keyboard.Email ? "email"
                : cell.Keyboard == Keyboard.Url ? "url"
                : "text");
            if (cell.IsEnabled) input.RemoveAttribute("disabled");
            else input.SetAttribute("disabled", string.Empty);
        });
    }

    internal static string Css => string.Join("", new[]
    {
        $".{CellClassName}{{display:flex;align-items:center;gap:12px;min-height:44px;box-sizing:border-box;padding:6px 14px}}",
        $".{CellClassName}[aria-disabled=true]{{opacity:.5;pointer-events:none}}",
        $".{CellClassName}>div{{display:flex;flex-direction:column;flex:1 1 auto}}",
        $".{CellClassName}[data-kind=text]>div,.{CellClassName}[data-kind=image]>div{{gap:2px}}",
        $".{DetailClassName}{{font-size:.85em;opacity:.7}}",
        $".{ImageClassName}{{flex:0 0 auto;width:32px;height:32px;object-fit:cover;border-radius:6px}}",
        $".{LabelClassName}{{display:flex;align-items:center;gap:12px;flex:1 1 auto;cursor:pointer}}",
        $".{LabelClassName}>.{TextClassName}{{flex:1 1 auto}}",
        $".{EntryClassName}{{flex:1 1 60%;min-width:0;font:inherit;color:inherit;background:transparent;border:none;border-bottom:1px solid color-mix(in srgb,currentColor 25%,transparent);padding:6px 2px}}",
        $".{EntryClassName}:focus{{outline:none;border-bottom-color:currentColor}}",
    });
}
