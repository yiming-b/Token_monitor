using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed class MonitorWindow : Window
{
    readonly Settings settings;
    readonly TextBlock status = Text("Refresh now (F5)", 12, Muted);
    readonly TextBlock rate = Text("", 13, Muted, true);
    readonly TextBlock snapshotTime = Text("", 11, Muted, true);
    readonly TextBlock snapshotLabel = Text("Snapshot", 11, Muted);
    readonly StackPanel snapshot = new() { Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly Button pin, refresh;
    readonly StackPanel cards = new();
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
        public async Task Check()
        {
            try
            {
                data = await reader.ReadAsync(lifetime.Token);
                error = null;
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
    public MonitorWindow(Settings settings, string? settingsPath = null, bool lookupClaude = true)
    {
        this.lookupClaude = lookupClaude;
        this.settingsPath = settingsPath ?? Settings.FileName;
        this.settings = settings;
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
        var panel = Box(root, "#F3F6FA", 15, new Thickness());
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
        var actions = Row(pin,
            Icon("\uE921", "Minimize", () => WindowState = WindowState.Minimized, White),
            Icon("\uE8BB", "Close", Close, White));
        var title = Row(Logo(), Text(Title, 17, White, true));
        var header = Box(Pair(title, actions), Navy, 0, new Thickness(18, 11, 10, 11));
        header.CornerRadius = new CornerRadius(15, 15, 0, 0);
        header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        root.Children.Add(header);
        refresh = Icon("\uE72C", "Refresh now (F5)", () => _ = Refresh(), Blue);
        refresh.Background = Color("#E2EAF8");
        refresh.ToolTip = status;
        refresh.Margin = new Thickness(0, 0, 3, 0);
        cards.Margin = new Thickness(13, 12, 13, 0);
        var scroll = new ScrollViewer
        {
            Content = cards,
            MaxHeight = Math.Clamp(bounds.Height - 210, 152, 545),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        root.Children.Add(scroll);
        Drag = new CardDrag(scroll, cards, Reorder);
        var add = Button(Row(Glyph("\uE710", 13, White), Text("  Add account", 14, White, true)), "Add account", () => Edit(null));
        add.Background = Color(Blue);
        add.Padding = new Thickness(13, 7, 13, 7);
        add.HorizontalAlignment = HorizontalAlignment.Left;
        var schedule = Button(Row(Glyph("\uE823", 14), rate), "Refresh settings", Schedule);
        snapshotLabel.HorizontalAlignment = snapshotTime.HorizontalAlignment = HorizontalAlignment.Right;
        snapshot.Children.Add(snapshotLabel);
        snapshot.Children.Add(snapshotTime);
        var footer = Pair(add, Row(snapshot, refresh, schedule));
        footer.Margin = new Thickness(13, 2, 6, 13);
        root.Children.Add(footer);
        UpdateRate();
        Rebuild();

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F5) _ = Refresh();
            if (e.Key == Key.Escape) Drag.Cancel();
        };
        SizeChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal && Left >= bounds.Left && Left < bounds.Right &&
                Top >= bounds.Top && Top < bounds.Bottom && Top + ActualHeight > bounds.Bottom)
                Top = Math.Max(bounds.Top, bounds.Bottom - ActualHeight);
        };
        Loaded += (_, _) => { timer.Start(); _ = Refresh(); };
        timer.Tick += (_, _) =>
        {
            if (!busy && settings.Seconds != null && DateTimeOffset.UtcNow >= next) _ = Refresh();
            else if (DateTime.Now.Second % 15 == 0)
            {
                foreach (var entry in entries) entry.Draw();
                UpdateSnapshot();
            }
        };
        Closing += (_, _) =>
        {
            closed = true;
            Drag.Cancel();
            timer.Stop();
            foreach (var entry in entries) entry.Dispose();
            Save();
        };
    }

    void SetPin()
    {
        pin.Background = Color(Topmost ? "#39657B" : "#0015263C");
        pin.ToolTip = Topmost ? "Unpin window" : "Keep on top";
    }

    void Save()
    {
        settings.Left = RestoreBounds.IsEmpty ? Left : RestoreBounds.Left;
        settings.Top = RestoreBounds.IsEmpty ? Top : RestoreBounds.Top;
        try { settings.Save(settingsPath); }
        catch { MessageBox.Show($"Could not save settings to {settingsPath}.", Title); }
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
            cards.Children.Add(Box(Text("Add an account to track its usage.", 14, Muted), White, 10, new Thickness(18)));
        UpdateSnapshot();
    }

    internal void UpdateSnapshot()
    {
        var readings = entries.Select(e => e.Card).Where(c => c.SnapshotTime.HasValue)
            .OrderBy(c => c.SnapshotTime).ToList();
        snapshot.Visibility = readings.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (readings.Count == 0) return;
        var oldest = readings[0].SnapshotTime!.Value.ToLocalTime();
        snapshotLabel.Text = readings.Count > 1 ? "Oldest" : "Snapshot";
        snapshotTime.Text = oldest.ToString(oldest.Date == DateTime.Today ? "HH:mm:ss" : "MMM d HH:mm");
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
        next = DateTimeOffset.UtcNow.AddSeconds(settings.Seconds ?? 0);
    }

    async Task Refresh()
    {
        if (busy) { pending = true; return; }
        busy = true;
        refresh.IsEnabled = false;
        status.Text = "Checking…";
        var started = DateTimeOffset.UtcNow;
        await Task.WhenAll(entries.Select(e => e.Check()).ToArray());
        if (closed) return;
        busy = false;
        UpdateSnapshot();
        refresh.IsEnabled = true;
        status.Text = entries.Count == 0 ? "Refresh now (F5)" : $"Refresh now (F5) · Checked {DateTime.Now:HH:mm:ss}";
        next = started.AddSeconds(settings.Seconds ?? 0);
        if (pending) { pending = false; await Refresh(); }
    }
}
