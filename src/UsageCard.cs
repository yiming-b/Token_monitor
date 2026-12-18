using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed class UsageCard : Border
{
    readonly Meter first = new();
    readonly Meter second = new();
    readonly Button? launcher;
    readonly object? fullLauncher;
    readonly Button pencil;
    readonly Border badge;
    bool compact;
    Usage? reading;
    string? problem;
    LoginInfo? login;
    readonly TextBlock name = Text("", 16, Ink, true);
    public string DisplayName => name.Text;
    public string? DetectedTier { get; private set; }
    public DateTimeOffset? SnapshotTime { get; private set; }
    readonly TextBlock provider = Text("", 12, Muted);
    readonly TextBlock note = Text("", 12, Muted);
    readonly Grid meters = new() { Margin = new Thickness(0, 14, 0, 0) };
    readonly Account account;

    public UsageCard(Account account, Action edit)
    {
        this.account = account;
        CornerRadius = new CornerRadius(12);
        Background = Color(Surface);
        BorderBrush = Color(Edge);
        BorderThickness = new Thickness(1);

        badge = Avatar.Badge(account.Source, account.Photo);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        provider.TextTrimming = TextTrimming.CharacterEllipsis;
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.Children.Add(badge);
        header.Children.Add(name);
        Grid.SetColumn(provider, 1);
        header.Children.Add(provider);
        pencil = Icon("\uE70F", $"Edit {account.Name}", edit);
        Grid.SetColumn(pencil, 2);
        header.Children.Add(pencil);
        MouseEnter += (_, _) => UpdatePencil();
        MouseLeave += (_, _) => UpdatePencil();
        pencil.IsKeyboardFocusedChanged += (_, _) => UpdatePencil();
        UpdatePencil();

        meters.ColumnDefinitions.Add(new ColumnDefinition());
        meters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        meters.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(second, 2);
        meters.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        meters.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        meters.Children.Add(first);
        meters.Children.Add(second);
        var body = new StackPanel();
        body.Children.Add(header);
        body.Children.Add(meters);
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 9, 0, 0);
        body.Children.Add(note);
        if (account.Source == Source.Claude)
        {
            launcher = ClaudeButton(account);
            fullLauncher = launcher.Content;
            body.Children.Add(launcher);
        }
        Child = body;
        SetCompact(false);
    }

    void UpdatePencil()
    {
        bool visible = IsMouseOver || pencil.IsKeyboardFocused;
        pencil.Opacity = visible ? 1 : 0;
        pencil.IsHitTestVisible = visible;
        provider.Opacity = compact && visible ? 0 : 1;
    }

    public void SetCompact(bool value)
    {
        compact = value;
        Cursor = value ? System.Windows.Input.Cursors.SizeAll : System.Windows.Input.Cursors.SizeNS;
        Padding = value ? new Thickness(9, 7, 9, 7) : new Thickness(15, 13, 15, 14);
        Margin = value ? new Thickness(4) : new Thickness(0, 0, 0, 10);
        badge.Width = badge.Height = value ? 25 : 38;
        badge.Margin = new Thickness(0, 0, value ? 4 : 10, 0);
        pencil.Width = pencil.Height = value ? 24 : 32;
        Grid.SetRowSpan(pencil, value ? 1 : 2);
        Grid.SetRowSpan(badge, value ? 1 : 2);
        Grid.SetRow(name, value ? 1 : 0);
        Grid.SetColumn(name, value ? 0 : 1);
        Grid.SetColumnSpan(name, value ? 3 : 1);
        name.FontSize = value ? 12 : 16;
        note.FontSize = value ? 11 : 12;
        note.Margin = new Thickness(0, value ? 5 : 9, 0, 0);
        name.Margin = new Thickness(0, value ? 2 : 0, 0, 0);
        Grid.SetRow(provider, value ? 0 : 1);
        Grid.SetColumnSpan(provider, value ? 2 : 1);
        provider.FontSize = value ? 11 : 12;
        provider.TextAlignment = value ? TextAlignment.Right : TextAlignment.Left;
        meters.Margin = new Thickness(0, value ? 4 : 14, 0, 0);
        Grid.SetColumn(second, value ? 0 : 2);
        Grid.SetColumnSpan(second, value ? 3 : 1);
        Grid.SetRow(second, value ? 1 : 0);
        second.Margin = new Thickness(0, value ? 3 : 0, 0, 0);
        if (launcher != null)
        {
            launcher.Content = value ? Text("Open Claude", 11, Blue, true) : fullLauncher;
            launcher.Padding = value ? new Thickness(7, 4, 7, 4) : new Thickness(10, 7, 10, 7);
            launcher.Margin = new Thickness(0, value ? 3 : 9, 0, 0);
        }
        UpdatePencil();
        Render(reading, problem, login);
    }

    public void Render(Usage? data, string? error, LoginInfo? identity = null)
    {
        (reading, problem, login) = (data, error, identity);
        var now = DateTimeOffset.Now;
        name.Text = account.DisplayName(identity?.Login);
        name.ToolTip = compact ? null : $"{DisplayName}\nDrag to reorder";
        pencil.ToolTip = $"Edit {DisplayName}";
        AutomationProperties.SetName(pencil, $"Edit {DisplayName}");
        DetectedTier = data?.Plan is { Length: > 0 } plan && plan != "unknown" ? plan : identity?.Tier;
        var subtitle = account.Subtitle(DetectedTier);
        provider.Text = compact ? account.TierLabel(DetectedTier) ?? "" : subtitle;
        provider.ToolTip = compact ? null : subtitle;
        SnapshotTime = account.Source == Source.Claude ? data?.Observed : null;
        var count = data?.Windows.Count ?? 0;
        meters.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(first, compact || count == 1 ? 3 : 1);
        second.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (count > 0) first.Show(data!.Windows[0], now, compact, count == 1);
        if (count > 1) second.Show(data!.Windows[1], now, compact, false);
        if (launcher != null)
            launcher.Visibility = count == 0 && error != null ? Visibility.Visible : Visibility.Collapsed;
        var stamp = data?.Observed.ToLocalTime().ToString("MMM d, h:mm:ss tt");
        string? message = data == null && error == null ? "Checking usage…" : error;
        if (data != null && error != null && account.Source != Source.Claude)
            message = $"Last reading {stamp}. {error}";
        else if (data != null && account.IsFile)
            message = $"Snapshot · {stamp}";
        ToolTip = null;
        if (compact)
        {
            var lines = new List<string> { DisplayName, subtitle };
            if (data != null)
                foreach (var quota in data.Windows)
                {
                    string value = quota.Expired(now) ? "Awaiting update" : $"{quota.Display} remaining";
                    lines.Add($"{quota.Label} · {value}" + (quota.Reset is { } time ? $" · Resets {time.ToLocalTime():MMM d, HH:mm}" : ""));
                }
            if (message != null) lines.Add(message);
            ToolTip = string.Join("\n", lines);
            if (count > 0) message = null;
            else if (error != null) message = launcher == null ? "Unavailable" : "No reading";
        }
        BorderBrush = Color(compact && error != null ? Alert : Edge);
        note.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        note.Foreground = Color(error == null || (launcher != null && count == 0) ? Muted : Alert);
        note.Text = message ?? "";
    }

    sealed class Meter : StackPanel
    {
        readonly TextBlock value = Text("", 19, Ink, true);
        readonly TextBlock reset = Text("", 12, Muted);
        readonly Border bar = new() { CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left };
        readonly Border track;
        readonly TextBlock label = Text("", 13, Muted, true);
        double fraction;

        public Meter()
        {
            Children.Add(Pair(label, value));
            track = Box(bar, Track, 4, new Thickness());
            track.Height = 7;
            track.Margin = new Thickness(0, 6, 0, 6);
            track.SizeChanged += (_, _) => bar.Width = track.ActualWidth * fraction;
            Children.Add(track);
            Children.Add(reset);
        }

        public void Show(Quota quota, DateTimeOffset now, bool compact, bool single)
        {
            label.Text = compact ? quota.ShortLabel : quota.Label;
            label.FontSize = compact ? 11 : 13;
            value.FontSize = compact ? (single ? 18 : 12) : 19;
            track.Height = compact ? (single ? 6 : 4) : 7;
            track.Margin = compact ? new Thickness(0, single ? 4 : 1, 0, 0) : new Thickness(0, 6, 0, 6);
            reset.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            var accent = quota.Minutes >= 10080 ? LongBar : ShortBar;
            bool expired = quota.Expired(now);
            fraction = expired ? 0 : quota.Remaining / 100;
            bar.Width = track.ActualWidth * fraction;
            bar.Background = Color(fraction <= .1 ? "#D95641" : fraction <= .25 ? "#DF931A" : accent);
            value.Text = expired ? "—" : quota.Display;
            value.Foreground = Color(!expired && quota.Remaining <= 10 ? Alert : Ink);
            reset.ToolTip = quota.Reset?.ToLocalTime().ToString("f");
            reset.Text = expired ? "Awaiting update" :
                quota.Reset is { } time ? "Resets in " + Until(time - now) : "Reset unknown";
        }

        static string Until(TimeSpan span)
        {
            int minutes = (int)Math.Ceiling(span.TotalMinutes);
            return minutes switch
            {
                >= 1440 => $"{minutes / 1440}d {minutes / 60 % 24}h",
                >= 60 => $"{minutes / 60}h {minutes % 60}m",
                _ => $"{minutes}m"
            };
        }
    }
}
