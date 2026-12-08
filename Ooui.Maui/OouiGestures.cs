using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using MauiView = Microsoft.Maui.Controls.View;

namespace Ooui.Maui;

/// <summary>
/// Turns browser events into MAUI gestures. A <see cref="TapGestureRecognizer"/> listens to <c>click</c> (or
/// <c>dblclick</c> with two taps, <c>contextmenu</c> for the secondary button) and calls its public
/// <c>SendTapped</c>, so its command and <c>Tapped</c> event run as on other platforms. A tappable element that
/// is not a button or input becomes keyboard reachable: <c>role="button"</c>, <c>tabindex="0"</c>, and Enter
/// or Space taps it. A <see cref="PointerGestureRecognizer"/> follows enter, exit, press and release, and moves
/// when it has a <c>PointerMovedCommand</c>.
/// </summary>
internal static class OouiGestures
{
    sealed class Attachment
    {
        public required Element Element;
        public required MauiView View;
        public readonly List<(string Event, TargetEventHandler Handler)> Listeners = [];
        public bool MadeInteractive;
        public NotifyCollectionChangedEventHandler? OnChanged;
    }

    static readonly ConditionalWeakTable<Element, Attachment> attachments = new();

    public static void Attach(Element element, MauiView view)
    {
        Detach(element);
        var attachment = new Attachment { Element = element, View = view };
        attachments.AddOrUpdate(element, attachment);
        if (view.GestureRecognizers is INotifyCollectionChanged changes)
        {
            attachment.OnChanged = (_, _) => Apply(attachment);
            changes.CollectionChanged += attachment.OnChanged;
        }
        Apply(attachment);
    }

    public static void Detach(Element element)
    {
        if (!attachments.TryGetValue(element, out var attachment))
            return;
        Clear(attachment);
        if (attachment.OnChanged is not null && attachment.View.GestureRecognizers is INotifyCollectionChanged changes)
            changes.CollectionChanged -= attachment.OnChanged;
        attachments.Remove(element);
    }

    static void Clear(Attachment attachment)
    {
        foreach (var (name, handler) in attachment.Listeners)
            attachment.Element.RemoveEventListener(name, handler);
        attachment.Listeners.Clear();
        if (attachment.MadeInteractive)
        {
            attachment.Element.RemoveAttribute("role");
            attachment.Element.RemoveAttribute("tabindex");
            attachment.Element.Style["cursor"] = null;
            attachment.MadeInteractive = false;
        }
    }

    static void Apply(Attachment attachment)
    {
        Clear(attachment);
        var element = attachment.Element;
        var view = attachment.View;
        var taps = view.GestureRecognizers.OfType<TapGestureRecognizer>().ToList();

        foreach (var tap in taps)
        {
            var name = tap.NumberOfTapsRequired == 2 ? "dblclick"
                : tap.Buttons == ButtonsMask.Secondary ? "contextmenu"
                : "click";
            Listen(attachment, name, (_, args) => tap.SendTapped(view, _ => new Point(args.OffsetX, args.OffsetY)));
        }

        var primaryTaps = taps.Where(tap => tap.NumberOfTapsRequired == 1 && tap.Buttons.HasFlag(ButtonsMask.Primary)).ToList();
        if (primaryTaps.Count > 0 && element is not FormControl && element is not Anchor)
        {
            if (element.GetAttribute("role") is null)
            {
                element.SetAttribute("role", "button");
                element.SetAttribute("tabindex", "0");
                attachment.MadeInteractive = true;
            }
            element.Style["cursor"] = "pointer";
            Listen(attachment, "keydown", (_, args) =>
            {
                if (args.Value is "Enter" or " ")
                    foreach (var tap in primaryTaps)
                        tap.SendTapped(view);
            });
        }

        foreach (var pointer in view.GestureRecognizers.OfType<PointerGestureRecognizer>())
        {
            Listen(attachment, "mouseenter", (_, args) => pointer.SendPointerEntered(view, _ => new Point(args.OffsetX, args.OffsetY)));
            Listen(attachment, "mouseleave", (_, args) => pointer.SendPointerExited(view, _ => new Point(args.OffsetX, args.OffsetY)));
            Listen(attachment, "mousedown", (_, args) => pointer.SendPointerPressed(view, _ => new Point(args.OffsetX, args.OffsetY)));
            Listen(attachment, "mouseup", (_, args) => pointer.SendPointerReleased(view, _ => new Point(args.OffsetX, args.OffsetY)));
            // Every move is a message to the app, so moves are only sent to recognizers that ask for them.
            if (pointer.PointerMovedCommand is not null)
                Listen(attachment, "mousemove", (_, args) => pointer.SendPointerMoved(view, _ => new Point(args.OffsetX, args.OffsetY)));
        }
    }

    static void Listen(Attachment attachment, string name, TargetEventHandler handler)
    {
        attachment.Element.AddEventListener(name, handler);
        attachment.Listeners.Add((name, handler));
    }
}
