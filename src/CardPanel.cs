using System.Windows;
using System.Windows.Controls;

namespace TokenMonitor;

// The scroll viewer constrains width and measures with unlimited height.
// Each grid cell includes the same margin on all sides, keeping tiles square.
sealed class CardPanel : Panel
{
    public static int ColumnsFor(int count) => count == 4 ? 2 : Math.Clamp(count, 1, 3);
    public int Columns => ColumnsFor(InternalChildren.Count);
    public bool Compact { get; private set; }
    bool Tiled => Compact && InternalChildren.Count > 0 && InternalChildren[0] is UsageCard;

    public void SetView(bool compact)
    {
        Compact = compact;
        Margin = compact ? new Thickness(8, 0, 8, 8) : new Thickness(13, 3, 13, 12);
        foreach (var card in Children.OfType<UsageCard>()) card.SetCompact(compact);
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsFinite(available.Width) ? available.Width : 360;
        if (Tiled)
        {
            var side = Math.Min(122, Math.Floor(width / Columns));
            foreach (UIElement child in InternalChildren) child.Measure(new Size(Columns == 1 ? width : side, side));
            return new Size(width, side * Math.Ceiling(InternalChildren.Count / (double)Columns));
        }
        double height = 0;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(width, double.PositiveInfinity));
            height += child.DesiredSize.Height;
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        if (Tiled)
        {
            if (Columns == 1)
            {
                InternalChildren[0].Arrange(new Rect(0, 0, size.Width, Math.Min(122, size.Width)));
                return size;
            }
            var side = Math.Floor(size.Width / Columns);
            var left = (size.Width - side * Math.Min(Columns, InternalChildren.Count)) / 2;
            for (int i = 0; i < InternalChildren.Count; i++)
                InternalChildren[i].Arrange(new Rect(left + i % Columns * side, i / Columns * side, side, side));
        }
        else
        {
            double y = 0;
            foreach (UIElement child in InternalChildren)
            {
                child.Arrange(new Rect(0, y, size.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height;
            }
        }
        return size;
    }
}
