using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static TokenMonitor.UI;

namespace TokenMonitor;

// Preview the move with transforms so live readings and provider sessions
// stay attached to their cards. Only a completed drop changes saved order.
sealed class CardDrag
{
    readonly ScrollViewer viewport;
    readonly StackPanel list;
    readonly Action<int, int> commit;
    readonly DispatcherTimer edgeScroll = new() { Interval = TimeSpan.FromMilliseconds(30) };
    UsageCard? selected;
    int from, destination;
    double start, pointer;
    bool moving;

    public CardDrag(ScrollViewer viewport, StackPanel list, Action<int, int> commit)
    {
        this.viewport = viewport;
        this.list = list;
        this.commit = commit;
        viewport.MouseMove += (_, e) =>
        {
            if (selected == null) return;
            if (e.LeftButton != MouseButtonState.Pressed) { Cancel(); return; }
            Move(e.GetPosition(viewport).Y);
        };
        viewport.MouseLeftButtonUp += (_, e) =>
        {
            if (selected == null) return;
            var point = e.GetPosition(viewport);
            if (new Rect(viewport.RenderSize).Contains(point)) Drop();
            else Cancel();
            e.Handled = true;
        };
        viewport.LostMouseCapture += (_, _) => { if (!viewport.IsMouseCaptured) Cancel(); };
        edgeScroll.Tick += (_, _) =>
        {
            if (!moving || viewport.ScrollableHeight <= 0) return;
            var offset = pointer < 30 ? -10 : pointer > viewport.ActualHeight - 30 ? 10 : 0;
            if (offset == 0) return;
            viewport.ScrollToVerticalOffset(viewport.VerticalOffset + offset);
            viewport.UpdateLayout();
            Move(pointer);
        };
    }

    public void Attach(UsageCard card)
    {
        card.Cursor = Cursors.SizeNS;
        // Buttons handle the mouse press first. Only the card surface starts a drag.
        card.MouseLeftButtonDown += (_, e) =>
        {
            if (list.Children.Count < 2 || !viewport.CaptureMouse()) return;
            Begin(card, e.GetPosition(viewport).Y);
            e.Handled = true;
        };
        card.PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control || e.Key is not (Key.Up or Key.Down)) return;
            int index = list.Children.IndexOf(card);
            int next = Math.Clamp(index + (e.Key == Key.Up ? -1 : 1), 0, list.Children.Count - 1);
            var focus = Keyboard.FocusedElement;
            commit(index, next);
            card.BringIntoView();
            if (focus != null) Keyboard.Focus(focus);
            e.Handled = true;
        };
    }

    internal void Begin(UsageCard card, double y)
    {
        selected = card;
        from = destination = list.Children.IndexOf(card);
        start = y + viewport.VerticalOffset;
    }

    internal void Move(double y)
    {
        if (selected == null) return;
        pointer = y;
        var delta = y + viewport.VerticalOffset - start;
        if (!moving)
        {
            if (Math.Abs(delta) < SystemParameters.MinimumVerticalDragDistance) return;
            moving = true;
            viewport.Cursor = Cursors.SizeNS;
            Panel.SetZIndex(selected, 1);
            selected.BorderBrush = Color(Blue);
            selected.Opacity = .9;
            edgeScroll.Start();
        }
        Rect slot = LayoutInformation.GetLayoutSlot(selected);
        delta = Math.Clamp(delta, -slot.Top, Math.Max(0, list.ActualHeight - slot.Bottom));
        selected.RenderTransform = new TranslateTransform(0, delta);
        var center = slot.Top + slot.Height / 2 + delta;
        destination = 0;
        foreach (UsageCard other in list.Children)
        {
            if (other == selected) continue;
            var bounds = LayoutInformation.GetLayoutSlot(other);
            if (center > bounds.Top + bounds.Height / 2) destination++;
        }
        for (int i = 0; i < list.Children.Count; i++)
        {
            if (i == from) continue;
            double shift = i > from && i <= destination ? -slot.Height :
                i < from && i >= destination ? slot.Height : 0;
            list.Children[i].RenderTransform = shift == 0 ? Transform.Identity : new TranslateTransform(0, shift);
        }
    }

    internal void Drop()
    {
        bool changed = moving && destination != from;
        Cancel();
        if (changed) commit(from, destination);
    }

    public void Cancel()
    {
        if (selected == null) return;
        edgeScroll.Stop();
        if (moving)
        {
            foreach (UIElement child in list.Children) child.RenderTransform = Transform.Identity;
            Panel.SetZIndex(selected, 0);
            selected.BorderBrush = Color("#DEE5EF");
            selected.Opacity = 1;
            viewport.ClearValue(FrameworkElement.CursorProperty);
        }
        selected = null;
        moving = false;
        if (viewport.IsMouseCaptured) viewport.ReleaseMouseCapture();
    }
}
