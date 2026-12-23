using System.Windows;
using System.Windows.Controls;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed partial class Editor : Window
{
    readonly StackPanel body = new() { Margin = new Thickness(22, 16, 22, 20) };
    readonly TextBlock error = Text("", 13, Alert);
    Button save;
    Button? removeButton;
    DockPanel? footer;
    public Account? Result { get; private set; }

    public Editor(Window owner, string title)
    {
        Owner = owner;
        Title = title;
        Background = Color(Paper);
        Foreground = Color(Ink);
        Width = 444;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        ShowInTaskbar = false;
        Content = body;
        error.TextWrapping = TextWrapping.Wrap;
        error.Margin = new Thickness(0, 10, 0, 0);
        error.Visibility = Visibility.Collapsed;
        save = SaveButton();
    }

    static Button SaveButton()
    {
        var save = Button("Save", "Save changes", () => { });
        save.Background = Color(Primary);
        save.Foreground = Color(White);
        save.Width = 82;
        save.IsDefault = true;
        return save;
    }

    void Field(string label, Control control)
    {
        var text = Text(label, 13, Muted, true);
        text.Margin = new Thickness(0, 10, 0, 5);
        body.Children.Add(text);
        control.Padding = new Thickness(7, 6, 7, 6);
        System.Windows.Automation.AutomationProperties.SetName(control, label);
        body.Children.Add(control);
    }

    void Finish(Action? remove = null)
    {
        var cancel = Button("Cancel", "Cancel", Close);
        cancel.IsCancel = true;
        cancel.Margin = new Thickness(0, 0, 6, 0);
        var buttons = footer = Pair(new Border(), Row(cancel, save));
        if (remove != null)
        {
            var delete = removeButton = Button("Remove", "Remove account", remove);
            delete.Foreground = Color(Alert);
            delete.HorizontalAlignment = HorizontalAlignment.Left;
            buttons.Children.Add(delete);
        }
        buttons.Margin = new Thickness(0, 18, 0, 0);
        body.Children.Add(error);
        body.Children.Add(buttons);
    }

    void Warn(string message)
    {
        error.Text = message;
        error.Visibility = Visibility.Visible;
    }

    public string? DownloadUpdate(WindowsRelease release)
    {
        PrepareWindow();
        body.Children.Add(Text($"Downloading Token Monitor {release.Number}", 16, Ink, true));
        body.Children.Add(Hint("The installer will open after the download is verified."));
        body.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 5, Margin = new Thickness(0, 14, 0, 12) });
        var cancel = Button("Cancel", "Cancel download", Close);
        cancel.HorizontalAlignment = HorizontalAlignment.Right;
        cancel.IsCancel = true;
        body.Children.Add(cancel);
        var stop = new CancellationTokenSource();
        Exception? failure = null;
        string? package = null;
        Closed += (_, _) => stop.Cancel();
        Loaded += async (_, _) =>
        {
            try
            {
                var file = await release.DownloadAsync(stop.Token);
                if (stop.IsCancellationRequested) WindowsRelease.Cleanup(file);
                else package = file;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            catch (Exception ex) { failure = ex; }
            finally
            {
                if (IsVisible) Close();
                stop.Dispose();
            }
        };
        ShowDialog();
        if (failure != null) throw new IOException("Download failed.", failure);
        return package;
    }

    public void Feedback(Action openIssues)
    {
        PrepareWindow();
        const string email = "yiming.bian1217@gmail.com";
        body.Children.Add(Text("Have a suggestion or found a bug?", 18, Ink, true));
        body.Children.Add(Hint("Send an email to"));
        var address = new TextBox
        {
            IsReadOnly = true, Text = email, Background = Color(Surface), Foreground = Color(Ink),
            Padding = new Thickness(8), BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center
        };
        var copy = Button("Copy email", "Copy email", () => { });
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(email); copy.Content = "Copied"; }
            catch (System.Runtime.InteropServices.COMException) { address.Focus(); address.SelectAll(); }
        };
        body.Children.Add(Pair(address, copy));
        var hint = Hint("Or leave a comment on a GitHub issue or open a new one. GitHub comments are public.");
        hint.Margin = new Thickness(0, 18, 0, 12);
        body.Children.Add(hint);
        var done = Button("Done", "Done", Close);
        done.IsCancel = true;
        done.IsDefault = true;
        done.Background = Color(Primary);
        done.Foreground = Color(White);
        var github = Button("Open GitHub Issues", "Open GitHub Issues", openIssues);
        github.HorizontalAlignment = HorizontalAlignment.Left;
        body.Children.Add(Pair(github, done));
        ShowDialog();
    }

    void PrepareWindow()
    {
        Content = null;
        MaxHeight = SystemParameters.WorkArea.Height - 32;
        Content = new ScrollViewer
        {
            Content = body, Background = Background,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
    }

    public bool Configure(Settings settings)
    {
        PrepareWindow();
        var interval = settings.Seconds;
        body.Children.Add(Text("Appearance", 17, Ink, true));
        var theme = new ComboBox { ItemsSource = Enum.GetValues<WindowTheme>(), SelectedItem = settings.Theme };
        var colors = new ComboBox
        {
            ItemsSource = new[] { "Match theme", "Ocean", "Meadow", "Berry" },
            SelectedIndex = (int)settings.MeterColors
        };
        void Option(string name, Control input, UIElement? accessory = null)
        {
            var label = Text(name, 14, Ink);
            label.Width = 144;
            input.Width = accessory == null ? 226 : 146;
            input.Padding = new Thickness(7, 5, 7, 5);
            System.Windows.Automation.AutomationProperties.SetName(input, name);
            var field = Row(label, input);
            if (accessory != null) field.Children.Add(accessory);
            field.Margin = new Thickness(0, 12, 0, 0);
            body.Children.Add(field);
        }
        Option("Theme", theme);
        var shortBar = new Border { Width = 30, Height = 8, Margin = new Thickness(9, 0, 0, 0), CornerRadius = new(4) };
        var longBar = new Border { Width = 30, Height = 8, Margin = new Thickness(8, 0, 0, 0), CornerRadius = new(4) };
        Option("Meter colors", colors, Row(shortBar, longBar));
        void Swatches()
        {
            var pair = Themes.MeterPalette((WindowTheme)theme.SelectedItem, (MeterColors)colors.SelectedIndex);
            shortBar.Background = Color(pair.Short);
            longBar.Background = Color(pair.Long);
        }
        theme.SelectionChanged += (_, _) => Swatches();
        colors.SelectionChanged += (_, _) => Swatches();
        Swatches();
        var transparency = new Slider
        {
            Minimum = 0, Maximum = 60, Value = settings.Transparency, TickFrequency = 5, IsSnapToTickEnabled = true
        };
        var amount = Text($"{settings.Transparency}%", 14, Ink, true);
        amount.Width = 76;
        amount.TextAlignment = TextAlignment.Right;
        transparency.ValueChanged += (_, _) => amount.Text = $"{transparency.Value:0}%";
        Option("Transparency", transparency, amount);
        var clock = new ComboBox { ItemsSource = new[] { "24-hour", "12-hour" }, SelectedIndex = settings.TwelveHour ? 1 : 0 };
        Option("Clock", clock);
        var reset = Button("Reset appearance", "Reset appearance", () =>
        {
            theme.SelectedItem = WindowTheme.Light;
            colors.SelectedIndex = 0;
            transparency.Value = 15;
            clock.SelectedIndex = 0;
        });
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        reset.Padding = new Thickness(0, 7, 0, 7);
        body.Children.Add(reset);
        body.Children.Add(new Border { Background = Color(Edge), Height = 1, Margin = new Thickness(0, 10, 0, 14) });
        body.Children.Add(Text("Refresh", 17, Ink, true));
        var manual = new RadioButton
        {
            Content = "Manual only",
            IsChecked = interval == null,
            Margin = new Thickness(0, 6, 0, 12)
        };
        var auto = new RadioButton { Content = "Automatically refresh every", IsChecked = interval != null };
        manual.Foreground = auto.Foreground = Color(Ink);
        body.Children.Add(manual);
        body.Children.Add(auto);
        var value = new TextBox { Text = (interval ?? settings.AutoSeconds).ToString(), Width = 100, Padding = new Thickness(6), MaxLength = 8 };
        var unit = new ComboBox
        {
            ItemsSource = new[] { "seconds", "minutes" },
            SelectedIndex = 0,
            Width = 120,
            Padding = new Thickness(6),
            Margin = new Thickness(8, 0, 0, 0)
        };
        var row = Row(value, unit);
        row.Margin = new Thickness(17, 10, 0, 8);
        body.Children.Add(row);
        body.Children.Add(Text("Choose an interval from 1 second to 1 hour.", 13, Muted));
        var startup = new CheckBox
        {
            Content = "Check for updates on startup", Foreground = Color(Ink),
            IsChecked = settings.CheckOnStartup, Margin = new Thickness(0, 18, 0, 0)
        };
        body.Children.Add(startup);
        save.Click += (_, _) =>
        {
            var seconds = Settings.Interval(value.Text, unit.SelectedIndex == 1);
            if (seconds == null) { Warn("Enter 1–3600 whole seconds or 1–60 whole minutes."); return; }
            settings.AutoSeconds = seconds.Value;
            settings.Seconds = auto.IsChecked == true ? seconds : null;
            settings.Theme = (WindowTheme)theme.SelectedItem;
            settings.MeterColors = (MeterColors)colors.SelectedIndex;
            settings.Transparency = (int)transparency.Value;
            settings.CheckOnStartup = startup.IsChecked == true;
            settings.TwelveHour = clock.SelectedIndex == 1;
            DialogResult = true;
        };
        Finish();
        return ShowDialog() == true;
    }
}
