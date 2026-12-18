using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed class MonitorWindow : Window
{
    readonly Settings settings;
    readonly Border header;
    readonly StackPanel title, actions;
    readonly TextBlock heading;
    readonly DockPanel footer;
    readonly Button add, schedule;
    readonly TextBlock addLabel = Text("  Add", 13, Navy, true);
    bool Tiny => settings.Compact && cards.Columns == 1;
    bool Narrow => settings.Compact && cards.Columns < 3;
    public bool TrayMode { get; set; }
    readonly TextBlock status = Text("Ready", 12, Muted);
    readonly TextBlock rate = Text("", 13, Muted, true);
    readonly TextBlock snapshotTime = Text("", 12, Ink, true);
    readonly TextBlock snapshotLabel = Text("Snapshot", 12, Muted);
    readonly StackPanel snapshot = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    readonly Button pin, refresh, view, palette;
    readonly CardPanel cards = new();
    readonly ScrollViewer scroll;
    internal Popup? ThemePicker { get; private set; }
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
        Themes.Apply(settings.Theme);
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
        var panel = Box(root, Paper, 15, new Thickness());
        panel.Margin = new Thickness(10);
        panel.Effect = new DropShadowEffect { ShadowDepth = 2, BlurRadius = 14, Opacity = .23 };
        Content = panel;

        pin = Icon("\uE718", "Keep on top", () =>
        {
            settings.Pinned = Topmost = !Topmost;
            SetPin();
            Save();
        }, White);
        SetPin();
        add = Button(Row(Glyph("\uE710", 12, Navy), addLabel), "Add account", () => Edit(null));
        add.Background = Color(Mark);
        add.Padding = new Thickness(8, 5, 8, 5);
        add.Margin = new Thickness(0, 1, 6, 1);
        view = Icon("", "Switch view", () => SetCompact(!settings.Compact), White);
        palette = Icon("\uE790", "Window theme", ShowThemes, White);
        actions = Row(add, view, palette, pin, Icon("\uE8BB", "Hide panel", Hide, White));
        heading = Text(Title, 15, White, true);
        title = Row(Logo(), heading);
        header = Box(Pair(title, actions), Navy, 0, new Thickness(14, 9, 8, 9));
        header.CornerRadius = new CornerRadius(15, 15, 0, 0);
        header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        root.Children.Add(header);
        refresh = Icon("\uE72C", "Refresh now (F5)", RefreshNow, Blue);
        refresh.Background = Color(Tint);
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
        footer.Margin = new Thickness(16, 1, 6, 10);
        root.Children.Add(footer);
        var feedback = Text("If you have any suggestion or advice, please email yiming.bian1217@gmail.com", 11, Muted);
        feedback.TextWrapping = TextWrapping.Wrap;
        feedback.TextAlignment = TextAlignment.Center;
        feedback.Margin = new Thickness(8, 0, 8, 10);
        feedback.Visibility = Visibility.Collapsed;
        root.Children.Add(feedback);
        var fade = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        fade.Tick += (_, _) => { fade.Stop(); feedback.Visibility = Visibility.Collapsed; };
        IsVisibleChanged += (_, _) =>
        {
            fade.Stop();
            feedback.Visibility = IsVisible ? Visibility.Visible : Visibility.Collapsed;
            if (IsVisible) fade.Start();
        };
        UpdateRate();
        Rebuild();

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F5) RefreshNow();
            if (e.Key == Key.Escape)
            {
                if (ThemePicker?.IsOpen == true) ThemePicker.IsOpen = false;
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
            if (ThemePicker != null) ThemePicker.IsOpen = false;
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

    void ShowThemes()
    {
        if (ThemePicker?.IsOpen == true) { ThemePicker.IsOpen = false; return; }
        ThemePicker = Themes.Picker(palette, settings.Theme, theme =>
        {
            settings.Theme = theme;
            Themes.Apply(theme);
            Save();
        });
        ThemePicker.IsOpen = true;
    }

    internal void SetCompact(bool compact, bool save = true)
    {
        Drag.Cancel();
        settings.Compact = compact;
        cards.SetView(compact);
        Width = compact ? 36 + 122 * cards.Columns : 404;
        title.Visibility = Tiny ? Visibility.Collapsed : Visibility.Visible;
        heading.Visibility = Narrow ? Visibility.Collapsed : Visibility.Visible;
        addLabel.Visibility = rate.Visibility = Tiny ? Visibility.Collapsed : Visibility.Visible;
        add.Padding = Tiny ? new Thickness(6) : new Thickness(8, 5, 8, 5);
        add.Margin = new Thickness(0, 1, Tiny ? 2 : 6, 1);
        foreach (var action in actions.Children.OfType<Button>().Skip(1))
            action.Width = action.Height = Tiny ? 25 : 30;
        header.Padding = Tiny ? new Thickness(4, 4, 6, 4) : new Thickness(14, compact ? 2 : 9, 8, compact ? 2 : 9);
        snapshotLabel.Visibility = Narrow ? Visibility.Collapsed : Visibility.Visible;
        snapshotTime.Margin = new Thickness(Narrow ? 0 : 6, 0, 0, 0);
        schedule.Padding = Tiny ? new Thickness(7) : new Thickness(10, 7, 10, 7);
        footer.Margin = new Thickness(Tiny ? 12 : 16, 1, 6, compact ? 5 : 10);
        status.TextTrimming = TextTrimming.CharacterEllipsis;
        status.MaxWidth = Tiny ? 52 : Narrow ? 92 : 170;
        UpdateSnapshot();
        view.Content = Glyph(compact ? "\uE8FD" : "\uE80A", 15, White);
        var tip = compact ? "Detailed view" : "Compact view";
        view.ToolTip = tip;
        AutomationProperties.SetName(view, tip);
        scroll.ScrollToTop();
        if (save) Save();
    }

    void SetPin()
    {
        pin.Background = Color(Topmost ? "#3FFFFFFF" : "#00000000");
        pin.ToolTip = Topmost ? "Unpin window" : "Keep on top";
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
        var dialog = new Editor(this, "Refresh settings");
        if (!dialog.RefreshRate(settings.Seconds)) return;
        settings.Seconds = dialog.Seconds;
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
