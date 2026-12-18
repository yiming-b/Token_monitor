using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TokenMonitor;

static class UI
{
    public const string Ink = "#192A42", Muted = "#566A82", Navy = "#15263C",
        Blue = "#2457A6", Green = "#10816F", White = "#FFFFFF", Alert = "#AC481D";
    public static SolidColorBrush Color(string value)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(value)!;
        brush.Freeze();
        return brush;
    }
    public static TextBlock Text(string value, double size = 14, string color = Ink, bool strong = false) =>
        new()
        {
            Text = value,
            FontSize = size,
            Foreground = Color(color),
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };

    public static TextBlock Glyph(string symbol, double size = 15, string color = Muted)
    {
        var label = Text(symbol, size, color);
        label.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        return label;
    }

    public static Button Button(object content, string tip, Action click)
    {
        var button = new Button { Content = content, ToolTip = tip };
        AutomationProperties.SetName(button, tip);
        button.Click += (_, _) => click();
        return button;
    }

    public static Button Icon(string symbol, string tip, Action click, string color = Muted)
    {
        var button = Button(Glyph(symbol, 15, color), tip, click);
        button.Width = button.Height = 32;
        button.Padding = new Thickness(0);
        return button;
    }

    public static StackPanel Row(params UIElement[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var item in items) row.Children.Add(item);
        return row;
    }

    public static DockPanel Pair(UIElement left, UIElement right)
    {
        var panel = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        panel.Children.Add(right);
        panel.Children.Add(left);
        return panel;
    }

    public static Border Box(UIElement child, string fill, double radius, Thickness padding) =>
        new() { Child = child, Background = Color(fill), CornerRadius = new CornerRadius(radius), Padding = padding };

    public static StackPanel Logo()
    {
        var logo = Row();
        foreach (int height in new[] { 11, 24, 18 })
            logo.Children.Add(new Rectangle
            {
                Width = 5,
                Height = height,
                RadiusX = 2.5,
                RadiusY = 2.5,
                VerticalAlignment = VerticalAlignment.Bottom,
                Fill = Color("#64E3C1"),
                Margin = new Thickness(0, 0, 4, 0)
            });
        logo.Height = 24;
        logo.Margin = new Thickness(0, 0, 7, 0);
        return logo;
    }
}
