using Microsoft.Maui.Controls;
using Relay.ViewModels;

namespace Relay.Maui.Views;

public partial class ReportsPage : ContentPage
{
    readonly BarChartDrawable statusDrawable = new();
    readonly BarChartDrawable categoryDrawable = new();
    readonly GraphicsView statusChart;
    readonly GraphicsView categoryChart;

    public ReportsPage(ReportsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        BindingContext = viewModel;
        statusChart = this.FindByName<GraphicsView>("StatusChart");
        categoryChart = this.FindByName<GraphicsView>("CategoryChart");
        // CarouselView.IndicatorView links the dots to the carousel (position and count).
        this.FindByName<CarouselView>("Highlights").IndicatorView = this.FindByName<IndicatorView>("HighlightDots");
        statusChart.Drawable = statusDrawable;
        categoryChart.Drawable = categoryDrawable;
        // A tap on a bar shows its number below the chart.
        statusChart.EndInteraction += (_, args) => Select(statusChart, statusDrawable, args);
        categoryChart.EndInteraction += (_, args) => Select(categoryChart, categoryDrawable, args);
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is "" or null or nameof(ReportsViewModel.StatusBars) or nameof(ReportsViewModel.CategoryBars))
                Redraw();
        };
        if (Microsoft.Maui.Controls.Application.Current is { } app)
            app.RequestedThemeChanged += (_, _) => Redraw();
        Redraw();
    }

    public ReportsViewModel ViewModel { get; }

    void Redraw()
    {
        statusDrawable.Bars = ViewModel.StatusBars;
        categoryDrawable.Bars = ViewModel.CategoryBars;
        statusChart.Invalidate();
        categoryChart.Invalidate();
    }

    void Select(GraphicsView chart, BarChartDrawable drawable, TouchEventArgs args)
    {
        if (!args.IsInsideBounds || args.Touches.Length == 0)
            return;
        var bar = drawable.BarAt(args.Touches[0]);
        statusDrawable.Selected = null;
        categoryDrawable.Selected = null;
        drawable.Selected = bar;
        ViewModel.SelectBar(bar);
        statusChart.Invalidate();
        categoryChart.Invalidate();
    }
}
