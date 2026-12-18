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
    readonly CardPanel list;
    readonly Action<int, int> commit;
    readonly DispatcherTimer edgeScroll = new() { Interval = TimeSpan.FromMilliseconds(30) };
    UsageCard? selected;
    int from, destination;
    Point start, pointer;
    Brush? originalBorder;
    bool moving;

    public CardDrag(ScrollViewer viewport, CardPanel list, Action<int, int> commit)
    {
        this.viewport = viewport;
        this.list = list;
        this.commit = commit;
        viewport.MouseMove += (_, e) =>
        {
            if (selected == null) return;
            if (e.LeftButton != MouseButtonState.Pressed) { Cancel(); return; }
            Move(e.GetPosition(viewport));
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
            var offset = pointer.Y < 30 ? -10 : pointer.Y > viewport.ActualHeight - 30 ? 10 : 0;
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
            Begin(card, e.GetPosition(viewport));
            e.Handled = true;
        };
        card.PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            int step = e.Key switch
            {
                Key.Up => list.Compact ? -CardPanel.Columns : -1,
                Key.Down => list.Compact ? CardPanel.Columns : 1,
                Key.Left when list.Compact => -1,
                Key.Right when list.Compact => 1,
                _ => 0
            };
            if (step == 0) return;
            int index = list.Children.IndexOf(card);
            int next = Math.Clamp(index + step, 0, list.Children.Count - 1);
            var focus = Keyboard.FocusedElement;
            commit(index, next);
            card.BringIntoView();
            if (focus != null) Keyboard.Focus(focus);
            e.Handled = true;
        };
    }

    internal void Begin(UsageCard card, Point point)
    {
        selected = card;
        from = destination = list.Children.IndexOf(card);
        start = new Point(point.X, point.Y + viewport.VerticalOffset);
    }

    internal void Move(Point point)
    {
        if (selected == null) return;
        pointer = point;
        var dx = list.Compact ? point.X - start.X : 0;
        var delta = point.Y + viewport.VerticalOffset - start.Y;
        if (!moving)
        {
            if (Math.Abs(delta) < SystemParameters.MinimumVerticalDragDistance &&
                Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance) return;
            moving = true;
            viewport.Cursor = list.Compact ? Cursors.SizeAll : Cursors.SizeNS;
            Panel.SetZIndex(selected, 1);
            originalBorder = selected.BorderBrush;
            selected.BorderBrush = Color(Blue);
            selected.Opacity = .9;
            edgeScroll.Start();
        }
        Rect slot = LayoutInformation.GetLayoutSlot(selected);
        delta = Math.Clamp(delta, -slot.Top, Math.Max(0, list.ActualHeight - slot.Bottom));
        if (list.Compact)
        {
            dx = Math.Clamp(dx, -slot.Left, Math.Max(0, list.ActualWidth - slot.Right));
            selected.RenderTransform = new TranslateTransform(dx, delta);
            var first = LayoutInformation.GetLayoutSlot((FrameworkElement)list.Children[0]);
            var column = Math.Clamp((int)Math.Round((slot.Left + dx - first.Left) / slot.Width), 0, CardPanel.Columns - 1);
            var row = (int)Math.Round((slot.Top + delta) / slot.Height);
            destination = Math.Clamp(row * CardPanel.Columns + column, 0, list.Children.Count - 1);
            for (int i = 0; i < list.Children.Count; i++)
            {
                if (i == from) continue;
                int target = i > from && i <= destination ? i - 1 :
                    i < from && i >= destination ? i + 1 : i;
                Point Position(int index) =>
                    LayoutInformation.GetLayoutSlot((FrameworkElement)list.Children[index]).Location;
                var shift = Position(target) - Position(i);
                list.Children[i].RenderTransform = new TranslateTransform(shift.X, shift.Y);
            }
            return;
        }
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
            selected.BorderBrush = originalBorder;
            selected.Opacity = 1;
            viewport.ClearValue(FrameworkElement.CursorProperty);
        }
        selected = null;
        moving = false;
        if (viewport.IsMouseCaptured) viewport.ReleaseMouseCapture();
    }
}
