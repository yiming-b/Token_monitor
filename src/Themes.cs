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
    internal static readonly LinearGradientBrush PanelGlass = Layer();
    internal static readonly LinearGradientBrush CardGlass = Layer();
    internal static readonly LinearGradientBrush Rim = Layer();
    static LinearGradientBrush Layer() => new(System.Windows.Media.Colors.Transparent,
        System.Windows.Media.Colors.Transparent, new Point(0, 0), new Point(0.86, 1));

    static void Glass(LinearGradientBrush layer, string start, string end)
    {
        layer.GradientStops[0].Color = (System.Windows.Media.Color)ColorConverter.ConvertFromString(start);
        layer.GradientStops[1].Color = (System.Windows.Media.Color)ColorConverter.ConvertFromString(end);
    }
    static readonly Dictionary<WindowTheme, Dictionary<string, string>> Palettes = new()
    {
        [WindowTheme.Light] = new()
        {
            [Navy] = "#15263C",
            [Mark] = "#64E3C1",
            [Paper] = "#F3F6FA",
            [Surface] = "#FFFFFF",
            [Ink] = "#243144",
            [Muted] = "#556579",
            [Edge] = "#DEE5EF",
            [UI.Track] = "#192D4059",
            [Blue] = "#435F88",
            [Tint] = "#E1E9F3",
            [Primary] = "#2457A6",
            [Alert] = "#AC481D",
            [ShortBar] = "#509181",
            [LongBar] = "#778BB4"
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
            [ShortBar] = "#87BFAF",
            [LongBar] = "#9BAED5"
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
            [ShortBar] = "#619171",
            [LongBar] = "#59888D"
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
            [ShortBar] = "#A2708B",
            [LongBar] = "#8976A5"
        }
    };

    static Themes() => Apply(WindowTheme.Light);

    public static void Apply(WindowTheme theme)
    {
        // Reuse each brush so a palette change updates open cards immediately.
        var (top, bottom, face, baseColor) = theme switch
        {
            WindowTheme.Midnight => ("#F12B3444", "#E31B2230", "#B5444F63", "#85313D52"),
            WindowTheme.Forest => ("#F1E9F3EB", "#E0BDD2C8", "#EDFBFFFB", "#9BE8F5EF"),
            WindowTheme.Plum => ("#F1F7F0F6", "#E0D6C8DB", "#EDFFFCFF", "#9BF6EEFA"),
            _ => ("#F1F1F6FA", "#E0C4D0E0", "#EDFFFFFF", "#A0F3F7FD")
        };
        Glass(PanelGlass, top, bottom);
        Glass(CardGlass, face, baseColor);
        if (theme == WindowTheme.Midnight) Glass(Rim, "#4DFFFFFF", "#13FFFFFF");
        else Glass(Rim, "#F8FFFFFF", "#70FFFFFF");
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
            HorizontalOffset = -10,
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
