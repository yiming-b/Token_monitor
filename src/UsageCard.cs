using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed class UsageCard : Border
{
    readonly Meter five = new("5 hours", "#0E9C83");
    readonly Meter week = new("Weekly", "#5770DB");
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
        title.Children.Add(Text(account.Label, 12, Muted));
        var header = new DockPanel();
        header.Children.Add(badge);
        header.Children.Add(Pair(title, Icon("\uE70F", $"Edit {account.Name}", edit)));

        meters.ColumnDefinitions.Add(new ColumnDefinition());
        meters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        meters.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(week, 2);
        meters.Children.Add(five);
        meters.Children.Add(week);
        var body = new StackPanel();
        body.Children.Add(header);
        body.Children.Add(meters);
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 9, 0, 0);
        body.Children.Add(note);
        if (account.Source == Source.Claude)
        {
            var open = Button(Row(Glyph("\uE8A7", 13, Blue), Text("  Open Claude Code", 13, Blue, true)),
                $"Open Claude Code for {account.Name}", () =>
                {
                    try { ClaudeCli.Open(account); }
                    catch (Exception e)
                    {
                        MessageBox.Show(Window.GetWindow(this), e is UsageException ? e.Message :
                            "Unable to start Claude Code. Check the Windows installation.", "Claude Code");
                    }
                });
            open.Margin = new Thickness(0, 9, 0, 0);
            open.Background = Color("#EAF1FF");
            open.HorizontalAlignment = HorizontalAlignment.Left;
            body.Children.Add(open);
        }
        Child = body;
        Render(null, null);
    }

    public void Render(Usage? data, string? error)
    {
        var now = DateTimeOffset.Now;
        var waiting = account.Source == Source.Claude && data == null;
        meters.Visibility = waiting ? Visibility.Collapsed : Visibility.Visible;
        five.Show(data?.FiveHour, now);
        week.Show(data?.Weekly, now);
        var stamp = data?.Observed.ToLocalTime().ToString("MMM d, h:mm:ss tt");
        string? message = error;
        if (data != null && error != null)
            message = $"Last reading {stamp}. {error}";
        else if (data != null && account.Source != Source.Codex)
            message = $"Snapshot · {stamp}";
        note.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        note.Foreground = Color(error == null || waiting ? Muted : Alert);
        note.Text = message ?? "";
    }

    sealed class Meter : StackPanel
    {
        readonly TextBlock value = Text("", 19, Ink, true);
        readonly TextBlock reset = Text("", 12, Muted);
        readonly Border bar = new() { CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left };
        readonly Border track;
        readonly string accent;
        double fraction;

        public Meter(string label, string accent)
        {
            this.accent = accent;
            Children.Add(Pair(Text(label, 13, Muted, true), value));
            track = Box(bar, "#E8EDF4", 4, new Thickness());
            track.Height = 7;
            track.Margin = new Thickness(0, 6, 0, 6);
            track.SizeChanged += (_, _) => bar.Width = track.ActualWidth * fraction;
            Children.Add(track);
            Children.Add(reset);
        }

        public void Show(Quota? quota, DateTimeOffset now)
        {
            bool expired = quota?.Expired(now) == true;
            if (expired) quota = null;
            fraction = (quota?.Remaining ?? 0) / 100;
            bar.Width = track.ActualWidth * fraction;
            bar.Background = Color(fraction <= .1 ? "#D95641" : fraction <= .25 ? "#DF931A" : accent);
            value.Text = quota?.Display ?? "—";
            value.Foreground = Color(quota?.Remaining <= 10 ? Alert : Ink);
            reset.ToolTip = quota?.Reset?.ToLocalTime().ToString("f");
            reset.Text = expired ? "Awaiting update" : quota == null ? "No reading" :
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
