using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TokenMonitor;

static class UI
{
    public const string Ink = "Ink", Muted = "Muted", Navy = "Header", Blue = "Link",
        Surface = "Surface", Paper = "Paper", Edge = "Edge", Tint = "Tint", Track = "Track",
        Primary = "Primary", White = "#FFFFFF", Alert = "Alert", Mark = "Mark",
        ShortBar = "ShortBar", LongBar = "LongBar";
    public static SolidColorBrush Color(string value)
    {
        if (Themes.Brushes.TryGetValue(value, out var themed)) return themed;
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
        button.Foreground = Color(Blue);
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

    public static Button ClaudeButton(Account account)
    {
        var caption = Text("  Open Claude Code", 13, Blue, true);
        var open = Button(Row(Glyph("\uE8A7", 13, Blue), caption),
            $"Open Claude Code for {account.Name}", () => { });
        open.Click += async (_, _) =>
        {
            using var lifetime = new CancellationTokenSource();
            void Cancel(object sender, RoutedEventArgs e) => lifetime.Cancel();
            open.Unloaded += Cancel;
            open.IsEnabled = false;
            caption.Text = "  Checking login…";
            try { await ClaudeCli.OpenAsync(account, lifetime.Token); }
            catch (Exception e)
            {
                if (!lifetime.IsCancellationRequested)
                    MessageBox.Show(Window.GetWindow(open), e is UsageException ? e.Message :
                        "Couldn’t verify Claude Code sign-in. Check your connection and try again.", "Claude Code");
            }
            finally
            {
                open.Unloaded -= Cancel;
                open.IsEnabled = true;
                caption.Text = "  Open Claude Code";
            }
        };
        open.ToolTip = "Open a subscription session. Run /usage to update the reading.";
        open.Margin = new Thickness(0, 9, 0, 0);
        open.Background = Color(Tint);
        open.HorizontalAlignment = HorizontalAlignment.Left;
        return open;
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
                Fill = Color(Mark),
                Margin = new Thickness(0, 0, 4, 0)
            });
        logo.Height = 24;
        logo.Margin = new Thickness(0, 0, 7, 0);
        return logo;
    }
}
