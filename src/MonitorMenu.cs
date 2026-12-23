using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Effects;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed partial class MonitorWindow
{
    readonly Button menuButton;
    internal Popup? MenuPopup { get; private set; }
    internal bool MenuOpen => MenuPopup?.IsOpen == true;
    internal event Action? ExitRequested;
    bool checking;

    void SetupBanner()
    {
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible && MenuPopup != null) MenuPopup.IsOpen = false;
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F10 || e.SystemKey == Key.F10)
            {
                e.Handled = true;
                UpdateLayout();
                ShowMenu();
            }
        };
    }

    void ShowMenu()
    {
        if (MenuOpen) return;
        var options = new StackPanel { Width = 216 };
        var frame = Box(options, Surface, 12, new Thickness(6));
        frame.Margin = new Thickness(8);
        frame.BorderThickness = new Thickness(1);
        frame.BorderBrush = Color(Edge);
        frame.Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = .23 };
        var popup = MenuPopup = new Popup
        {
            PlacementTarget = menuButton, Placement = PlacementMode.Bottom, StaysOpen = false,
            AllowsTransparency = true, HorizontalOffset = -10, VerticalOffset = -4, Child = frame
        };
        Button Item(string glyph, string label, string tip, Action action)
        {
            var icon = Glyph(glyph, 15, Blue);
            icon.Width = 28;
            var row = Row(icon, Text(label, 13, Ink));
            row.Width = 190;
            var button = Button(row, tip, () => { popup.IsOpen = false; action(); });
            button.Padding = new Thickness(8, 8, 8, 8);
            options.Children.Add(button);
            return button;
        }
        void Rule() => options.Children.Add(new Border { Background = Color(Edge), Height = 1, Margin = new Thickness(6, 4, 6, 4) });
        var add = Item("\uE710", "Add account", "Add account", () => Edit(null));
        Item("\uE72C", "Refresh now", "Refresh now (F5)", RefreshNow);
        Item("\uE713", "Settings", "Settings", Schedule);
        Rule();
        Item("\uE895", checking ? "Checking for updates" : "Check for updates", "Check for updates",
            () => _ = CheckUpdates()).IsEnabled = !checking;
        Item("\uE715", "Send feedback", "Send feedback", () =>
            new Editor(this, "Send feedback").Feedback(() => OpenLink(
                "https://github.com/yiming-b/Token_monitor/issues", "Visit github.com/yiming-b/Token_monitor/issues.")));
        Rule();
        Item("\uE7E8", "Exit Token Monitor", "Exit Token Monitor", () => ExitRequested?.Invoke());
        KeyboardNavigation.SetTabNavigation(frame, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(frame, KeyboardNavigationMode.Cycle);
        frame.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { popup.IsOpen = false; e.Handled = true; }
        };
        popup.Opened += (_, _) => { ninjaTimer.Stop(); add.Focus(); };
        popup.Closed += (_, _) => ScheduleNinja();
        popup.IsOpen = true;
    }

    void OpenLink(string url, string fallback)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { MessageBox.Show(this, fallback, Title); }
    }

    internal async Task CheckUpdates(bool startup = false, Func<Task<WindowsRelease>>? lookup = null)
    {
        if (checking || (startup && !settings.CheckOnStartup)) return;
        checking = true;
        bool installing = false;
        try
        {
            var latest = await (lookup ?? WindowsRelease.LatestAsync)();
            if (closed || (startup && !settings.CheckOnStartup)) return;
            if (latest.Number <= WindowsRelease.Current)
            {
                if (startup) return;
                MessageBox.Show($"You’re up to date.\nToken Monitor {WindowsRelease.Current} for Windows", Title);
                return;
            }
            if (MessageBox.Show($"Token Monitor {latest.Number} is available. You have {WindowsRelease.Current}.\n\n" +
                "Save the verified package in Downloads and open Windows Installer? Installation closes the running copy and starts the new version.",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Information) != MessageBoxResult.Yes) return;
            installing = true;
            var package = new Editor(this, "Update Token Monitor").DownloadUpdate(latest);
            if (package == null) return;
            try
            {
                using var installer = Process.Start(new ProcessStartInfo(package) { UseShellExecute = true, Verb = "open" });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"The installer was saved but could not be opened.\n\n{package}\n\n{ex.Message}",
                    Title, MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception)
        {
            if (closed || (startup && !installing)) return;
            var message = installing ? "Couldn’t download or verify the package in Downloads." : "Couldn’t check for updates.";
            if (MessageBox.Show(message + " Open GitHub Releases in your browser?",
                Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                OpenLink(WindowsRelease.Page, WindowsRelease.Page);
        }
        finally { checking = false; }
    }
}
