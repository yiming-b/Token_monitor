using System.Windows;
using System.Windows.Media;
using static TokenMonitor.UI;

namespace TokenMonitor;

enum WindowTheme { Light, Midnight, Forest, Plum }

enum MeterColors { Automatic, Ocean, Meadow, Berry }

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

    public static (string Short, string Long) MeterPalette(WindowTheme theme, MeterColors colors)
    {
        bool dark = theme == WindowTheme.Midnight;
        return colors switch
        {
            MeterColors.Ocean => dark ? ("#6CC5C9", "#91ADF4") : ("#21858D", "#5077BB"),
            MeterColors.Meadow => dark ? ("#B1C88A", "#75C8AD") : ("#769148", "#34846B"),
            MeterColors.Berry => dark ? ("#E4A2BA", "#B7A6EE") : ("#B65B83", "#8867BE"),
            _ => (Palettes[theme][ShortBar], Palettes[theme][LongBar])
        };
    }

    public static void Apply(WindowTheme theme, MeterColors colors = MeterColors.Automatic, int transparency = 15)
    {
        // Reuse each brush so a palette change updates open cards immediately.
        var (top, bottom, face, baseColor) = theme switch
        {
            WindowTheme.Midnight => ("#F12B3444", "#E31B2230", "#B5444F63", "#85313D52"),
            WindowTheme.Forest => ("#F1E9F3EB", "#E0BDD2C8", "#EDFBFFFB", "#9BE8F5EF"),
            WindowTheme.Plum => ("#F1F7F0F6", "#E0D6C8DB", "#EDFFFCFF", "#9BF6EEFA"),
            _ => ("#F1F1F6FA", "#E0C4D0E0", "#EDFFFFFF", "#A0F3F7FD")
        };
        // Keep glyphs, text and the foreground of each meter at full opacity.
        Glass(PanelGlass, "#" + top[3..], "#" + bottom[3..]);
        PanelGlass.Opacity = 1 - transparency / 100.0;
        Glass(CardGlass, face, baseColor);
        CardGlass.Opacity = 1 - transparency / 180.0;
        if (theme == WindowTheme.Midnight) Glass(Rim, "#4DFFFFFF", "#13FFFFFF");
        else Glass(Rim, "#F8FFFFFF", "#70FFFFFF");
        var meters = MeterPalette(theme, colors);
        foreach (var (key, hex) in Palettes[theme])
        {
            if (!Brushes.TryGetValue(key, out var brush)) Brushes[key] = brush = new SolidColorBrush();
            var value = key switch { ShortBar => meters.Short, LongBar => meters.Long, _ => hex };
            brush.Color = (System.Windows.Media.Color)ColorConverter.ConvertFromString(value);
        }
    }
}
