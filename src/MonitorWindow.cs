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
    readonly StackPanel actions;
    readonly Button refreshMode, refreshNow, view, windowMode;
    Settings? appearancePreview;
    readonly TextBlock stamp = Text("", 12, Ink, true);
    readonly TextBlock label = Text("Last refresh", 12, Muted);
    DateTime? lastRefresh;
    bool Narrow => settings.Compact && cards.Columns < 3;
    public bool TrayMode { get; set; }
    internal bool HasCustomPosition => settings.CustomPosition && settings.Left != null && settings.Top != null;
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
        public async Task<bool> Check(bool force)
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
            return !lifetime.IsCancellationRequested && error == null && data != null;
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
        Left = HasCustomPosition ? settings.Left!.Value : bounds.Right - Width - 16;
        Top = HasCustomPosition ? settings.Top!.Value : bounds.Top + 24;
        var root = new StackPanel();
        var panel = Box(root, Paper, 24, new Thickness());
        panel.Background = Themes.PanelGlass;
        panel.BorderBrush = Themes.Rim;
        panel.BorderThickness = new Thickness(1);
        panel.Margin = new Thickness(9);
        panel.Effect = new DropShadowEffect { ShadowDepth = 2, BlurRadius = 16, Opacity = .16 };
        Content = panel;

        menuButton = Icon("\uE712", "More", ShowMenu, Ink);
        refreshMode = Icon("", "Toggle refresh", () =>
        {
            settings.ToggleRefresh();
            UpdateRate();
            Save();
        }, Ink);
        refreshMode.PreviewMouseRightButtonUp += (_, e) => { e.Handled = true; Schedule(); };
        view = Icon("", "Switch view", () => SetCompact(!settings.Compact), Ink);
        windowMode = Icon("", "Window mode", CycleWindowMode, Ink);
        ninjaTimer.Tick += (_, _) =>
        {
            ninjaTimer.Stop();
            if (!IsVisible || !settings.Ninja || Topmost || MenuOpen) return;
            if (!IsEnabled || OwnedWindows.OfType<Window>().Any(w => w.IsVisible)
                || Mouse.LeftButton == MouseButtonState.Pressed || Mouse.Captured != null)
                ScheduleNinja();
            else Hide();
        };
        IsVisibleChanged += (_, _) => ScheduleNinja();
        IsEnabledChanged += (_, _) => ScheduleNinja();
        UpdateWindowMode();
        refreshNow = Icon("\uE72C", "Refresh now (F5)", RefreshNow, Ink);
        actions = Row(refreshMode, refreshNow, view, windowMode);
        stamp.Margin = new Thickness(5, 0, 0, 0);
        var title = Row(menuButton, label, stamp);
        header = Box(Pair(title, actions), "#00000000", 0, new Thickness());
        SetupDragging();
        root.Children.Add(header);
        scroll = new ScrollViewer
        {
            Content = cards,
            MaxHeight = Math.Clamp(bounds.Height - 210, 152, 545),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        root.Children.Add(scroll);
        Drag = new CardDrag(scroll, cards, Reorder);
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
        Loaded += (_, _) => StartTracking();
        timer.Tick += (_, _) =>
        {
            if (!busy && settings.Seconds != null && DateTimeOffset.UtcNow >= next) _ = Refresh();
            else if (DateTime.Now.Second % 15 == 0)
            {
                foreach (var entry in entries) entry.Draw();
            }
        };
        Closed += (_, _) =>
        {
            closed = true;
            ninjaTimer.Stop();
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
        Width = compact ? Math.Max(266, 36 + 122 * cards.Columns) : 404;
        menuButton.Width = menuButton.Height = Narrow ? 23 : 29;
        menuButton.Margin = new Thickness(0, 0, Narrow ? 2 : 6, 0);
        label.FontSize = stamp.FontSize = Narrow ? 11 : 12;
        foreach (var action in actions.Children.OfType<Button>())
            action.Width = action.Height = Narrow ? 24 : 30;
        header.Padding = new Thickness(Narrow ? 9 : 12, compact ? 6 : 8, Narrow ? 9 : 12, compact ? 1 : 2);
        view.Content = Glyph(compact ? "\uE8FD" : "\uE80A", 15, Ink);
        var tip = compact ? "Detailed view" : "Compact view";
        view.ToolTip = tip;
        AutomationProperties.SetName(view, tip);
        scroll.ScrollToTop();
        if (save) Save();
    }

    internal void CycleWindowMode()
    {
        if (settings.Ninja) { settings.Ninja = false; settings.Pinned = true; }
        else if (settings.Pinned) settings.Pinned = false;
        else settings.Ninja = true;
        UpdateWindowMode();
        Save();
    }

    void UpdateWindowMode()
    {
        Topmost = settings.Pinned;
        windowMode.Content = settings.Ninja ? new System.Windows.Shapes.Path
        {
            Fill = Color(Ink),
            Data = System.Windows.Media.Geometry.Parse(
                "F0 M0,8.5 A8.5,8.5 0 1 1 17,8.5 A8.5,8.5 0 1 1 0,8.5 Z " +
                "M4.5,6 H12.5 A2.5,2.5 0 0 1 12.5,11 H4.5 A2.5,2.5 0 0 1 4.5,6 Z " +
                "M4.5,8.5 a1,1 0 1 1 2,0 a1,1 0 1 1 -2,0 Z M10.5,8.5 a1,1 0 1 1 2,0 a1,1 0 1 1 -2,0 Z")
        } : Topmost
            ? Glyph("\uE718", 16, Ink)
            : new System.Windows.Shapes.Rectangle
            {
                Stroke = Color(Ink), StrokeThickness = 1.5, RadiusX = 2, RadiusY = 2, Width = 16, Height = 12
            };
        windowMode.ToolTip = settings.Ninja ? "Ninja · Click to pin" :
            Topmost ? "Pinned · Click for normal mode" : "Normal · Click for Ninja mode (3 seconds)";
        AutomationProperties.SetName(windowMode, "Window mode");
        AutomationProperties.SetHelpText(windowMode, (string)windowMode.ToolTip);
        ScheduleNinja();
    }

    void ScheduleNinja()
    {
        ninjaTimer.Stop();
        if (settings.Ninja && !Topmost && IsVisible && IsEnabled && !MenuOpen && !closed)
            ninjaTimer.Start();
    }

    void SetupDragging()
    {
        Point origin = default, start = default;
        bool moved = false;
        header.MouseLeftButtonDown += (_, e) =>
        {
            origin = PointToScreen(e.GetPosition(this));
            start = new Point(Left, Top);
            moved = false;
            header.CaptureMouse();
        };
        header.MouseMove += (_, e) =>
        {
            if (!header.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
            var delta = PointToScreen(e.GetPosition(this)) - origin;
            if (!moved && delta.Length < SystemParameters.MinimumHorizontalDragDistance) return;
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
            moved = true;
            MovePanel(start.X + delta.X / dpi.DpiScaleX, start.Y + delta.Y / dpi.DpiScaleY);
        };
        header.MouseLeftButtonUp += (_, _) => { if (header.IsMouseCaptured) header.ReleaseMouseCapture(); };
        header.LostMouseCapture += (_, _) => { if (moved) { moved = false; Save(); } };
    }

    internal void MovePanel(double x, double y)
    {
        settings.CustomPosition = true;
        settings.Left = Left = x;
        settings.Top = Top = y;
    }

    internal void ResetPosition()
    {
        settings.CustomPosition = false;
        settings.Left = settings.Top = null;
        Save();
    }

    void Save()
    {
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
        UpdateStamp();
    }

    internal void UpdateStamp(DateTime? completed = null)
    {
        lastRefresh = completed ?? lastRefresh;
        stamp.Text = (appearancePreview ?? settings).Time(lastRefresh);
        stamp.ToolTip = "Last successful refresh · F5 to refresh now";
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
        void Preview(Settings draft)
        {
            appearancePreview = draft;
            Themes.Apply(draft.Theme, draft.MeterColors, draft.Transparency);
            UpdateStamp();
        }
        try
        {
            if (!dialog.Configure(settings, Preview)) return;
        }
        finally
        {
            // Configure commits the draft only on Save. Cancel, Escape and
            // closing the dialog all restore the original, still-live panel.
            appearancePreview = null;
            Themes.Apply(settings.Theme, settings.MeterColors, settings.Transparency);
            UpdateStamp();
        }
        UpdateRate();
        Save();
    }

    void UpdateRate()
    {
        var auto = settings.Seconds != null;
        refreshNow.Visibility = auto ? Visibility.Collapsed : Visibility.Visible;
        refreshMode.Content = auto ? Glyph("\uE823", 15, Ink) : new System.Windows.Shapes.Path
        {
            Width = 16, Height = 16, Stroke = Color(Ink), StrokeThickness = 1.9,
            StrokeStartLineCap = System.Windows.Media.PenLineCap.Round,
            StrokeEndLineCap = System.Windows.Media.PenLineCap.Round,
            Data = System.Windows.Media.Geometry.Parse("M2,2 V14 M8,2 V14 M14,2 V14 M2,8 H14")
        };
        refreshMode.ToolTip = (auto ? "Auto · Switch to manual" : "Manual · Switch to auto") + ". Right-click for Settings.";
        AutomationProperties.SetHelpText(refreshMode, (string)refreshMode.ToolTip);
        next = DateTimeOffset.UtcNow.AddSeconds(settings.Seconds ?? 0);
    }

    async Task Refresh(bool force = false)
    {
        if (busy) { pending = true; return; }
        busy = true;
        var started = DateTimeOffset.UtcNow;
        var results = await Task.WhenAll(entries.Select(e => e.Check(force)).ToArray());
        if (closed) return;
        busy = false;
        if (results.Any(ok => ok)) UpdateStamp(DateTime.Now);
        next = started.AddSeconds(settings.Seconds ?? 0);
        if (pending) { pending = false; await Refresh(true); }
    }
}
