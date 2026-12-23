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
        // An update can arrive at startup before the tray panel has a window handle.
        if (owner.IsLoaded) Owner = owner;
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

    public string? UpdatePackage(Func<Task<WindowsRelease>> lookup, Action openReleases)
    {
        PrepareWindow();
        var heading = Text("Checking for updates", 16, Ink, true);
        var detail = Hint($"Installed version: {WindowsRelease.Current}");
        var progress = new ProgressBar { IsIndeterminate = true, Height = 5, Margin = new Thickness(0, 14, 0, 0) };
        var stop = new CancellationTokenSource();
        string? package = null;
        var cancel = Button("Cancel", "Cancel", Close);
        cancel.IsCancel = true;
        var download = Button("Download and open", "Download and open", () => { });
        var releases = Button("Open GitHub Releases", "Open GitHub Releases", () => { Close(); openReleases(); });
        download.Visibility = releases.Visibility = Visibility.Collapsed;
        cancel.Margin = new Thickness(0, 0, 6, 0);
        var buttons = Row(cancel, download, releases);
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        buttons.Margin = new Thickness(0, 16, 0, 0);
        body.Children.Add(heading);
        body.Children.Add(detail);
        body.Children.Add(progress);
        body.Children.Add(buttons);

        void Failure(string message)
        {
            if (!IsVisible) return;
            heading.Text = message;
            detail.Text = "Try again later or download the installer from GitHub.";
            progress.Visibility = Visibility.Collapsed;
            releases.Visibility = Visibility.Visible;
        }

        Closed += (_, _) => { stop.Cancel(); stop.Dispose(); };
        Loaded += async (_, _) =>
        {
            WindowsRelease latest;
            try { latest = await lookup(); }
            catch { Failure("Couldn’t check for updates"); return; }
            if (!IsVisible) return;
            progress.Visibility = Visibility.Collapsed;
            if (latest.Number <= WindowsRelease.Current)
            {
                heading.Text = "You’re up to date";
                cancel.Content = cancel.ToolTip = "Done";
                System.Windows.Automation.AutomationProperties.SetName(cancel, "Done");
                return;
            }
            heading.Text = $"Token Monitor {latest.Number} is available";
            detail.Text = "Save the verified package in Downloads and open Windows Installer? Installation closes the running copy and starts the new version.";
            download.Visibility = Visibility.Visible;
            download.Click += async (_, _) =>
            {
                download.Visibility = Visibility.Collapsed;
                heading.Text = $"Downloading Token Monitor {latest.Number}";
                detail.Text = "Windows Installer will open after verification.";
                progress.Visibility = Visibility.Visible;
                try
                {
                    var file = await latest.DownloadAsync(stop.Token);
                    if (!IsVisible) return;
                    package = file;
                    Close();
                }
                catch { Failure("Couldn’t download or verify the installer"); }
            };
        };
        ShowDialog();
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

    public bool Configure(Settings settings, Action<Settings> preview)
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
        var transparency = new Slider
        {
            Minimum = 0, Maximum = 60, Value = settings.Transparency, TickFrequency = 5, IsSnapToTickEnabled = true
        };
        var amount = Text($"{settings.Transparency}%", 14, Ink, true);
        amount.Width = 76;
        amount.TextAlignment = TextAlignment.Right;
        Option("Transparency", transparency, amount);
        var clock = new ComboBox { ItemsSource = new[] { "24-hour", "12-hour" }, SelectedIndex = settings.TwelveHour ? 1 : 0 };
        Option("Clock", clock);
        var animate = new CheckBox
        {
            Content = "Animate Ninja mode", Foreground = Color(Ink),
            IsChecked = settings.AnimateNinja, Margin = new Thickness(0, 16, 0, 6)
        };
        body.Children.Add(animate);
        var outfit = new ComboBox { ItemsSource = Enum.GetValues<NinjaOutfit>(), SelectedItem = settings.Outfit };
        var scarf = new ComboBox { ItemsSource = Enum.GetValues<NinjaScarf>(), SelectedItem = settings.Scarf };
        var figure = new Image { Width = 90, Height = 70 };
        var choices = new StackPanel { Width = 276 };
        void Picker(string name, ComboBox input)
        {
            var label = Text(name, 14, Ink);
            label.Width = 144;
            input.Width = 130;
            input.Padding = new Thickness(7, 4, 7, 4);
            System.Windows.Automation.AutomationProperties.SetName(input, name);
            var row = Row(label, input);
            row.Margin = new Thickness(0, 3, 0, 3);
            choices.Children.Add(row);
        }
        Picker("Outfit", outfit);
        Picker("Scarf", scarf);
        body.Children.Add(Row(choices, figure));
        void PreviewNinja()
        {
            choices.IsEnabled = animate.IsChecked == true;
            figure.Opacity = choices.IsEnabled ? 1 : .45;
            figure.Source = NinjaArt.Frame([NinjaArt.Sheet(outfit.SelectedItem.ToString()!),
                NinjaArt.Sheet(scarf.SelectedItem.ToString()!)], 6, 12);
        }
        animate.Click += (_, _) => PreviewNinja();
        outfit.SelectionChanged += (_, _) => PreviewNinja();
        scarf.SelectionChanged += (_, _) => PreviewNinja();
        PreviewNinja();
        var draft = settings with { };
        void Preview()
        {
            draft.Theme = (WindowTheme)theme.SelectedItem;
            draft.MeterColors = (MeterColors)colors.SelectedIndex;
            draft.Transparency = (int)transparency.Value;
            draft.TwelveHour = clock.SelectedIndex == 1;
            amount.Text = $"{draft.Transparency}%";
            var pair = Themes.MeterPalette(draft.Theme, draft.MeterColors);
            shortBar.Background = Color(pair.Short);
            longBar.Background = Color(pair.Long);
            preview(draft);
        }
        theme.SelectionChanged += (_, _) => Preview();
        colors.SelectionChanged += (_, _) => Preview();
        transparency.ValueChanged += (_, _) => Preview();
        clock.SelectionChanged += (_, _) => Preview();
        Preview();
        var reset = Button("Reset appearance", "Reset appearance", () =>
        {
            theme.SelectedItem = WindowTheme.Light;
            colors.SelectedIndex = 0;
            transparency.Value = 15;
            clock.SelectedIndex = 0;
            animate.IsChecked = true;
            outfit.SelectedItem = NinjaOutfit.Navy;
            scarf.SelectedItem = NinjaScarf.Gold;
            PreviewNinja();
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
            settings.Theme = draft.Theme;
            settings.MeterColors = draft.MeterColors;
            settings.Transparency = draft.Transparency;
            settings.CheckOnStartup = startup.IsChecked == true;
            settings.TwelveHour = draft.TwelveHour;
            settings.AnimateNinja = animate.IsChecked == true;
            settings.Outfit = (NinjaOutfit)outfit.SelectedItem;
            settings.Scarf = (NinjaScarf)scarf.SelectedItem;
            DialogResult = true;
        };
        Finish();
        return ShowDialog() == true;
    }
}
