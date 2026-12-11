using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Relay.ViewModels;

namespace Relay.Maui.Views;

public partial class ReportsPage : ContentPage
{
    readonly BarChartDrawable statusDrawable = new();
    readonly BarChartDrawable categoryDrawable = new();

    public ReportsPage(ReportsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        BindingContext = viewModel;
        StatusChart.Drawable = statusDrawable;
        CategoryChart.Drawable = categoryDrawable;
        // A tap on a bar shows its number below the chart.
        StatusChart.EndInteraction += (_, args) => Select(statusDrawable, args);
        CategoryChart.EndInteraction += (_, args) => Select(categoryDrawable, args);
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is "" or null or nameof(ReportsViewModel.StatusBars) or nameof(ReportsViewModel.CategoryBars))
                Redraw();
        };
        if (Application.Current is { } app)
            app.RequestedThemeChanged += (_, _) => Redraw();
        Redraw();
    }

    public ReportsViewModel ViewModel { get; }

    void Redraw()
    {
        statusDrawable.Bars = ViewModel.StatusBars;
        categoryDrawable.Bars = ViewModel.CategoryBars;
        StatusChart.Invalidate();
        CategoryChart.Invalidate();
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
        if (sender is VisualElement card)
            VisualStateManager.GoToState(card, "DragOver");
    }

    void OnAgentDragLeave(object? sender, DragEventArgs args)
    {
        if (sender is VisualElement card)
            VisualStateManager.GoToState(card, "Normal");
    }

    async void OnAgentDrop(object? sender, DropEventArgs args)
    {
        if (sender is not Border { BindingContext: AgentLoad agent } card)
            return;
        VisualStateManager.GoToState(card, "Normal");
        args.Handled = true;
        int? number = args.Data.Properties.TryGetValue("number", out var value) && value is int dragged ? dragged : null;
        if (number is null && int.TryParse((await args.Data.GetTextAsync())?.TrimStart('#'), out var typed))
            number = typed;
        if (number is { } ticket)
            ViewModel.AssignTo(ticket, agent.Id);
    }

    void Select(BarChartDrawable drawable, TouchEventArgs args)
    {
        if (!args.IsInsideBounds || args.Touches.Length == 0)
            return;
        var bar = drawable.BarAt(args.Touches[0]);
        statusDrawable.Selected = null;
        categoryDrawable.Selected = null;
        drawable.Selected = bar;
        ViewModel.SelectBar(bar);
        StatusChart.Invalidate();
        CategoryChart.Invalidate();
    }
}
