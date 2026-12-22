using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace TokenMonitor;

sealed class Tray : IDisposable
{
    readonly MonitorWindow panel;
    readonly Forms.ContextMenuStrip menu = new();
    readonly Forms.NotifyIcon icon;
    readonly System.Drawing.Icon image;
    readonly DispatcherTimer dismiss = new() { Interval = TimeSpan.FromMilliseconds(180) };
    bool arranged;
    Rect anchor;

    public Tray(MonitorWindow panel, Action quit)
    {
        this.panel = panel;
        panel.TrayMode = true;
        panel.ShowInTaskbar = false;
        var hwnd = new WindowInteropHelper(panel).EnsureHandle();
        // A tool window stays out of Alt+Tab even while the panel is open.
        const int exStyle = -20, toolWindow = 0x80;
        SetWindowLong(hwnd, exStyle, GetWindowLong(hwnd, exStyle) | toolWindow);
        image = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application;
        menu.Items.Add("Show Token Monitor", null, (_, _) => Show());
        menu.Items.Add("Refresh now", null, (_, _) => panel.RefreshNow());
        menu.Items.Add(new Forms.ToolStripSeparator());
        void Exit()
        {
            panel.TrayMode = false;
            quit();
        }
        panel.ExitRequested += Exit;
        menu.Items.Add("Quit Token Monitor", null, (_, _) => Exit());
        icon = new Forms.NotifyIcon { Text = "Token Monitor", Icon = image, ContextMenuStrip = menu, Visible = true };
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) PrimaryClick();
        };
        // Deactivation can precede the icon click or opening a modal editor.
        panel.Deactivated += (_, _) => dismiss.Start();
        panel.Activated += (_, _) => dismiss.Stop();
        dismiss.Tick += (_, _) =>
        {
            dismiss.Stop();
            if (!panel.Topmost && !panel.IsActive && !HasDialog && !panel.MenuOpen)
                panel.Hide();
        };
        bool bannerWasVisible = panel.BannerVisible;
        panel.SizeChanged += (_, e) =>
        {
            if (arranged) Position();
            else if (panel.IsVisible && bannerWasVisible != panel.BannerVisible && e.PreviousSize.Height > 0)
                panel.Top = Math.Max(anchor.Top, panel.Top + e.PreviousSize.Height - e.NewSize.Height
                    + (panel.BannerVisible ? panel.FooterHeight : -panel.FooterHeight));
            bannerWasVisible = panel.BannerVisible;
        };
        panel.LocationChanged += (_, _) =>
        {
            if (panel.IsVisible && System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                arranged = false;
        };
    }

    bool HasDialog => panel.OwnedWindows.OfType<Window>().Any(w => w.IsVisible);

    internal void PrimaryClick()
    {
        if (panel.IsVisible && !HasDialog) panel.Hide();
        else Show();
        panel.RefreshOnIconClick();
    }

    public void Show()
    {
        dismiss.Stop();
        if (panel.OwnedWindows.OfType<Window>().FirstOrDefault(w => w.IsVisible) is { } dialog)
        {
            dialog.Activate();
            return;
        }
        var screen = Forms.Screen.FromPoint(Forms.Cursor.Position);
        var bounds = screen.WorkingArea;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(panel);
        anchor = new Rect(bounds.Left / dpi.DpiScaleX, bounds.Top / dpi.DpiScaleY,
                          bounds.Width / dpi.DpiScaleX, bounds.Height / dpi.DpiScaleY);
        arranged = true;
        panel.Left = anchor.Right - panel.Width;
        panel.Top = anchor.Bottom - Math.Max(1, panel.ActualHeight);
        panel.Show();
        panel.UpdateLayout();
        Position();
        panel.Activate();
    }

    void Position()
    {
        panel.Left = Math.Max(anchor.Left, anchor.Right - panel.Width);
        // Reserve room for the hidden footer so hovering keeps the cards under the pointer.
        panel.Top = Math.Max(anchor.Top, anchor.Bottom - panel.ActualHeight - (panel.FooterVisible ? 0 : panel.FooterHeight));
    }

    public void Dispose()
    {
        dismiss.Stop();
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
        image.Dispose();
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
