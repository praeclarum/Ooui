using System.Globalization;
using Microsoft.Maui.Handlers;
using ILayout = Microsoft.Maui.ILayout;

namespace Ooui.Maui.Handlers;

public class GridHandler : LayoutHandler
{
    public new static readonly IPropertyMapper<ILayout, GridHandler> Mapper =
        new PropertyMapper<ILayout, GridHandler>(LayoutHandler.Mapper)
        {
            [nameof(IGridLayout.RowDefinitions)] = MapGrid,
            [nameof(IGridLayout.ColumnDefinitions)] = MapGrid,
            [nameof(IGridLayout.RowSpacing)] = MapGrid,
            [nameof(IGridLayout.ColumnSpacing)] = MapGrid,
            [nameof(ILayout.Count)] = MapGrid,
            ["Column"] = MapChildPlacement,
            ["Row"] = MapChildPlacement,
            ["ColumnSpan"] = MapChildPlacement,
            ["RowSpan"] = MapChildPlacement,
        };

    public GridHandler() : base(Mapper) { }

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        if (VirtualView is Microsoft.Maui.Controls.Grid grid)
        {
            grid.ColumnDefinitions.ItemSizeChanged += OnDefinitionsChanged;
            grid.RowDefinitions.ItemSizeChanged += OnDefinitionsChanged;
        }
    }

    protected override void DisconnectHandler(Div platformView)
    {
        if (VirtualView is Microsoft.Maui.Controls.Grid grid)
        {
            grid.ColumnDefinitions.ItemSizeChanged -= OnDefinitionsChanged;
            grid.RowDefinitions.ItemSizeChanged -= OnDefinitionsChanged;
        }
        base.DisconnectHandler(platformView);
    }

    void OnDefinitionsChanged(object? sender, EventArgs args) => UpdateLayout();

    bool updatingLayout;
    bool layoutInvalidated;

    protected override void UpdateLayout()
    {
        if (updatingLayout)
        {
            layoutInvalidated = true;
            return;
        }
        updatingLayout = true;
        try
        {
            do
            {
                layoutInvalidated = false;
                base.UpdateLayout();
                if (VirtualView is not IGridLayout grid) return;
                OouiStyle.SetDisplay(PlatformView, "grid");
                // Without definitions MAUI has a single star column; an implicit auto column would grow to the
                // natural width of an image instead.
                PlatformView.Style["grid-template-columns"] = grid.ColumnDefinitions.Count == 0
                    ? "minmax(0, 1fr)"
                    : string.Join(" ", grid.ColumnDefinitions.Select(column => Length(column.Width)));
                PlatformView.Style["grid-template-rows"] = string.Join(" ", grid.RowDefinitions.Select(row => Length(row.Height)));
                OouiStyle.SetDimension(PlatformView.Style, "row-gap", grid.RowSpacing);
                OouiStyle.SetDimension(PlatformView.Style, "column-gap", grid.ColumnSpacing);
                foreach (var child in grid) UpdateChild(child);
            } while (layoutInvalidated);
        }
        finally
        {
            updatingLayout = false;
        }
    }

    protected override void UpdateChild(IView view)
    {
        if (VirtualView is not IGridLayout grid || view.Handler is not IElementHandler { PlatformView: Element element }) return;
        element.Style["grid-row-start"] = grid.GetRow(view) + 1;
        element.Style["grid-row-end"] = $"span {grid.GetRowSpan(view)}";
        element.Style["grid-column-start"] = grid.GetColumn(view) + 1;
        element.Style["grid-column-end"] = $"span {grid.GetColumnSpan(view)}";
        element.Style["justify-self"] = OouiStyle.ToCss(view.HorizontalLayoutAlignment);
        element.Style["align-self"] = OouiStyle.ToCss(view.VerticalLayoutAlignment);
    }

    protected override void OnChildPropertyChanged(IView view, string propertyName)
    {
        if (propertyName is "Row" or "Column" or "RowSpan" or "ColumnSpan" or
            nameof(Microsoft.Maui.Controls.Grid.RowProperty) or
            nameof(Microsoft.Maui.Controls.Grid.ColumnProperty) or
            nameof(Microsoft.Maui.Controls.Grid.RowSpanProperty) or
            nameof(Microsoft.Maui.Controls.Grid.ColumnSpanProperty))
        {
            UpdateChild(view);
            return;
        }
        base.OnChildPropertyChanged(view, propertyName);
    }

    public static void MapGrid(GridHandler handler, ILayout layout) => handler.UpdateLayout();

    public static void MapChildPlacement(GridHandler handler, IView view) => handler.UpdateChild(view);

    static string Length(GridLength length)
    {
        if (length.IsAuto) return "auto";
        // A bare fr track never shrinks below its content's min-content width, so an image or a long word
        // pushes the whole grid wider than its container. MAUI's star sizing divides the space that is left,
        // which is what minmax(0, Nfr) means.
        if (length.IsStar) return "minmax(0, " + length.Value.ToString(CultureInfo.InvariantCulture) + "fr)";
        return length.Value.ToString(CultureInfo.InvariantCulture) + "px";
    }
}
