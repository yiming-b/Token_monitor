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
    readonly System.Drawing.Icon light = LoadIcon(false);
    readonly System.Drawing.Icon dark = LoadIcon(true);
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
        icon = new Forms.NotifyIcon { Text = "Token Monitor", Icon = TrayIcon(), ContextMenuStrip = menu, Visible = true };
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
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

    static System.Drawing.Icon LoadIcon(bool dark)
    {
        var name = dark ? "TokenMonitorDark.ico" : "TokenMonitor.ico";
        using var stream = typeof(Tray).Assembly.GetManifestResourceStream(typeof(Tray), name)!;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    System.Drawing.Icon TrayIcon()
    {
        // The taskbar uses the system theme, independently of the app theme.
        try
        {
            const string key = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            return Microsoft.Win32.Registry.GetValue(key, "SystemUsesLightTheme", 1) is 0 ? dark : light;
        }
        catch (UnauthorizedAccessException) { return light; }
        catch (System.Security.SecurityException) { return light; }
        catch (IOException) { return light; }
    }

    void OnPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        panel.Dispatcher.InvokeAsync(() => { if (icon.Visible) icon.Icon = TrayIcon(); });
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
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
        light.Dispose();
        dark.Dispose();
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
