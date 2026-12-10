using Microsoft.Maui.Controls;

// TableView and its cells are deprecated in MAUI but still used by existing apps.
#pragma warning disable CS0618

namespace Ooui.Maui.Handlers;

/// <summary>
/// Renders a <see cref="TableView"/>: its sections with their titles (in the section's <c>TextColor</c>) and their
/// cells (see <see cref="OouiCells"/>), grouped like a settings page. Tapping a cell selects it as on the other
/// platforms (a <c>TextCell</c> runs its <c>Command</c>); <c>Intent</c> shapes the look (<c>Settings</c> and
/// <c>Form</c> show the sections as inset groups, <c>Menu</c> and <c>Data</c> as plain lists), and
/// <c>RowHeight</c> or <c>HasUnevenRows</c> set the row height. The table follows changes of its root.
/// </summary>
public class TableViewHandler : OouiViewHandler<TableView, Div>
{
    public static readonly IPropertyMapper<TableView, TableViewHandler> Mapper =
        new PropertyMapper<TableView, TableViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(TableView.Root)] = MapRoot,
            [nameof(TableView.Intent)] = MapIntent,
            [nameof(TableView.RowHeight)] = MapRoot,
            [nameof(TableView.HasUnevenRows)] = MapRoot,
        };

    public const string ClassName = "ooui-table";
    public const string SectionClassName = "ooui-table-section";
    public const string SectionTitleClassName = "ooui-table-section-title";
    public const string RowClassName = "ooui-table-row";

    readonly List<OouiCells.RenderedCell> cells = [];

    public TableViewHandler() : base(Mapper) { }

    protected override Div CreatePlatformView()
    {
        var root = new Div { ClassName = ClassName };
        root.SetAttribute("role", "list");
        return root;
    }

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        VirtualView.ModelChanged += OnModelChanged;
    }

    protected override void DisconnectHandler(Div platformView)
    {
        VirtualView.ModelChanged -= OnModelChanged;
        Clear();
        base.DisconnectHandler(platformView);
    }

    void OnModelChanged(object? sender, EventArgs args) => Render();

    public static void MapRoot(TableViewHandler handler, TableView table) => handler.Render();

    public static void MapIntent(TableViewHandler handler, TableView table) =>
        handler.PlatformView.SetAttribute("data-intent", table.Intent.ToString().ToLowerInvariant());

    void Clear()
    {
        foreach (var cell in cells)
            cell.Dispose();
        cells.Clear();
        foreach (Node child in PlatformView.Children.ToArray())
            PlatformView.RemoveChild(child);
    }

    void Render()
    {
        if (PlatformView is null || MauiContext is null)
            return;
        Clear();
        var table = VirtualView;
        var rowHeight = !table.HasUnevenRows && table.RowHeight > 0 ? table.RowHeight : -1;
        var sectionIndex = 0;
        foreach (var section in table.Root)
        {
            var group = new Div { ClassName = SectionClassName };
            group.SetAttribute("role", "group");
            if (!string.IsNullOrEmpty(section.Title))
            {
                var title = new Div { ClassName = SectionTitleClassName, Text = section.Title };
                title.Style.Color = OouiStyle.ToCss(section.TextColor);
                group.AppendChild(title);
                group.SetAttribute("aria-labelledby", title.Id);
            }
            var rowIndex = 0;
            foreach (var cell in section)
            {
                var rendered = OouiCells.Render(cell, MauiContext, table);
                cells.Add(rendered);
                var row = rendered.Element;
                row.ClassName = OouiCells.CellClassName + " " + RowClassName;
                row.SetAttribute("role", "listitem");
                if (rowHeight > 0)
                    row.Style["min-height"] = rowHeight;
                else if (cell.Height > 0)
                    row.Style["min-height"] = cell.Height;
                var (s, r) = (sectionIndex, rowIndex);
                if (cell is TextCell and not EntryCell || cell is ViewCell)
                {
                    row.SetAttribute("tabindex", "0");
                    row.Style["cursor"] = "pointer";
                    void Select()
                    {
                        if (cell.IsEnabled)
                            table.Model.RowSelected(s, r);
                    }
                    row.Click += (_, _) => Select();
                    row.AddEventListener("keydown", (_, args) =>
                    {
                        if (args.Value is "Enter" or " ")
                            Select();
                    });
                }
                group.AppendChild(row);
                rowIndex++;
            }
            PlatformView.AppendChild(group);
            sectionIndex++;
        }
    }

    internal static string Css => string.Join("", new[]
    {
        $".{ClassName}{{display:flex;flex-direction:column;gap:18px;overflow-y:auto;box-sizing:border-box;padding:8px 0}}",
        $".{SectionTitleClassName}{{font-size:12px;font-weight:600;letter-spacing:.04em;text-transform:uppercase;opacity:.65;padding:0 16px 6px}}",
        $".{SectionClassName}{{display:flex;flex-direction:column}}",
        $".{RowClassName}{{border-bottom:1px solid color-mix(in srgb,currentColor 10%,transparent)}}",
        $".{RowClassName}:last-child{{border-bottom:none}}",
        $".{RowClassName}[tabindex]:hover{{background:color-mix(in srgb,currentColor 6%,transparent)}}",
        $".{RowClassName}:focus-visible{{outline:2px solid currentColor;outline-offset:-2px}}",
        // Settings and forms: each section is an inset, rounded group, as on iOS and in WinUI's settings pages.
        $".{ClassName}[data-intent=settings] .{SectionClassName}>.{RowClassName}:first-of-type,.{ClassName}[data-intent=form] .{SectionClassName}>.{RowClassName}:first-of-type{{border-top-left-radius:10px;border-top-right-radius:10px}}",
        $".{ClassName}[data-intent=settings] .{SectionClassName},.{ClassName}[data-intent=form] .{SectionClassName}{{margin:0 12px}}",
        $".{ClassName}[data-intent=settings] .{RowClassName},.{ClassName}[data-intent=form] .{RowClassName}{{background:color-mix(in srgb,currentColor 5%,transparent)}}",
        $".{ClassName}[data-intent=settings] .{SectionClassName}>.{RowClassName}:last-child,.{ClassName}[data-intent=form] .{SectionClassName}>.{RowClassName}:last-child{{border-bottom-left-radius:10px;border-bottom-right-radius:10px}}",
    });
}
