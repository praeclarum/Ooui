using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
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

    // Drag and drop on the workload board: the dragged chip carries its ticket number.
    void OnTicketDragStarting(object? sender, DragStartingEventArgs args)
    {
        if ((sender as BindableObject)?.BindingContext is not UnassignedTicket ticket)
            return;
        args.Data.Properties["number"] = ticket.Number;
        args.Data.Text = ticket.Key;
    }

    void OnAgentDragOver(object? sender, DragEventArgs args)
    {
        args.AcceptedOperation = DataPackageOperation.Copy;
        if (sender is Border card)
            card.Stroke = Accent();
    }

    void OnAgentDragLeave(object? sender, DragEventArgs args)
    {
        if (sender is Border card)
            card.ClearValue(Border.StrokeProperty);
    }

    async void OnAgentDrop(object? sender, DropEventArgs args)
    {
        if (sender is not Border { BindingContext: AgentLoad agent } card)
            return;
        card.ClearValue(Border.StrokeProperty);
        args.Handled = true;
        int? number = args.Data.Properties.TryGetValue("number", out var value) && value is int dragged ? dragged : null;
        if (number is null && int.TryParse((await args.Data.GetTextAsync())?.TrimStart('#'), out var typed))
            number = typed;
        if (number is { } ticket)
            ViewModel.AssignTo(ticket, agent.Id);
    }

    static Brush Accent()
    {
        var dark = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == Microsoft.Maui.ApplicationModel.AppTheme.Dark;
        var key = dark ? "AccentDark" : "AccentLight";
        return Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(key, out var color) == true && color is Color accent
            ? new SolidColorBrush(accent)
            : new SolidColorBrush(Colors.RoyalBlue);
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
