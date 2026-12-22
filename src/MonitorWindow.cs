using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed partial class MonitorWindow : Window
{
    readonly Settings settings;
    readonly Border header;
    readonly StackPanel title, actions;
    readonly TextBlock heading;
    readonly DockPanel footer;
    readonly Button schedule;
    bool Tiny => settings.Compact && cards.Columns == 1;
    bool Narrow => settings.Compact && cards.Columns < 3;
    public bool TrayMode { get; set; }
    readonly TextBlock status = Text("Ready", 12, Muted);
    readonly TextBlock rate = Text("", 13, Muted, true);
    readonly TextBlock snapshotTime = Text("", 12, Ink, true);
    readonly TextBlock snapshotLabel = Text("Snapshot", 12, Muted);
    readonly StackPanel snapshot = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly Button pin, refresh, view, ninja;
    readonly DispatcherTimer ninjaTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly CardPanel cards = new();
    readonly ScrollViewer scroll;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly List<Entry> entries = [];
    internal CardDrag Drag { get; }
    readonly bool lookupClaude;
    DateTimeOffset next;
    bool closed, busy, pending;

    sealed class Entry(Account account, Action edit, bool lookupClaude) : IDisposable
    {
        public readonly UsageCard Card = new(account, edit);
        readonly IUsageReader reader = IUsageReader.For(account, lookupClaude);
        readonly CancellationTokenSource lifetime = new();
        Usage? data;
        string? error;
        public void Draw() => Card.Render(data, error, reader.Identity);
        public async Task Check(bool force)
        {
            try
            {
                data = await reader.ReadAsync(lifetime.Token, force);
                error = reader.Warning;
            }
            catch (UsageException e) { error = e.Message; }
            catch (OperationCanceledException) { error = "Request timed out. Try refreshing."; }
            catch (System.Text.Json.JsonException) { error = "Invalid usage data. Check the source."; }
            catch (Exception) { error = "Could not read usage. Check the profile and connection."; }
            if (!lifetime.IsCancellationRequested) Draw();
        }
        public void Dispose()
        {
            lifetime.Cancel();
            reader.Dispose();
            lifetime.Dispose();
        }
    }

    readonly string settingsPath;
    public MonitorWindow(Settings settings, string settingsPath, bool lookupClaude = true)
    {
        this.lookupClaude = lookupClaude;
        this.settingsPath = settingsPath;
        this.settings = settings;
        Themes.Apply(settings.Theme, settings.MeterColors, settings.Transparency);
        Title = "Token Monitor";
        Width = 404;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        Topmost = settings.Pinned;
        var bounds = SystemParameters.WorkArea;
        Left = settings.Left ?? bounds.Right - Width - 16;
        Top = settings.Top ?? bounds.Top + 24;
        if (Left < SystemParameters.VirtualScreenLeft - Width + 80 ||
            Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80 ||
            Top < SystemParameters.VirtualScreenTop ||
            Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 80)
        {
            Left = bounds.Right - Width - 16;
            Top = bounds.Top + 24;
        }
        var root = new StackPanel();
        var panel = Box(root, Paper, 24, new Thickness());
        panel.Background = Themes.PanelGlass;
        panel.BorderBrush = Themes.Rim;
        panel.BorderThickness = new Thickness(1);
        panel.Margin = new Thickness(9);
        panel.Effect = new DropShadowEffect { ShadowDepth = 2, BlurRadius = 16, Opacity = .16 };
        Content = panel;

        pin = Icon("\uE718", "Keep on top", () =>
        {
            settings.Pinned = Topmost = !Topmost;
            if (Topmost) settings.Ninja = false;
            SetPin();
            UpdateNinja();
            Save();
        }, Ink);
        SetPin();
        var logo = Logo();
        logo.Margin = new Thickness(0);
        menuButton = Button(logo, "Token Monitor menu", ShowMenu);
        menuButton.Padding = new Thickness(0);
        menuButton.Margin = new Thickness(0, 0, 6, 0);
        view = Icon("", "Switch view", () => SetCompact(!settings.Compact), Ink);
        ninja = Button(new System.Windows.Shapes.Path
        {
            Fill = Color(Ink),
            Data = System.Windows.Media.Geometry.Parse(
                "F0 M0,8.5 A8.5,8.5 0 1 1 17,8.5 A8.5,8.5 0 1 1 0,8.5 Z " +
                "M4.5,6 H12.5 A2.5,2.5 0 0 1 12.5,11 H4.5 A2.5,2.5 0 0 1 4.5,6 Z " +
                "M4.5,8.5 a1,1 0 1 1 2,0 a1,1 0 1 1 -2,0 Z M10.5,8.5 a1,1 0 1 1 2,0 a1,1 0 1 1 -2,0 Z")
        }, "Ninja mode", ToggleNinja);
        ninja.Padding = new Thickness(0);
        ninjaTimer.Tick += (_, _) =>
        {
            ninjaTimer.Stop();
            if (!IsVisible || !settings.Ninja || Topmost || MenuOpen) return;
            if (checking || !IsEnabled || OwnedWindows.OfType<Window>().Any(w => w.IsVisible)
                || Mouse.LeftButton == MouseButtonState.Pressed || Mouse.Captured != null)
                ScheduleNinja();
            else Hide();
        };
        IsVisibleChanged += (_, _) => ScheduleNinja();
        IsEnabledChanged += (_, _) => ScheduleNinja();
        UpdateNinja();
        actions = Row(view, ninja, pin, Icon("\uE8BB", "Hide panel", Hide, Ink));
        heading = Text(Title, 15, Ink, true);
        title = Row(menuButton, heading);
        header = Box(Pair(title, actions), "#00000000", 0, new Thickness());
        header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        root.Children.Add(header);
        refresh = Icon("\uE72C", "Refresh now (F5)", RefreshNow, Blue);
        refresh.Background = Color("#24FFFFFF");
        refresh.Margin = new Thickness(0, 0, 3, 0);
        scroll = new ScrollViewer
        {
            Content = cards,
            MaxHeight = Math.Clamp(bounds.Height - 210, 152, 545),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        root.Children.Add(scroll);
        Drag = new CardDrag(scroll, cards, Reorder);
        schedule = Button(Row(Glyph("\uE823", 14), rate), "Refresh settings", Schedule);
        snapshotTime.Margin = new Thickness(6, 0, 0, 0);
        snapshot.Children.Add(snapshotLabel);
        snapshot.Children.Add(snapshotTime);
        footer = Pair(Row(status, snapshot), Row(refresh, schedule));
        footer.Height = 32;
        footer.Margin = new Thickness(16, 1, 6, 10);
        root.Children.Add(footer);
        SetupBanner();
        UpdateRate();
        Rebuild();

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F5) RefreshNow();
            if (e.Key == Key.Escape)
            {
                if (MenuPopup?.IsOpen == true) MenuPopup.IsOpen = false;
                else if (Mouse.Captured != null) Drag.Cancel();
                else Hide();
            }
        };
        SizeChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal && Left >= bounds.Left && Left < bounds.Right &&
                Top >= bounds.Top && Top < bounds.Bottom && Top + ActualHeight > bounds.Bottom)
                Top = Math.Max(bounds.Top, bounds.Bottom - ActualHeight);
        };
        Loaded += (_, _) => StartTracking();
        timer.Tick += (_, _) =>
        {
            if (!busy && settings.Seconds != null && DateTimeOffset.UtcNow >= next) _ = Refresh();
            else if (DateTime.Now.Second % 15 == 0)
            {
                foreach (var entry in entries) entry.Draw();
                UpdateSnapshot();
            }
        };
        Closed += (_, _) =>
        {
            closed = true;
            ninjaTimer.Stop();
            hideBanner.Stop();
            if (MenuPopup != null) MenuPopup.IsOpen = false;
            Drag.Cancel();
            timer.Stop();
            foreach (var entry in entries) entry.Dispose();
            Save();
        };
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (TrayMode) { e.Cancel = true; Hide(); }
        base.OnClosing(e);
    }

    internal void StartTracking()
    {
        if (timer.IsEnabled) return;
        timer.Start();
        RefreshNow();
    }

    internal void RefreshNow() => _ = Refresh(true);

    internal void RefreshOnIconClick()
    {
        if (settings.Ninja || settings.Seconds != null) RefreshNow();
    }

    internal void SetCompact(bool compact, bool save = true)
    {
        Drag.Cancel();
        settings.Compact = compact;
        cards.SetView(compact);
        Width = compact ? 36 + 122 * cards.Columns : 404;
        heading.Visibility = Narrow ? Visibility.Collapsed : Visibility.Visible;
        rate.Visibility = Tiny ? Visibility.Collapsed : Visibility.Visible;
        menuButton.Width = menuButton.Height = Tiny ? 25 : 30;
        var logo = (Image)menuButton.Content;
        logo.Width = logo.Height = Tiny ? 23 : 28;
        foreach (var action in actions.Children.OfType<Button>())
            action.Width = action.Height = Tiny ? 23 : 30;
        header.Padding = Tiny ? new Thickness(6, 6, 5, 0) : new Thickness(14, compact ? 6 : 9, 10, 0);
        snapshotLabel.Visibility = Narrow ? Visibility.Collapsed : Visibility.Visible;
        snapshotTime.Margin = new Thickness(Narrow ? 0 : 6, 0, 0, 0);
        schedule.Padding = Tiny ? new Thickness(7) : new Thickness(10, 7, 10, 7);
        footer.Margin = new Thickness(Tiny ? 12 : 16, 1, 6, compact ? 5 : 10);
        status.TextTrimming = TextTrimming.CharacterEllipsis;
        status.MaxWidth = Tiny ? 52 : Narrow ? 92 : 170;
        UpdateSnapshot();
        view.Content = Glyph(compact ? "\uE8FD" : "\uE80A", 15, Ink);
        var tip = compact ? "Detailed view" : "Compact view";
        view.ToolTip = tip;
        AutomationProperties.SetName(view, tip);
        scroll.ScrollToTop();
        if (save) Save();
    }

    void SetPin()
    {
        pin.Background = Color(Topmost ? "#396D90AF" : "#00000000");
        pin.ToolTip = Topmost ? "Unpin window" : "Keep on top";
        AutomationProperties.SetName(pin, (string)pin.ToolTip);
    }

    internal void ToggleNinja()
    {
        settings.Ninja = !settings.Ninja;
        if (settings.Ninja) settings.Pinned = Topmost = false;
        SetPin();
        UpdateNinja();
        Save();
    }

    void UpdateNinja()
    {
        ninja.Background = Color(settings.Ninja ? "#596D90AF" : "#00000000");
        ninja.ToolTip = settings.Ninja ? "Turn off Ninja mode" : "Ninja mode · Hide after 3 seconds";
        AutomationProperties.SetName(ninja, (string)ninja.ToolTip);
        ScheduleNinja();
    }

    void ScheduleNinja()
    {
        ninjaTimer.Stop();
        if (settings.Ninja && !Topmost && IsVisible && IsEnabled && !MenuOpen && !closed)
            ninjaTimer.Start();
    }

    void Save()
    {
        if (!TrayMode)
        {
            settings.Left = RestoreBounds.IsEmpty ? Left : RestoreBounds.Left;
            settings.Top = RestoreBounds.IsEmpty ? Top : RestoreBounds.Top;
        }
        try { settings.Save(settingsPath); }
        catch when (settingsPath == Settings.FileName)
        {
            MessageBox.Show($"Could not save settings to {settingsPath}.", Title);
        }
    }

    void Rebuild()
    {
        Drag.Cancel();
        foreach (var entry in entries) entry.Dispose();
        entries.Clear();
        cards.Children.Clear();
        foreach (var account in settings.Accounts)
        {
            var entry = new Entry(account, () => Edit(account), lookupClaude);
            entries.Add(entry);
            cards.Children.Add(entry.Card);
            Drag.Attach(entry.Card);
        }
        if (entries.Count == 0)
            cards.Children.Add(Button("Add account", "Add your first account", () => Edit(null)));
        SetCompact(settings.Compact, false);
        UpdateSnapshot();
    }

    internal void UpdateSnapshot()
    {
        var readings = entries.Select(e => e.Card).Where(c => c.SnapshotTime.HasValue)
            .OrderBy(c => c.SnapshotTime).ToList();
        snapshot.Visibility = readings.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        status.Visibility = readings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (readings.Count == 0) return;
        var oldest = readings[0].SnapshotTime!.Value.ToLocalTime();
        snapshotLabel.Text = readings.Count > 1 ? "Oldest snapshot" : "Snapshot";
        snapshotTime.Text = oldest.ToString(Tiny ? "HH:mm" : oldest.Date == DateTime.Today ? "HH:mm:ss" : "MMM d HH:mm");
        snapshot.ToolTip = "Claude Code snapshots\n" + string.Join("\n", readings.Select(c =>
            $"{c.DisplayName} · {c.SnapshotTime!.Value.ToLocalTime():MMM d, yyyy HH:mm:ss}"));
    }

    void Reorder(int from, int to)
    {
        if (from == to) return;
        var account = settings.Accounts[from];
        var entry = entries[from];
        settings.Accounts.RemoveAt(from);
        settings.Accounts.Insert(to, account);
        entries.RemoveAt(from);
        entries.Insert(to, entry);
        cards.Children.RemoveAt(from);
        cards.Children.Insert(to, entry.Card);
        Save();
    }

    void Edit(Account? account)
    {
        var dialog = new Editor(this, account == null ? "Add account" : "Edit account");
        var displayNames = settings.Accounts.Zip(entries).ToDictionary(p => p.First, p => p.Second.Card.DisplayName);
        var tier = account == null ? null : entries[settings.Accounts.IndexOf(account)].Card.DetectedTier;
        if (!dialog.Edit(settings.Accounts, account, displayNames, tier)) return;
        if (account == null) settings.Accounts.Add(dialog.Result!);
        else if (dialog.Result == null) settings.Accounts.Remove(account);
        else settings.Accounts[settings.Accounts.IndexOf(account)] = dialog.Result;
        Save();
        Rebuild();
        _ = Refresh();
    }

    void Schedule()
    {
        var dialog = new Editor(this, "Settings");
        if (!dialog.Configure(settings)) return;
        Themes.Apply(settings.Theme, settings.MeterColors, settings.Transparency);
        if (IsMouseOver) RevealBanner(); else HideControls();
        UpdateRate();
        Save();
    }

    void UpdateRate()
    {
        rate.Text = settings.Seconds switch
        {
            null => "  Manual",
            3600 => "  Auto · 1h",
            int s when s % 60 == 0 => $"  Auto · {s / 60}m",
            int s => $"  Auto · {s}s"
        };
        schedule.ToolTip = "Refresh settings · " + rate.Text.Trim();
        next = DateTimeOffset.UtcNow.AddSeconds(settings.Seconds ?? 0);
    }

    async Task Refresh(bool force = false)
    {
        if (busy) { pending = true; return; }
        busy = true;
        refresh.IsEnabled = false;
        status.Text = Tiny ? "…" : "Checking…";
        var started = DateTimeOffset.UtcNow;
        await Task.WhenAll(entries.Select(e => e.Check(force)).ToArray());
        if (closed) return;
        busy = false;
        UpdateSnapshot();
        refresh.IsEnabled = true;
        status.Text = entries.Count == 0 ? "" : DateTime.Now.ToString("HH:mm:ss");
        refresh.ToolTip = $"Refresh now (F5) · Checked {DateTime.Now:HH:mm:ss}";
        next = started.AddSeconds(settings.Seconds ?? 0);
        if (pending) { pending = false; await Refresh(true); }
    }
}
