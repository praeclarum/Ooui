using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Handlers;

namespace Ooui.Maui.Handlers;

/// <summary>
/// A stepper is a pair of − and + buttons, as on Android, iOS and Windows, not a number field: the value is
/// shown by the app, usually in a bound label. A button is disabled when the next step would leave the range.
/// </summary>
public class StepperHandler : OouiViewHandler<IStepper, Div>, IStepperHandler
{
    public static readonly IPropertyMapper<IStepper, StepperHandler> Mapper =
        new PropertyMapper<IStepper, StepperHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IRange.Minimum)] = MapRange,
            [nameof(IRange.Maximum)] = MapRange,
            [nameof(IStepper.Interval)] = MapRange,
            [nameof(IRange.Value)] = MapRange,
            [nameof(IView.IsEnabled)] = MapRange,
        };

    public StepperHandler() : base(Mapper) { }

    IStepper IStepperHandler.VirtualView => VirtualView;
    object IStepperHandler.PlatformView => PlatformView;

    /// <summary>The button that lowers the value.</summary>
    public Button DecreaseButton { get; private set; } = null!;

    /// <summary>The button that raises the value.</summary>
    public Button IncreaseButton { get; private set; } = null!;

    protected override Div CreatePlatformView()
    {
        var group = new Div();
        group.SetAttribute("role", "group");
        OouiStyle.SetDisplay(group, "inline-flex");
        group.Style["align-items"] = "stretch";
        DecreaseButton = CreateButton("−", "Decrease", "999px 0 0 999px");
        IncreaseButton = CreateButton("+", "Increase", "0 999px 999px 0");
        IncreaseButton.Style["margin-left"] = "-1px";
        group.AppendChild(DecreaseButton);
        group.AppendChild(IncreaseButton);
        return group;
    }

    static Button CreateButton(string text, string label, string radius)
    {
        var button = new Button(text);
        button.SetAttribute("type", "button");
        button.SetAttribute("aria-label", label);
        var style = button.Style;
        style["min-width"] = "40px";
        style["height"] = "34px";
        style["padding"] = "0 12px";
        style["font"] = "inherit";
        style["font-size"] = "18px";
        style["line-height"] = "1";
        style["color"] = "inherit";
        style["background"] = "transparent";
        style["border"] = "1px solid color-mix(in srgb, currentColor 30%, transparent)";
        style["border-radius"] = radius;
        style["cursor"] = "pointer";
        return button;
    }

    protected override void ConnectHandler(Div platformView)
    {
        base.ConnectHandler(platformView);
        DecreaseButton.Click += OnDecrease;
        IncreaseButton.Click += OnIncrease;
    }

    protected override void DisconnectHandler(Div platformView)
    {
        DecreaseButton.Click -= OnDecrease;
        IncreaseButton.Click -= OnIncrease;
        base.DisconnectHandler(platformView);
    }

    void OnDecrease(object? sender, TargetEventArgs args) => Step(-1);
    void OnIncrease(object? sender, TargetEventArgs args) => Step(1);

    void Step(int direction)
    {
        if (VirtualView is not BindableObject bindable || !VirtualView.IsEnabled)
            return;
        var value = Math.Clamp(VirtualView.Value + direction * VirtualView.Interval, VirtualView.Minimum, VirtualView.Maximum);
        bindable.SetValue(Microsoft.Maui.Controls.Stepper.ValueProperty, value);
    }

    public static void MapRange(StepperHandler handler, IStepper stepper)
    {
        handler.PlatformView.SetAttribute("aria-valuenow", stepper.Value.ToString(CultureInfo.InvariantCulture));
        SetEnabled(handler.DecreaseButton, stepper.IsEnabled && stepper.Value > stepper.Minimum);
        SetEnabled(handler.IncreaseButton, stepper.IsEnabled && stepper.Value < stepper.Maximum);
    }

    static void SetEnabled(Button button, bool enabled)
    {
        button.IsDisabled = !enabled;
        button.Style.Opacity = enabled ? null : 0.4;
        button.Style["cursor"] = enabled ? "pointer" : "default";
    }
}
