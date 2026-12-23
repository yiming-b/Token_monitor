using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TokenMonitor;

enum NinjaOutfit { Navy, Jade, Plum, Crimson, Slate }
enum NinjaScarf { Gold, Coral, Mint, Sky, Lilac }

static class NinjaArt
{
    internal static BitmapSource Sheet(string name)
    {
        var sheet = new BitmapImage(new Uri($"pack://application:,,,/TokenMonitor;component/Assets/ninja-{name}.png"));
        sheet.Freeze();
        return sheet;
    }

    internal static ImageSource Frame(BitmapSource[] sheets, int columns, int index)
    {
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            foreach (var sheet in sheets)
            {
                var w = sheet.PixelWidth / columns;
                var h = sheet.PixelHeight / columns;
                var area = new Int32Rect(index % columns * w, index / columns * h, w, h);
                context.DrawImage(new CroppedBitmap(sheet, area), new Rect(0, 0, w, h));
            }
        }
        var frame = new DrawingImage(drawing);
        frame.Freeze();
        return frame;
    }
}

// Independent from the panel so the smoke can finish after the panel hides.
// Never activate, intercept a click, or count as an owned settings dialog.
sealed class NinjaEffect(Window panel)
{
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(33) };
    readonly Stopwatch elapsed = new();
    readonly Image sprite = new() { Stretch = Stretch.Fill };
    Window? overlay;
    BitmapSource[] sheets = [];
    int previous;
    bool smoke;
    internal bool Visible => overlay?.IsVisible == true;

    public void Play(Settings settings, bool puff = false)
    {
        Stop();
        if (!settings.AnimateNinja || !SystemParameters.ClientAreaAnimation) return;
        overlay ??= CreateSurface();
        smoke = puff;
        sheets = puff ? [NinjaArt.Sheet("smoke")] :
            [NinjaArt.Sheet(settings.Outfit.ToString()), NinjaArt.Sheet(settings.Scarf.ToString())];
        if (puff)
        {
            var width = Math.Min(panel.ActualWidth, 328);
            overlay.Width = width;
            overlay.Height = width * 5 / 6;
            overlay.Left = panel.Left + (panel.ActualWidth - width) / 2;
            overlay.Top = panel.Top + (panel.ActualHeight - overlay.Height) / 2;
        }
        else
        {
            overlay.Width = 90;
            overlay.Height = 70;
        }
        previous = -1;
        elapsed.Restart();
        clock.Start();
    }

    Window CreateSurface()
    {
        var surface = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, Content = sprite, ShowActivated = false, Focusable = false,
            IsHitTestVisible = false, ShowInTaskbar = false, Topmost = true
        };
        surface.SourceInitialized += (_, _) =>
        {
            const int exStyle = -20, transparent = 0x20, toolWindow = 0x80, noActivate = 0x08000000;
            var hwnd = new WindowInteropHelper(surface).Handle;
            SetWindowLong(hwnd, exStyle, GetWindowLong(hwnd, exStyle) | transparent | toolWindow | noActivate);
        };
        RenderOptions.SetBitmapScalingMode(sprite, BitmapScalingMode.HighQuality);
        clock.Tick += (_, _) => Draw();
        return surface;
    }

    void Draw()
    {
        var time = elapsed.Elapsed.TotalSeconds;
        int columns = smoke ? 4 : 6;
        var index = (int)(time * (smoke ? 25 : 12));
        if (index >= columns * columns || (!smoke && !panel.IsVisible)) { Stop(); return; }
        if (index == previous) return;
        previous = index;
        var window = overlay!;
        if (!smoke)
        {
            var screen = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(panel).Handle);
            var scale = VisualTreeHelper.GetDpi(panel).DpiScaleY;
            var above = panel.Top - screen.WorkingArea.Top / scale;
            var below = screen.WorkingArea.Bottom / scale - panel.Top - panel.ActualHeight;
            var jump = 12 * Math.Sin(Math.PI * Math.Min(1, time / .6));
            window.Left = panel.Left + panel.ActualWidth / 2 - 50;
            window.Top = above >= 74 || above >= below
                ? panel.Top - 54 - jump
                : panel.Top + panel.ActualHeight - 15 + jump;
        }
        sprite.Source = NinjaArt.Frame(sheets, columns, index);
        sprite.Opacity = smoke ? Math.Clamp((.64 - time) * 4, 0, 1) : 1;
        if (!window.IsVisible) window.Show();
    }

    public void Stop()
    {
        clock.Stop();
        overlay?.Hide();
        sprite.Source = null;
        sheets = [];
    }

    public void Close()
    {
        Stop();
        overlay?.Close();
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
