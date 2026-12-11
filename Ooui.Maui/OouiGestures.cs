using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Dispatching;
using MauiView = Microsoft.Maui.Controls.View;

namespace Ooui.Maui;

/// <summary>
/// Turns browser events into MAUI gestures. A <see cref="TapGestureRecognizer"/> listens to <c>click</c> (or
/// <c>dblclick</c> with two taps, <c>contextmenu</c> for the secondary button) and calls its public
/// <c>SendTapped</c>, so its command and <c>Tapped</c> event run as on other platforms. A tappable element that
/// is not a button or input becomes keyboard reachable: <c>role="button"</c>, <c>tabindex="0"</c>, and Enter
/// or Space taps it. A <see cref="PointerGestureRecognizer"/> follows enter, exit, press and release, and moves
/// when it has a <c>PointerMovedCommand</c>.
/// <para>
/// Pan, pinch, swipe and long press follow the pointer events of touch, pen and mouse: a pan starts once the
/// pointer has moved a few pixels and reports the total distance; a pinch needs two fingers (or the trackpad's
/// pinch, which browsers send as a wheel with Ctrl) and reports the scale step and its center relative to the
/// view; a swipe is decided by MAUI's threshold when the pointer is lifted; a long press fires after its
/// <c>MinimumPressDuration</c> unless the pointer moved further than its <c>AllowableMovement</c>. While one of
/// them runs, the view keeps the pointer even outside itself, and the browser does not scroll in the directions
/// the gesture uses. Drag and drop uses the browser's drag and drop: a view with a
/// <see cref="DragGestureRecognizer"/> can be dragged, one with a <see cref="DropGestureRecognizer"/> accepts drops,
/// and MAUI's <see cref="DataPackage"/> travels with the drag inside the app (text dropped from elsewhere arrives
/// as its <c>Text</c>).
/// </para>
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
        public readonly List<string> Attributes = [];
        public string? TouchAction;
        // Pointers that are down: where they started and where they are now, in window coordinates.
        public readonly Dictionary<int, (double StartX, double StartY, double X, double Y)> Pointers = [];
        public bool Panning;
        public int PanId;
        public bool Pinching;
        public double PinchDistance;
        public bool WheelPinching;
        public IDispatcherTimer? WheelPinchEnd;
        public readonly List<IDispatcherTimer> LongPressTimers = [];
        public double Left, Top, Width, Height;
    }

    static int nextPanId;

    /// <summary>The drag in progress in a session, with the data MAUI's drag source put in its package.</summary>
    sealed class DragState
    {
        public required DataPackage Data;
        public required DragGestureRecognizer Source;
    }

    static readonly ConditionalWeakTable<OouiMauiSession, DragState> drags = new();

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
        foreach (var name in attachment.Attributes)
            attachment.Element.RemoveAttribute(name);
        attachment.Attributes.Clear();
        if (attachment.TouchAction is not null)
        {
            attachment.Element.Style["touch-action"] = null;
            attachment.TouchAction = null;
        }
        CancelLongPress(attachment);
        attachment.WheelPinchEnd?.Stop();
        attachment.Pointers.Clear();
        attachment.Panning = attachment.Pinching = attachment.WheelPinching = false;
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

        ApplyMotion(attachment);
        ApplyDragAndDrop(attachment);
    }

    static void SetAttribute(Attachment attachment, string name, string value)
    {
        attachment.Element.SetAttribute(name, value);
        attachment.Attributes.Add(name);
    }

    static void ApplyMotion(Attachment attachment)
    {
        var view = attachment.View;
        var pans = view.GestureRecognizers.OfType<PanGestureRecognizer>().ToList();
        var pinches = view.GestureRecognizers.OfType<PinchGestureRecognizer>().ToList();
        var swipes = view.GestureRecognizers.OfType<SwipeGestureRecognizer>().ToList();
        var longPresses = view.GestureRecognizers.OfType<LongPressGestureRecognizer>().ToList();
        if (pans.Count + pinches.Count + swipes.Count + longPresses.Count == 0)
            return;

        if (pans.Count + pinches.Count + swipes.Count > 0)
            SetAttribute(attachment, "data-ooui-capture", "true");
        if (pinches.Count > 0)
            SetAttribute(attachment, "data-ooui-pinch", "true");

        // The browser keeps the directions the gestures leave free for scrolling.
        var horizontal = pans.Count > 0 || swipes.Any(swipe => swipe.Direction.HasFlag(SwipeDirection.Left) || swipe.Direction.HasFlag(SwipeDirection.Right));
        var vertical = pans.Count > 0 || swipes.Any(swipe => swipe.Direction.HasFlag(SwipeDirection.Up) || swipe.Direction.HasFlag(SwipeDirection.Down));
        var touchAction = (horizontal, vertical) switch
        {
            (true, true) => "none",
            (true, false) => "pan-y",
            (false, true) => "pan-x",
            _ => pinches.Count > 0 ? "pan-x pan-y" : null,
        };
        if (touchAction is not null)
        {
            attachment.Element.Style["touch-action"] = touchAction;
            attachment.TouchAction = touchAction;
        }

        Listen(attachment, "pointerdown", (_, args) => OnPointerDown(attachment, args, pinches, longPresses));
        Listen(attachment, "pointermove", (_, args) => OnPointerMove(attachment, args, pans, pinches, swipes, longPresses));
        Listen(attachment, "pointerup", (_, args) => OnPointerUp(attachment, args, pans, pinches, swipes, cancelled: false));
        Listen(attachment, "pointercancel", (_, args) => OnPointerUp(attachment, args, pans, pinches, swipes, cancelled: true));
        if (pinches.Count > 0)
            Listen(attachment, "wheel", (_, args) => OnWheel(attachment, args, pinches));
    }

    static void Remember(Attachment attachment, TargetEventArgs args)
    {
        if (args.Width > 0)
        {
            attachment.Left = args.Left;
            attachment.Top = args.Top;
            attachment.Width = args.Width;
            attachment.Height = args.Height;
        }
    }

    static Point Local(Attachment attachment, double x, double y) => new(x - attachment.Left, y - attachment.Top);

    static void OnPointerDown(Attachment attachment, TargetEventArgs args, List<PinchGestureRecognizer> pinches, List<LongPressGestureRecognizer> longPresses)
    {
        if (!attachment.View.IsEnabled)
            return;
        Remember(attachment, args);
        attachment.Pointers[args.PointerId] = (args.ClientX, args.ClientY, args.ClientX, args.ClientY);
        if (attachment.Pointers.Count == 2 && pinches.Count > 0)
        {
            var (center, distance) = PinchOf(attachment);
            attachment.Pinching = true;
            attachment.PinchDistance = distance;
            foreach (IPinchGestureController pinch in pinches)
                pinch.SendPinchStarted(attachment.View, Relative(attachment, center));
        }
        CancelLongPress(attachment);
        foreach (var longPress in longPresses.Where(longPress => longPress.NumberOfTouchesRequired == attachment.Pointers.Count))
            StartLongPress(attachment, longPress, Local(attachment, args.ClientX, args.ClientY));
    }

    static void OnPointerMove(Attachment attachment, TargetEventArgs args, List<PanGestureRecognizer> pans, List<PinchGestureRecognizer> pinches,
        List<SwipeGestureRecognizer> swipes, List<LongPressGestureRecognizer> longPresses)
    {
        if (!attachment.Pointers.TryGetValue(args.PointerId, out var pointer))
            return;
        attachment.Pointers[args.PointerId] = pointer = (pointer.StartX, pointer.StartY, args.ClientX, args.ClientY);
        var totalX = pointer.X - pointer.StartX;
        var totalY = pointer.Y - pointer.StartY;

        foreach (var longPress in longPresses)
            if (Math.Abs(totalX) > longPress.AllowableMovement || Math.Abs(totalY) > longPress.AllowableMovement)
            {
                CancelLongPress(attachment);
                break;
            }

        if (attachment.Pinching && attachment.Pointers.Count >= 2)
        {
            var (center, distance) = PinchOf(attachment);
            if (attachment.PinchDistance > 0 && distance > 0)
            {
                var scale = distance / attachment.PinchDistance;
                foreach (IPinchGestureController pinch in pinches)
                    pinch.SendPinch(attachment.View, scale, Relative(attachment, center));
            }
            attachment.PinchDistance = distance;
            return;
        }

        foreach (ISwipeGestureController swipe in swipes)
            swipe.SendSwipe(attachment.View, totalX, totalY);

        var panners = pans.Where(pan => pan.TouchPoints <= attachment.Pointers.Count).ToList();
        if (panners.Count == 0)
            return;
        if (!attachment.Panning)
        {
            if (Math.Abs(totalX) + Math.Abs(totalY) < 4)
                return;
            attachment.Panning = true;
            attachment.PanId = Interlocked.Increment(ref nextPanId);
            foreach (IPanGestureController pan in panners)
                pan.SendPanStarted(attachment.View, attachment.PanId);
        }
        foreach (IPanGestureController pan in panners)
            pan.SendPan(attachment.View, totalX, totalY, attachment.PanId);
    }

    static void OnPointerUp(Attachment attachment, TargetEventArgs args, List<PanGestureRecognizer> pans, List<PinchGestureRecognizer> pinches,
        List<SwipeGestureRecognizer> swipes, bool cancelled)
    {
        if (!attachment.Pointers.Remove(args.PointerId, out var pointer))
            return;
        CancelLongPress(attachment);
        if (attachment.Pinching && attachment.Pointers.Count < 2)
        {
            attachment.Pinching = false;
            foreach (IPinchGestureController pinch in pinches)
            {
                if (cancelled) pinch.SendPinchCanceled(attachment.View);
                else pinch.SendPinchEnded(attachment.View);
            }
        }
        if (attachment.Panning && attachment.Pointers.Count == 0)
        {
            attachment.Panning = false;
            foreach (IPanGestureController pan in pans)
            {
                if (cancelled) pan.SendPanCanceled(attachment.View, attachment.PanId);
                else pan.SendPanCompleted(attachment.View, attachment.PanId);
            }
        }
        if (!cancelled && attachment.Pointers.Count == 0)
        {
            foreach (var swipe in swipes)
            {
                ((ISwipeGestureController)swipe).SendSwipe(attachment.View, args.ClientX - pointer.StartX, args.ClientY - pointer.StartY);
                ((ISwipeGestureController)swipe).DetectSwipe(attachment.View, swipe.Direction);
            }
        }
    }

    // Trackpads pinch with wheel events that have Ctrl set; the pinch ends when they stop.
    static void OnWheel(Attachment attachment, TargetEventArgs args, List<PinchGestureRecognizer> pinches)
    {
        if (!args.CtrlKey || !attachment.View.IsEnabled)
            return;
        Remember(attachment, args);
        var center = Relative(attachment, new Point(args.ClientX, args.ClientY));
        if (!attachment.WheelPinching)
        {
            attachment.WheelPinching = true;
            foreach (IPinchGestureController pinch in pinches)
                pinch.SendPinchStarted(attachment.View, center);
        }
        var scale = Math.Exp(-args.DeltaY / 100);
        foreach (IPinchGestureController pinch in pinches)
            pinch.SendPinch(attachment.View, scale, center);
        if (attachment.WheelPinchEnd is null && attachment.View.Dispatcher is { } dispatcher)
        {
            var timer = dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(250);
            timer.IsRepeating = false;
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (!attachment.WheelPinching)
                    return;
                attachment.WheelPinching = false;
                foreach (IPinchGestureController pinch in pinches)
                    pinch.SendPinchEnded(attachment.View);
            };
            attachment.WheelPinchEnd = timer;
        }
        attachment.WheelPinchEnd?.Stop();
        attachment.WheelPinchEnd?.Start();
    }

    static (Point Center, double Distance) PinchOf(Attachment attachment)
    {
        var points = attachment.Pointers.Values.Take(2).ToArray();
        var center = new Point((points[0].X + points[1].X) / 2, (points[0].Y + points[1].Y) / 2);
        var distance = Math.Sqrt(Math.Pow(points[0].X - points[1].X, 2) + Math.Pow(points[0].Y - points[1].Y, 2));
        return (center, distance);
    }

    // MAUI gives the pinch center relative to the view's size: (0, 0) top left, (1, 1) bottom right.
    static Point Relative(Attachment attachment, Point window) => attachment.Width > 0 && attachment.Height > 0
        ? new Point((window.X - attachment.Left) / attachment.Width, (window.Y - attachment.Top) / attachment.Height)
        : new Point(0.5, 0.5);

    static void StartLongPress(Attachment attachment, LongPressGestureRecognizer longPress, Point position)
    {
        if (attachment.View.Dispatcher is not { } dispatcher)
            return;
        var view = attachment.View;
        longPress.SendLongPressing(view, GestureStatus.Started, _ => position);
        var timer = dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(Math.Max(0, longPress.MinimumPressDuration));
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!attachment.LongPressTimers.Remove(timer))
                return;
            longPress.SendLongPressed(view, _ => position);
            longPress.SendLongPressing(view, GestureStatus.Completed, _ => position);
        };
        attachment.LongPressTimers.Add(timer);
        timer.Start();
    }

    static void CancelLongPress(Attachment attachment)
    {
        if (attachment.LongPressTimers.Count == 0)
            return;
        foreach (var timer in attachment.LongPressTimers)
            timer.Stop();
        attachment.LongPressTimers.Clear();
        foreach (var longPress in attachment.View.GestureRecognizers.OfType<LongPressGestureRecognizer>())
            if (longPress.State is GestureStatus.Started or GestureStatus.Running)
                longPress.SendLongPressing(attachment.View, GestureStatus.Canceled);
    }

    static void ApplyDragAndDrop(Attachment attachment)
    {
        var view = attachment.View;
        var sources = view.GestureRecognizers.OfType<DragGestureRecognizer>().Where(drag => drag.CanDrag).ToList();
        var targets = view.GestureRecognizers.OfType<DropGestureRecognizer>().Where(drop => drop.AllowDrop).ToList();
        if (sources.Count > 0)
        {
            SetAttribute(attachment, "draggable", "true");
            Listen(attachment, "dragstart", (_, args) =>
            {
                if (OouiMenus.SessionOf(view, attachment.Element) is not { } session)
                    return;
                foreach (var source in sources)
                {
                    var started = source.SendDragStarting(view, _ => new Point(args.OffsetX, args.OffsetY));
#pragma warning disable CS0618 // Cancel is obsolete in favour of Handled for platform drags; a browser drag can only be ignored.
                    if (!started.Cancel)
#pragma warning restore CS0618
                        drags.AddOrUpdate(session, new DragState { Data = started.Data, Source = source });
                }
            });
            Listen(attachment, "dragend", (_, _) =>
            {
                if (OouiMenus.SessionOf(view, attachment.Element) is { } session && drags.TryGetValue(session, out var drag))
                {
                    drags.Remove(session);
                    drag.Source.SendDropCompleted(new DropCompletedEventArgs());
                }
            });
        }
        if (targets.Count > 0)
        {
            SetAttribute(attachment, "data-ooui-drop", "true");
            DataPackage Package(TargetEventArgs args)
            {
                if (OouiMenus.SessionOf(view, attachment.Element) is { } session && drags.TryGetValue(session, out var drag))
                    return drag.Data;
                // A drop from outside the app: its text is all the browser hands over.
                return new DataPackage { Text = args.GetString("text") ?? string.Empty };
            }
            Listen(attachment, "dragover", (_, args) =>
            {
                foreach (var target in targets)
                    target.SendDragOver(new DragEventArgs(Package(args)));
            });
            Listen(attachment, "dragleave", (_, args) =>
            {
                foreach (var target in targets)
                    target.SendDragLeave(new DragEventArgs(Package(args)));
            });
            Listen(attachment, "drop", (_, args) =>
            {
                var package = Package(args);
                foreach (var target in targets)
                    _ = target.SendDrop(new DropEventArgs(package.View));
            });
        }
    }

    static void Listen(Attachment attachment, string name, TargetEventHandler handler)
    {
        attachment.Element.AddEventListener(name, handler);
        attachment.Listeners.Add((name, handler));
    }
}
