using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using static TokenMonitor.UI;

namespace TokenMonitor;

enum WindowTheme { Light, Midnight, Forest, Plum }

static class Themes
{
    // Brushes are shared across the window and dialogs. Updating their colors
    // also updates already-rendered meters without restarting any readers.
    public static readonly Dictionary<string, SolidColorBrush> Brushes = new();
    static readonly Dictionary<WindowTheme, Dictionary<string, string>> Palettes = new()
    {
        [WindowTheme.Light] = new()
        {
            [Navy] = "#15263C",
            [Mark] = "#64E3C1",
            [Paper] = "#F3F6FA",
            [Surface] = "#FFFFFF",
            [Ink] = "#192A42",
            [Muted] = "#566A82",
            [Edge] = "#DEE5EF",
            [UI.Track] = "#E8EDF4",
            [Blue] = "#2457A6",
            [Tint] = "#E2EAF8",
            [Primary] = "#2457A6",
            [Alert] = "#AC481D",
            [ShortBar] = "#0E9C83",
            [LongBar] = "#5770DB"
        },
        [WindowTheme.Midnight] = new()
        {
            [Navy] = "#101529",
            [Mark] = "#86CEFF",
            [Paper] = "#191F32",
            [Surface] = "#252D44",
            [Ink] = "#F3F6FF",
            [Muted] = "#B4C1DA",
            [Edge] = "#38435F",
            [UI.Track] = "#424C67",
            [Blue] = "#B2CEFF",
            [Tint] = "#323F60",
            [Primary] = "#435BB0",
            [Alert] = "#FFAB91",
            [ShortBar] = "#5ADBD0",
            [LongBar] = "#AC9DFF"
        },
        [WindowTheme.Forest] = new()
        {
            [Navy] = "#143C35",
            [Mark] = "#BDE892",
            [Paper] = "#ECF2E9",
            [Surface] = "#FAFDF7",
            [Ink] = "#1E3831",
            [Muted] = "#526D60",
            [Edge] = "#CEDFCF",
            [UI.Track] = "#DFEBDE",
            [Blue] = "#156453",
            [Tint] = "#D3E8DA",
            [Primary] = "#186153",
            [Alert] = "#A23F20",
            [ShortBar] = "#48984F",
            [LongBar] = "#137F86"
        },
        [WindowTheme.Plum] = new()
        {
            [Navy] = "#442448",
            [Mark] = "#FFB5D9",
            [Paper] = "#F6EFF7",
            [Surface] = "#FFFCFF",
            [Ink] = "#39223E",
            [Muted] = "#755B78",
            [Edge] = "#E7D8EA",
            [UI.Track] = "#EFE4F0",
            [Blue] = "#80418B",
            [Tint] = "#EDDCF1",
            [Primary] = "#80418B",
            [Alert] = "#A43935",
            [ShortBar] = "#B65588",
            [LongBar] = "#8155C7"
        }
    };

    static Themes() => Apply(WindowTheme.Light);

    public static void Apply(WindowTheme theme)
    {
        foreach (var (key, hex) in Palettes[theme])
        {
            if (!Brushes.TryGetValue(key, out var brush)) Brushes[key] = brush = new SolidColorBrush();
            brush.Color = (System.Windows.Media.Color)ColorConverter.ConvertFromString(hex);
        }
    }

    public static Popup Picker(Button anchor, WindowTheme current, Action<WindowTheme> select)
    {
        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 2,
            HorizontalOffset = -86,
            StaysOpen = false,
            AllowsTransparency = true
        };
        var options = new StackPanel { Width = 172 };
        var heading = Text("Window theme", 13, Muted, true);
        heading.Margin = new Thickness(9, 5, 0, 6);
        options.Children.Add(heading);
        Button? active = null;
        foreach (var (theme, colors) in Palettes)
        {
            var swatch = Box(new Border
            {
                Background = Color(colors[Mark]),
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(5)
            }, colors[Navy], 6, new Thickness(6));
            var name = Text(theme.ToString(), 14, Ink, theme == current);
            name.Width = 87;
            name.Margin = new Thickness(10, 0, 8, 0);
            var check = Glyph("\uE73E", 14, Blue);
            check.Opacity = current == theme ? 1 : 0;
            var option = Button(Row(swatch, name, check), theme.ToString(), () =>
            {
                popup.IsOpen = false;
                select(theme);
            });
            option.Margin = new Thickness(0, 1, 0, 1);
            if (theme == current)
            {
                active = option;
                option.Background = Color(Tint);
            }
            options.Children.Add(option);
        }
        var frame = Box(options, Surface, 12, new Thickness(7));
        frame.Margin = new Thickness(8);
        frame.BorderThickness = new Thickness(1);
        frame.BorderBrush = Color(Edge);
        frame.Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = .23 };
        frame.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; }
        };
        KeyboardNavigation.SetTabNavigation(frame, KeyboardNavigationMode.Cycle);
        popup.Child = frame;
        popup.Opened += (_, _) => active?.Focus();
        return popup;
    }
}
