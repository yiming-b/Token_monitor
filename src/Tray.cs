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
        menu.Items.Add("Reset location", null, (_, _) => ResetLocation());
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
        panel.SizeChanged += (_, _) =>
        {
            if (panel.IsVisible && !panel.HasCustomPosition) Position();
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
        if (!panel.HasCustomPosition) Position();
        panel.Show();
        panel.UpdateLayout();
        if (!panel.HasCustomPosition) Position();
        panel.Activate();
    }

    void Position()
    {
        panel.Left = Math.Max(anchor.Left, anchor.Right - panel.Width);
        panel.Top = Math.Max(anchor.Top, anchor.Bottom - panel.ActualHeight);
    }

    internal void ResetLocation()
    {
        panel.ResetPosition();
        Show();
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
