using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed partial class MonitorWindow
{
    readonly DispatcherTimer hideBanner = new() { Interval = TimeSpan.FromMilliseconds(220) };
    readonly Button menuButton;
    internal Popup? MenuPopup { get; private set; }
    internal bool MenuOpen => MenuPopup?.IsOpen == true;
    internal bool BannerVisible => header.Visibility == Visibility.Visible;
    internal bool FooterVisible => footer.Visibility == Visibility.Visible;
    internal double FooterHeight => footer.Height + footer.Margin.Top + footer.Margin.Bottom;
    internal event Action? ExitRequested;
    bool checking;

    void SetupBanner()
    {
        HideControls();
        MouseEnter += (_, _) => RevealBanner();
        MouseLeave += (_, _) => hideBanner.Start();
        hideBanner.Tick += (_, _) =>
        {
            hideBanner.Stop();
            if (!IsMouseOver && !MenuOpen && Mouse.LeftButton != MouseButtonState.Pressed)
                HideControls();
            else if (!IsMouseOver && !MenuOpen) hideBanner.Start();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) return;
            hideBanner.Stop();
            if (MenuPopup != null) MenuPopup.IsOpen = false;
            HideControls();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Tab) RevealBanner();
            if (e.Key == Key.F10 || e.SystemKey == Key.F10)
            {
                e.Handled = true;
                RevealBanner();
                UpdateLayout();
                ShowMenu();
            }
        };
    }

    void HideControls()
    {
        header.Visibility = footer.Visibility = settings.AlwaysShowControls ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void RevealBanner()
    {
        hideBanner.Stop();
        header.Visibility = footer.Visibility = Visibility.Visible;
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
        popup.Closed += (_, _) => { if (IsVisible) hideBanner.Start(); ScheduleNinja(); };
        popup.IsOpen = true;
    }

    void OpenLink(string url, string fallback)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { MessageBox.Show(this, fallback, Title); }
    }

    async Task CheckUpdates()
    {
        if (checking) return;
        checking = true;
        bool installing = false;
        try
        {
            var latest = await WindowsRelease.LatestAsync();
            if (closed) return;
            if (latest.Number <= WindowsRelease.Current)
            {
                MessageBox.Show(this, $"You’re up to date.\nToken Monitor {WindowsRelease.Current} for Windows", Title);
                return;
            }
            if (MessageBox.Show(this, $"Token Monitor {latest.Number} is available. You have {WindowsRelease.Current}.\n\n" +
                "Download and verify the unsigned installer from GitHub? Token Monitor will quit, open Windows Installer, and reopen when it closes.",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Information) != MessageBoxResult.Yes) return;
            installing = true;
            var package = new Editor(this, "Update Token Monitor").DownloadUpdate(latest);
            if (package == null) return;
            try { await latest.HandOffAsync(package); }
            catch { WindowsRelease.Cleanup(package); throw; }
            ExitRequested?.Invoke();
        }
        catch (Exception)
        {
            if (closed) return;
            var message = installing ? "Couldn’t prepare the verified installer." : "Couldn’t check for updates.";
            if (MessageBox.Show(this, message + " Open GitHub Releases in your browser?",
                Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                OpenLink(WindowsRelease.Page, WindowsRelease.Page);
        }
        finally { checking = false; }
    }
}
