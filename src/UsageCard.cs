using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed class UsageCard : Border
{
    readonly Meter first = new();
    readonly Meter second = new();
    readonly Button? launcher;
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
        var name = Text(account.Name, 16, Ink, true);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.ToolTip = $"{account.Name}\n{account.Location}";
        var title = new StackPanel();
        title.Children.Add(name);
        title.Children.Add(provider);
        var header = new DockPanel();
        header.Children.Add(badge);
        header.Children.Add(Pair(title, Icon("\uE70F", $"Edit {account.Name}", edit)));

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

    public void Render(Usage? data, string? error)
    {
        var now = DateTimeOffset.Now;
        provider.Text = data?.Plan is { Length: > 0 } plan && plan != "unknown"
            ? $"{account.Label} · {System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(plan.Replace('_', ' '))}"
            : account.Label;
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
        if (data != null && error != null)
            message = $"Last reading {stamp}. {error}";
        else if (data != null && account.Source != Source.Codex)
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
