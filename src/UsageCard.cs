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
    readonly Button pencil;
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
        Background = Color(White);
        Padding = new Thickness(15, 13, 15, 14);
        Margin = new Thickness(0, 0, 0, 10);
        BorderBrush = Color("#DEE5EF");
        BorderThickness = new Thickness(1);

        var badge = Avatar.Badge(account.Source, account.Photo);
        badge.Margin = new Thickness(0, 0, 10, 0);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        provider.TextTrimming = TextTrimming.CharacterEllipsis;
        var title = new StackPanel();
        title.Children.Add(name);
        title.Children.Add(provider);
        var header = new DockPanel();
        header.Children.Add(badge);
        pencil = Icon("\uE70F", $"Edit {account.Name}", edit);
        header.Children.Add(Pair(title, pencil));
        void UpdatePencil()
        {
            // Reserve the space so hovering never changes the name's width.
            bool visible = IsMouseOver || pencil.IsKeyboardFocused;
            pencil.Opacity = visible ? 1 : 0;
            pencil.IsHitTestVisible = visible;
        }
        MouseEnter += (_, _) => UpdatePencil();
        MouseLeave += (_, _) => UpdatePencil();
        pencil.IsKeyboardFocusedChanged += (_, _) => UpdatePencil();
        UpdatePencil();

        meters.ColumnDefinitions.Add(new ColumnDefinition());
        meters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        meters.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(second, 2);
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
            body.Children.Add(launcher);
        }
        Child = body;
        Render(null, null);
    }

    public void Render(Usage? data, string? error, LoginInfo? identity = null)
    {
        var now = DateTimeOffset.Now;
        name.Text = account.DisplayName(identity?.Login);
        name.ToolTip = $"{DisplayName}\nDrag to reorder";
        pencil.ToolTip = $"Edit {DisplayName}";
        AutomationProperties.SetName(pencil, $"Edit {DisplayName}");
        DetectedTier = data?.Plan is { Length: > 0 } plan && plan != "unknown" ? plan : identity?.Tier;
        provider.Text = account.Subtitle(DetectedTier);
        provider.ToolTip = provider.Text;
        SnapshotTime = account.Source == Source.Claude ? data?.Observed : null;
        var count = data?.Windows.Count ?? 0;
        meters.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(first, count == 1 ? 3 : 1);
        second.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (count > 0) first.Show(data!.Windows[0], now);
        if (count > 1) second.Show(data!.Windows[1], now);
        if (launcher != null)
            launcher.Visibility = count == 0 && error != null ? Visibility.Visible : Visibility.Collapsed;
        var stamp = data?.Observed.ToLocalTime().ToString("MMM d, h:mm:ss tt");
        string? message = data == null && error == null ? "Checking usage…" : error;
        if (data != null && error != null && account.Source != Source.Claude)
            message = $"Last reading {stamp}. {error}";
        else if (data != null && account.IsFile)
            message = $"Snapshot · {stamp}";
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
            track = Box(bar, "#E8EDF4", 4, new Thickness());
            track.Height = 7;
            track.Margin = new Thickness(0, 6, 0, 6);
            track.SizeChanged += (_, _) => bar.Width = track.ActualWidth * fraction;
            Children.Add(track);
            Children.Add(reset);
        }

        public void Show(Quota quota, DateTimeOffset now)
        {
            label.Text = quota.Label;
            var accent = quota.Minutes >= 10080 ? "#5770DB" : "#0E9C83";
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
