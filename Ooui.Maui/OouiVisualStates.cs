using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using MauiVisualElement = Microsoft.Maui.Controls.VisualElement;

namespace Ooui.Maui;

/// <summary>
/// Feeds browser pointer and focus events into MAUI's <see cref="VisualStateManager"/>, so the
/// <c>PointerOver</c>, <c>Focused</c> and <c>Unfocused</c> states of a style work in the browser the way they
/// do on Windows and macOS. Listeners are only attached to views whose visual state groups contain one of
/// those states: every listener is a browser round trip per event.
/// </summary>
internal static class OouiVisualStates
{
    public const string PointerOver = "PointerOver";
    public const string Normal = "Normal";
    public const string Focused = "Focused";
    public const string Unfocused = "Unfocused";

    sealed class Tracker
    {
        public MauiVisualElement? View;
        public bool IsPointerOver;
        public TargetEventHandler? Enter;
        public TargetEventHandler? Leave;
        public TargetEventHandler? Focus;
        public TargetEventHandler? Blur;
    }

    static readonly ConditionalWeakTable<Element, Tracker> trackers = new();

    /// <summary>Attaches or removes the browser listeners a view's visual state groups need.</summary>
    public static void Update(Element element, MauiVisualElement view)
    {
        var hasPointerOver = HasState(view, PointerOver);
        var hasFocus = HasState(view, Focused) || HasState(view, Unfocused);
        if (!hasPointerOver && !hasFocus && !trackers.TryGetValue(element, out _))
            return;

        var tracker = trackers.GetValue(element, static _ => new Tracker());
        tracker.View = view;

        if (hasPointerOver && tracker.Enter is null)
        {
            tracker.Enter = (_, _) => OnPointerEntered(tracker);
            tracker.Leave = (_, _) => OnPointerExited(tracker);
            element.AddEventListener("mouseenter", tracker.Enter);
            element.AddEventListener("mouseleave", tracker.Leave);
        }
        else if (!hasPointerOver && tracker.Enter is not null)
        {
            element.RemoveEventListener("mouseenter", tracker.Enter);
            element.RemoveEventListener("mouseleave", tracker.Leave!);
            tracker.Enter = tracker.Leave = null;
            tracker.IsPointerOver = false;
        }

        if (hasFocus && tracker.Focus is null)
        {
            tracker.Focus = (_, _) => SetFocused(tracker, true);
            tracker.Blur = (_, _) => SetFocused(tracker, false);
            element.AddEventListener("focus", tracker.Focus);
            element.AddEventListener("blur", tracker.Blur);
        }
        else if (!hasFocus && tracker.Focus is not null)
        {
            element.RemoveEventListener("focus", tracker.Focus);
            element.RemoveEventListener("blur", tracker.Blur!);
            tracker.Focus = tracker.Blur = null;
        }
    }

    /// <summary>
    /// Puts a view back into <c>PointerOver</c> if the pointer is still on it. MAUI's own state logic resets to
    /// <c>Normal</c> after a press, because it cannot see the browser pointer.
    /// </summary>
    public static void Refresh(Element element)
    {
        if (trackers.TryGetValue(element, out var tracker) && tracker.IsPointerOver && tracker.View is { IsEnabled: true } view)
            VisualStateManager.GoToState(view, PointerOver);
    }

    static void OnPointerEntered(Tracker tracker)
    {
        tracker.IsPointerOver = true;
        if (tracker.View is { IsEnabled: true } view)
            VisualStateManager.GoToState(view, PointerOver);
    }

    static void OnPointerExited(Tracker tracker)
    {
        tracker.IsPointerOver = false;
        if (tracker.View is not { IsEnabled: true } view)
            return;
        VisualStateManager.GoToState(view, Normal);
        if (view.IsFocused)
            VisualStateManager.GoToState(view, Focused);
    }

    static void SetFocused(Tracker tracker, bool focused)
    {
        // IView.IsFocused raises Focused/Unfocused and lets MAUI pick the Focused or Unfocused state.
        if (tracker.View is IView view && view.IsFocused != focused)
            view.IsFocused = focused;
    }

    static bool HasState(MauiVisualElement view, string name)
    {
        if (!view.IsSet(VisualStateManager.VisualStateGroupsProperty))
            return false;
        foreach (var group in VisualStateManager.GetVisualStateGroups(view))
            foreach (var state in group.States)
                if (state.Name == name)
                    return true;
        return false;
    }
}
