using System.ComponentModel;
using Microsoft.Maui;
using Microsoft.Maui.Controls;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Renders an <see cref="IndicatorView"/> as a row of dots (or squares), one per item, the current one in
/// <see cref="IndicatorView.SelectedIndicatorColor"/>. Each dot is a button that selects its item; linked to a
/// <see cref="CarouselView"/> (<c>CarouselView.IndicatorView</c>) it moves the carousel. An
/// <see cref="IndicatorView.IndicatorTemplate"/> replaces the dots with the templated views.
/// </summary>
public class IndicatorViewHandler : OouiViewHandler<IIndicatorView, Div>
{
    public static readonly IPropertyMapper<IIndicatorView, IndicatorViewHandler> Mapper =
        new PropertyMapper<IIndicatorView, IndicatorViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IIndicatorView.Count)] = MapIndicators,
            [nameof(IIndicatorView.Position)] = MapIndicators,
            [nameof(IIndicatorView.HideSingle)] = MapIndicators,
            [nameof(IIndicatorView.MaximumVisible)] = MapIndicators,
            [nameof(IIndicatorView.IndicatorSize)] = MapIndicators,
            [nameof(IIndicatorView.IndicatorColor)] = MapIndicators,
            [nameof(IIndicatorView.SelectedIndicatorColor)] = MapIndicators,
            [nameof(IIndicatorView.IndicatorsShape)] = MapIndicators,
            [nameof(ITemplatedIndicatorView.IndicatorsLayoutOverride)] = MapIndicators,
        };

    public const string ClassName = "ooui-indicators";
    public const string DotClassName = "ooui-indicator";

    public IndicatorViewHandler() : base(Mapper) { }

    protected override Div CreatePlatformView()
    {
        var row = new Div { ClassName = ClassName };
        row.SetAttribute("role", "tablist");
        row.SetAttribute("aria-label", "Slides");
        return row;
    }

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        if (VirtualView is IndicatorView view)
            view.PropertyChanged += OnPropertyChanged;
        Render();
    }

    protected override void DisconnectHandler(Div platformView)
    {
        if (VirtualView is IndicatorView view)
            view.PropertyChanged -= OnPropertyChanged;
        base.DisconnectHandler(platformView);
    }

    // Count and Position also arrive as plain property changes on the control (the carousel binds them).
    void OnPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(IndicatorView.Count) or nameof(IndicatorView.Position) or nameof(IndicatorView.IndicatorTemplate))
            Render();
    }

    public static void MapIndicators(IndicatorViewHandler handler, IIndicatorView view) => handler.Render();

    public override void PlatformArrange(Microsoft.Maui.Graphics.Rect frame) { }

    void Render()
    {
        if (PlatformView is null || VirtualView is null)
            return;
        foreach (var child in PlatformView.Children.ToArray())
            PlatformView.RemoveChild(child);

        var count = VirtualView.Count;
        OouiStyle.SetVisible(PlatformView, VirtualView.Visibility == Visibility.Visible && !(VirtualView.HideSingle && count <= 1));

        if (VirtualView is ITemplatedIndicatorView { IndicatorsLayoutOverride: { } layout } && MauiContext is { } context)
        {
            PlatformView.AppendChild(layout.ToOouiElement(context));
            return;
        }

        var visible = Math.Min(count, Math.Max(0, VirtualView.MaximumVisible));
        var size = VirtualView.IndicatorSize > 0 ? VirtualView.IndicatorSize : 6;
        var square = VirtualView.IndicatorsShape is Microsoft.Maui.Controls.Shapes.Rectangle;
        var color = OouiStyle.ToCss(VirtualView.IndicatorColor) ?? "#d3d3d3";
        var selected = OouiStyle.ToCss(VirtualView.SelectedIndicatorColor) ?? "#000000";
        for (var i = 0; i < visible; i++)
        {
            var index = i;
            var current = i == VirtualView.Position;
            var dot = new Button { Type = ButtonType.Button, ClassName = DotClassName };
            dot.SetAttribute("role", "tab");
            dot.SetAttribute("aria-label", $"Slide {i + 1} of {count}");
            dot.SetAttribute("aria-selected", current ? "true" : "false");
            dot.Style["width"] = $"{Css(size)}px";
            dot.Style["height"] = $"{Css(size)}px";
            dot.Style["border-radius"] = square ? "1px" : "50%";
            dot.Style["background-color"] = current ? selected : color;
            dot.Click += (_, _) => Select(index);
            PlatformView.AppendChild(dot);
        }
    }

    void Select(int index)
    {
        if (VirtualView is not null && index != VirtualView.Position)
            VirtualView.Position = index;
    }

    static string Css(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
