using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static TokenMonitor.UI;
using Symbol = TokenMonitor.ToolbarGlyph.Symbol;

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
    readonly NinjaEffect ninjaEffect;
    internal bool NinjaVisible => ninjaEffect.Visible;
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

        menuButton = ToolbarGlyph.Control("More", ShowMenu);
        menuButton.Content = ToolbarGlyph.Draw(Symbol.More);
        refreshMode = ToolbarGlyph.Control("Toggle refresh", () =>
        {
            settings.ToggleRefresh();
            UpdateRate();
            Save();
        });
        refreshMode.PreviewMouseRightButtonUp += (_, e) => { e.Handled = true; Schedule(); };
        view = ToolbarGlyph.Control("Switch view", () => SetCompact(!settings.Compact));
        windowMode = ToolbarGlyph.Control("Window mode", CycleWindowMode);
        ninjaEffect = new NinjaEffect(this);
        ninjaTimer.Tick += (_, _) =>
        {
            ninjaTimer.Stop();
            if (!IsVisible || !settings.Ninja || settings.Pinned || MenuOpen) return;
            if (!IsEnabled || OwnedWindows.OfType<Window>().Any(w => w.IsVisible)
                || IsMouseCaptureWithin || (IsActive && Mouse.LeftButton == MouseButtonState.Pressed))
                ScheduleNinja();
            else
            {
                Hide();
                ninjaEffect.Play(settings, puff: true);
            }
        };
        IsVisibleChanged += (_, _) => ScheduleNinja();
        IsEnabledChanged += (_, _) => ScheduleNinja();
        UpdateWindowMode();
        refreshNow = ToolbarGlyph.Control("Refresh now (F5)", RefreshNow);
        refreshNow.Content = ToolbarGlyph.Draw(Symbol.Refresh);
        actions = Row(refreshNow, refreshMode, view, windowMode);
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
            ninjaEffect.Close();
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
        menuButton.Margin = new Thickness(0, 0, Narrow ? 2 : 6, 0);
        label.FontSize = stamp.FontSize = Narrow ? 11 : 12;
        foreach (var action in actions.Children.OfType<Button>().Append(menuButton))
            action.Width = action.Height = Narrow ? 24 : 30;
        header.Padding = new Thickness(Narrow ? 9 : 12, compact ? 6 : 8, Narrow ? 9 : 12, compact ? 1 : 2);
        view.Content = ToolbarGlyph.Draw(compact ? Symbol.List : Symbol.Grid);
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
        // Ninja floats like Pinned, but only Ninja has a dismissal timer.
        Topmost = settings.Pinned || settings.Ninja;
        windowMode.Content = ToolbarGlyph.Draw(settings.Ninja ? Symbol.Ninja : settings.Pinned ? Symbol.Pin : Symbol.Normal);
        windowMode.ToolTip = settings.Ninja ? "Ninja · On top for 3 seconds · Click to pin" :
            settings.Pinned ? "Pinned · Click for normal mode" : "Normal · Click for Ninja mode (3 seconds)";
        AutomationProperties.SetName(windowMode, "Window mode");
        AutomationProperties.SetHelpText(windowMode, (string)windowMode.ToolTip);
        ScheduleNinja();
    }

    void ScheduleNinja()
    {
        ninjaTimer.Stop();
        if (closed) return;
        ninjaEffect.Stop();
        if (settings.Ninja && !settings.Pinned && IsVisible && IsEnabled && !MenuOpen)
        {
            ninjaTimer.Start();
            ninjaEffect.Play(settings);
        }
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
        refreshMode.Content = ToolbarGlyph.Draw(auto ? Symbol.Auto : Symbol.Manual);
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
