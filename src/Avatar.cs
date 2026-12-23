using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static TokenMonitor.UI;

namespace TokenMonitor;

static class Avatar
{
    public static Border Badge(Source provider, string? photo = null, int size = 38)
    {
        BitmapSource? image = null;
        if (photo != null)
        {
            try
            {
                using var stream = new MemoryStream(Convert.FromBase64String(photo));
                image = Decode(stream, 128);
            }
            catch { /* Bad saved images fall back to the provider logo. */ }
        }
        bool custom = image != null;
        var logo = provider switch
        {
            Source.Codex => "openai",
            Source.Claude => "claude-color",
            Source.Gemini => "gemini-color",
            _ => null
        };
        if (!custom && logo != null)
            image = new BitmapImage(new Uri($"pack://application:,,,/TokenMonitor;component/Assets/{logo}.png"));
        var badge = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(11) };
        if (image == null)
        {
            var glyph = Glyph("\uE8A5", 19, Blue);
            glyph.HorizontalAlignment = HorizontalAlignment.Center;
            badge.Background = Color(Tint);
            badge.Child = glyph;
        }
        else
        {
            RenderOptions.SetBitmapScalingMode(badge, BitmapScalingMode.HighQuality);
            if (custom) badge.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            else
            {
                badge.Background = Color(White);
                badge.Child = new Image { Source = image, Margin = new Thickness(3) };
            }
        }
        return badge;
    }

    static BitmapSource Decode(Stream stream, int width)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.DecodePixelWidth = width;
        image.EndInit();
        image.Freeze();
        return image;
    }

    public static string? Choose(Window owner)
    {
        var picker = new OpenFileDialog
        {
            Title = "Choose an account photo",
            Filter = "Photos|*.png;*.jpg;*.jpeg;*.bmp"
        };
        if (picker.ShowDialog(owner) != true) return null;
        using var stream = picker.OpenFile();
        var info = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        var longest = Math.Max(info.PixelWidth, info.PixelHeight);
        int width = (int)Math.Max(1, info.PixelWidth * Math.Min(1, 2048d / longest));
        stream.Position = 0;
        return new PhotoCrop(owner, Decode(stream, width)).ShowPhoto();
    }
}

sealed class PhotoCrop : Window
{
    const int Side = 264;
    readonly Image image;
    readonly Canvas frame = new()
    {
        Width = Side,
        Height = Side,
        ClipToBounds = true,
        Background = Color(Track),
        Cursor = Cursors.SizeAll
    };
    readonly Slider zoom = new() { Minimum = 1, Maximum = 4, Value = 1, Width = 200 };
    double x, y;
    Point? previous;

    internal PhotoCrop(Window owner, BitmapSource photo)
    {
        Title = "Crop photo";
        Background = Color(Paper);
        Owner = owner;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SizeToContent = SizeToContent.WidthAndHeight;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        image = new Image { Source = photo, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        frame.Children.Add(image);
        var scale = (double)Side / Math.Min(photo.PixelWidth, photo.PixelHeight);
        image.Width = photo.PixelWidth * scale;
        image.Height = photo.PixelHeight * scale;
        Move((Side - image.Width) / 2, (Side - image.Height) / 2);
        frame.MouseLeftButtonDown += (_, e) => { previous = e.GetPosition(frame); frame.CaptureMouse(); };
        frame.MouseMove += (_, e) =>
        {
            if (previous is not Point start) return;
            var point = e.GetPosition(frame);
            Move(x + point.X - start.X, y + point.Y - start.Y);
            previous = point;
        };
        frame.MouseLeftButtonUp += (_, _) => frame.ReleaseMouseCapture();
        frame.LostMouseCapture += (_, _) => previous = null;
        frame.MouseWheel += (_, e) => zoom.Value += Math.Sign(e.Delta) * .1;
        zoom.ValueChanged += (_, e) =>
        {
            var ratio = e.NewValue / e.OldValue;
            image.Width *= ratio;
            image.Height *= ratio;
            Move(Side / 2 - (Side / 2 - x) * ratio, Side / 2 - (Side / 2 - y) * ratio);
        };
        var body = new StackPanel { Margin = new Thickness(20) };
        var label = Text("Drag to position your photo.", 14, Ink, true);
        label.Margin = new Thickness(0, 0, 0, 12);
        body.Children.Add(label);
        body.Children.Add(frame);
        var controls = Pair(Text("Zoom", 13, Muted), zoom);
        controls.Margin = new Thickness(0, 14, 0, 16);
        body.Children.Add(controls);
        var ok = Button("Use photo", "Use square photo", () => DialogResult = true);
        ok.Background = Color(Primary);
        ok.Foreground = Color(White);
        ok.IsDefault = true;
        var cancel = Button("Cancel", "Cancel", Close);
        cancel.IsCancel = true;
        cancel.HorizontalAlignment = HorizontalAlignment.Left;
        body.Children.Add(Pair(cancel, ok));
        Content = body;
    }

    void Move(double left, double top)
    {
        x = Math.Clamp(left, Math.Min(0, Side - image.Width), 0);
        y = Math.Clamp(top, Math.Min(0, Side - image.Height), 0);
        Canvas.SetLeft(image, x);
        Canvas.SetTop(image, y);
    }

    public string? ShowPhoto() => ShowDialog() == true ? Encode((BitmapSource)image.Source,
        -x / image.Width, -y / image.Height, Side / image.Width) : null;

    // Render only the selected square. No path, EXIF or original bytes are retained.
    internal static string Encode(BitmapSource source, double left, double top, double fraction)
    {
        int side = Math.Clamp((int)Math.Round(fraction * source.PixelWidth), 1,
            Math.Min(source.PixelWidth, source.PixelHeight));
        int x = Math.Clamp((int)Math.Round(left * source.PixelWidth), 0, source.PixelWidth - side);
        int y = Math.Clamp((int)Math.Round(top * source.PixelHeight), 0, source.PixelHeight - side);
        var crop = new CroppedBitmap(source, new Int32Rect(x, y, side, side));
        var drawing = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.HighQuality);
        using (var context = drawing.RenderOpen()) context.DrawImage(crop, new Rect(0, 0, 128, 128));
        var result = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
        result.Render(drawing);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(result));
        using var buffer = new MemoryStream();
        png.Save(buffer);
        return Convert.ToBase64String(buffer.ToArray());
    }
}
