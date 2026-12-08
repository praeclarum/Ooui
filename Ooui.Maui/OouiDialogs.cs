using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Controls.Platform;

namespace Ooui.Maui;

/// <summary>
/// Shows <c>DisplayAlertAsync</c>, <c>DisplayActionSheetAsync</c> and <c>DisplayPromptAsync</c> as modal HTML dialogs
/// in the page's session. Escape cancels; an alert cannot be dismissed by clicking beside it, as on the other platforms.
/// The colors follow the app theme (<c>Application.RequestedTheme</c>).
/// </summary>
public sealed class OouiDialogs : IAlertManagerSubscription
{
    /// <summary>The color of the button that confirms (the accept button of an alert, OK of a prompt).</summary>
    public static string AccentColor { get; set; } = "#2563eb";

    public void OnAlertRequested(Page sender, AlertArguments arguments)
    {
        var buttons = new List<DialogButton>();
        if (!string.IsNullOrEmpty(arguments.Cancel))
            buttons.Add(new(arguments.Cancel, string.IsNullOrEmpty(arguments.Accept), false, () => arguments.SetResult(false)));
        if (!string.IsNullOrEmpty(arguments.Accept))
            buttons.Add(new(arguments.Accept, true, false, () => arguments.SetResult(true)));
        if (!Show(sender, arguments.Title, arguments.Message, null, buttons, vertical: false, () => arguments.SetResult(false)))
            arguments.SetResult(false);
    }

    public void OnActionSheetRequested(Page sender, ActionSheetArguments arguments)
    {
        var buttons = arguments.Buttons
            .Where(button => button is not null)
            .Select(button => new DialogButton(button, false, false, () => arguments.SetResult(button)))
            .ToList();
        if (!string.IsNullOrEmpty(arguments.Destruction))
            buttons.Add(new(arguments.Destruction, false, true, () => arguments.SetResult(arguments.Destruction)));
        if (!string.IsNullOrEmpty(arguments.Cancel))
            buttons.Add(new(arguments.Cancel, false, false, () => arguments.SetResult(arguments.Cancel)) { IsCancel = true });
        if (!Show(sender, arguments.Title, null, null, buttons, vertical: true, () => arguments.SetResult(arguments.Cancel)))
            arguments.SetResult(arguments.Cancel);
    }

    public void OnPromptRequested(Page sender, PromptArguments arguments)
    {
        var input = new TextInput { Value = arguments.InitialValue ?? string.Empty, Placeholder = arguments.Placeholder ?? string.Empty };
        if (arguments.MaxLength >= 0)
            input.SetAttribute("maxlength", arguments.MaxLength);
        StyleInput(input);
        var buttons = new List<DialogButton>
        {
            new(arguments.Cancel, false, false, () => arguments.SetResult(null!)),
            new(arguments.Accept, true, false, () => arguments.SetResult(input.Value)),
        };
        if (!Show(sender, arguments.Title, arguments.Message, input, buttons, vertical: false, () => arguments.SetResult(null!)))
            arguments.SetResult(null!);
    }

    public void OnPageBusy(Page sender, bool enabled) { }

    sealed record DialogButton(string Text, bool Primary, bool Destructive, Action Choose)
    {
        public bool IsCancel { get; init; }
    }

    static bool Show(Page sender, string? title, string? message, Element? field, IReadOnlyList<DialogButton> buttons, bool vertical, Action cancel)
    {
        if (sender.Window?.Handler?.PlatformView is not OouiMauiSession session)
            return false;

        var dark = Application.Current?.RequestedTheme == Microsoft.Maui.ApplicationModel.AppTheme.Dark;
        var overlay = new Div();
        overlay.Style["position"] = "fixed";
        overlay.Style["inset"] = "0";
        overlay.Style["z-index"] = "1000";
        overlay.Style.Display = "flex";
        overlay.Style["align-items"] = "center";
        overlay.Style["justify-content"] = "center";
        overlay.Style["padding"] = "16px";
        overlay.Style.BackgroundColor = "rgba(10, 14, 22, 0.5)";

        var panel = new Div();
        panel.SetAttribute("role", "alertdialog");
        panel.SetAttribute("aria-modal", "true");
        panel.Style["width"] = "min(440px, 100%)";
        panel.Style["padding"] = "22px";
        panel.Style["border-radius"] = "16px";
        panel.Style["box-shadow"] = "0 24px 64px rgba(0, 0, 0, 0.28)";
        panel.Style.BackgroundColor = dark ? "#1b2331" : "#ffffff";
        panel.Style.Color = dark ? "#e8ecf3" : "#141b2b";
        panel.Style.FontFamily = "inherit";
        overlay.AppendChild(panel);

        if (!string.IsNullOrEmpty(title))
        {
            var heading = new Span { Text = title };
            heading.Style.Display = "block";
            heading.Style.FontSize = 17;
            heading.Style.FontWeight = "700";
            heading.Style["line-height"] = "1.35";
            panel.AppendChild(heading);
            panel.SetAttribute("aria-labelledby", heading.Id);
        }
        if (!string.IsNullOrEmpty(message))
        {
            var text = new Span { Text = message };
            text.Style.Display = "block";
            text.Style["margin-top"] = "8px";
            text.Style["line-height"] = "1.5";
            text.Style["white-space"] = "pre-line";
            text.Style.FontSize = 14;
            text.Style.Color = dark ? "#9aa4b5" : "#586174";
            panel.AppendChild(text);
            panel.SetAttribute("aria-describedby", text.Id);
        }
        if (field is not null)
        {
            field.Style["margin-top"] = "16px";
            panel.AppendChild(field);
        }

        var row = new Div();
        row.Style.Display = "flex";
        row.Style["flex-direction"] = vertical ? "column" : "row";
        row.Style["justify-content"] = "flex-end";
        row.Style["gap"] = "8px";
        row.Style["margin-top"] = "20px";
        panel.AppendChild(row);

        var closed = false;
        void Close(Action choose)
        {
            if (closed)
                return;
            closed = true;
            if (session.Children.Contains(overlay))
                session.RemoveChild(overlay);
            choose();
        }

        Button? focus = null;
        foreach (var definition in buttons)
        {
            var button = new Button(definition.Text);
            button.SetAttribute("type", "button");
            StyleButton(button, definition, dark);
            button.Click += (_, _) => Close(definition.Choose);
            if (vertical && definition.IsCancel)
                button.Style["margin-top"] = "6px";
            row.AppendChild(button);
            if (definition.Primary || focus is null)
                focus = button;
        }

        overlay.AddEventListener("keydown", (_, args) =>
        {
            if (args.Value is "Escape")
                Close(cancel);
        });

        session.AppendChild(overlay);
        if (field is not null)
            field.Focus();
        else
            focus?.Focus();
        return true;
    }

    static void StyleButton(Button button, DialogButton definition, bool dark)
    {
        var style = button.Style;
        style.FontFamily = "inherit";
        style.FontSize = 14;
        style.FontWeight = "600";
        style["padding"] = "10px 16px";
        style["border-radius"] = "10px";
        style["cursor"] = "pointer";
        style["text-align"] = "center";
        if (definition.Primary)
        {
            style["border"] = "1px solid " + AccentColor;
            style.BackgroundColor = AccentColor;
            style.Color = "#ffffff";
        }
        else
        {
            style["border"] = dark ? "1px solid #263042" : "1px solid #e2e5eb";
            style.BackgroundColor = "transparent";
            style.Color = definition.Destructive ? (dark ? "#ff7b70" : "#c0362c") : "inherit";
        }
    }

    static void StyleInput(TextInput input)
    {
        input.Style["width"] = "100%";
        input.Style["padding"] = "10px 12px";
        input.Style["border-radius"] = "10px";
        input.Style["border"] = "1px solid #c9ced8";
        input.Style.FontFamily = "inherit";
        input.Style.FontSize = 14;
        input.Style["box-sizing"] = "border-box";
    }
}
