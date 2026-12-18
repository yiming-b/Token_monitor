using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed class Editor : Window
{
    readonly StackPanel body = new() { Margin = new Thickness(22, 16, 22, 20) };
    readonly TextBlock error = Text("", 13, Alert);
    readonly Button save;
    public Account? Result { get; private set; }
    public int? Seconds { get; private set; }

    public Editor(Window owner, string title)
    {
        Owner = owner;
        Title = title;
        Width = 416;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        ShowInTaskbar = false;
        Content = body;
        error.TextWrapping = TextWrapping.Wrap;
        error.Margin = new Thickness(0, 10, 0, 0);
        error.Visibility = Visibility.Collapsed;
        save = Button("Save", "Save changes", () => { });
        save.Background = Color(Blue);
        save.Foreground = Color(White);
        save.Width = 82;
        save.IsDefault = true;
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
        var buttons = Pair(new Border(), Row(cancel, save));
        if (remove != null)
        {
            var delete = Button("Remove", "Remove account", remove);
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

    public bool RefreshRate(int? interval)
    {
        var manual = new RadioButton
        {
            Content = "Manual only",
            IsChecked = interval == null,
            Margin = new Thickness(0, 6, 0, 12)
        };
        var auto = new RadioButton { Content = "Automatically refresh every", IsChecked = interval != null };
        body.Children.Add(manual);
        body.Children.Add(auto);
        var value = new TextBox { Text = (interval ?? 60).ToString(), Width = 100, Padding = new Thickness(6), MaxLength = 8 };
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
        row.IsEnabled = interval != null;
        manual.Checked += (_, _) => row.IsEnabled = false;
        auto.Checked += (_, _) => row.IsEnabled = true;
        body.Children.Add(row);
        body.Children.Add(Text("Choose an interval from 1 second to 1 hour.", 13, Muted));
        save.Click += (_, _) =>
        {
            Seconds = null;
            if (auto.IsChecked == true)
            {
                Seconds = Settings.Interval(value.Text, unit.SelectedIndex == 1);
                if (Seconds == null) { Warn("Enter 1–3600 whole seconds or 1–60 whole minutes."); return; }
            }
            DialogResult = true;
        };
        Finish();
        return ShowDialog() == true;
    }

    public bool Edit(IReadOnlyList<Account> accounts, Account? original)
    {
        var source = new ComboBox
        {
            ItemsSource = new[] { "ChatGPT · Codex", "Claude Code", "Local JSON file" },
            SelectedIndex = (int)(original?.Source ?? Source.Codex)
        };
        var name = new TextBox { Text = original?.Name ?? "", MaxLength = 48 };
        var path = new TextBox
        {
            Text = original?.Path ?? "",
            Padding = new Thickness(6),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        Field("Provider", source);
        Field("Display name", name);
        var label = Text("", 13, Muted, true);
        label.Margin = new Thickness(0, 12, 0, 5);
        body.Children.Add(label);
        var hint = Text("", 13, Muted);
        hint.TextWrapping = TextWrapping.Wrap;
        hint.Margin = new Thickness(0, 7, 0, 0);
        Source Selected() => (Source)source.SelectedIndex;
        var browse = Icon("\uE8DA", "Browse", () =>
        {
            if (Selected() == Source.File)
            {
                var chooser = new OpenFileDialog { Filter = "JSON files|*.json" };
                if (chooser.ShowDialog(this) == true) path.Text = chooser.FileName;
            }
            else
            {
                var chooser = new OpenFolderDialog();
                if (chooser.ShowDialog(this) == true) path.Text = chooser.FolderName;
            }
        });
        body.Children.Add(Pair(path, browse));
        body.Children.Add(hint);

        Account? Read()
        {
            var file = path.Text.Trim().Trim('"');
            if (name.Text.Trim().Length == 0) { Warn("Enter a display name."); return null; }
            if (file.Length > 0)
            {
                if (!Path.IsPathFullyQualified(file) || (Selected() == Source.File ? !File.Exists(file) : !Directory.Exists(file)))
                { Warn("Choose an existing file or profile folder."); return null; }
                file = Path.GetFullPath(file);
            }
            else if (Selected() == Source.File) { Warn("Select a JSON file."); return null; }
            var a = new Account(Selected(), name.Text.Trim(), file);
            var others = accounts.Where(x => x != original);
            if (others.Any(x => x.SameProfile(a))) { Warn("Already listed. Choose a different profile folder or file."); return null; }
            if (others.Any(x => x.Name.Equals(a.Name, StringComparison.OrdinalIgnoreCase)))
            { Warn("Choose a unique display name."); return null; }
            return a;
        }

        void Configure(bool enable)
        {
            var account = Read();
            if (account == null) return;
            string action = enable ? "Add the Token Monitor status line to" : "Remove the Token Monitor status line from";
            if (MessageBox.Show(this, $"{action} {account.Location}\\settings.json now?\n\n" +
                "This change takes effect independently of Save. Existing settings are backed up. " +
                "Other status lines will be left alone.", "Claude Code", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try
            {
                ClaudeStatus.Configure(account.Location, enable);
                error.Visibility = Visibility.Collapsed;
                MessageBox.Show(this, enable ? "Connected. Save the account, then start a Claude Code session and use it normally."
                    : "Status line removed.", "Claude Code");
            }
            catch (UsageException ex) { Warn(ex.Message); }
            catch { Warn("Could not change Claude settings. Check the profile folder and settings.json."); }
        }
        var setup = Row(Button("Connect status line", "Set up Claude Code", () => Configure(true)),
            Button("Disconnect", "Remove status line", () => Configure(false)));
        body.Children.Add(setup);
        string suggested = "";
        void Change()
        {
            var type = Selected();
            var prefix = new[] { "ChatGPT", "ClaudeCode", "Local" }[(int)type];
            var next = Enumerable.Range(1, accounts.Count + 1).Select(i => $"{prefix}_{i}")
                .First(n => !accounts.Any(a => a.Name.Equals(n, StringComparison.OrdinalIgnoreCase)));
            if (name.Text == suggested || name.Text.Length == 0) name.Text = next;
            suggested = next;
            setup.Visibility = type == Source.Claude ? Visibility.Visible : Visibility.Collapsed;
            label.Text = type == Source.File ? "Snapshot file" : "Profile folder (optional)";
            hint.Text = type switch
            {
                Source.Codex => "Leave blank for your default Codex login. For another account, choose its signed-in CODEX_HOME folder.",
                Source.Claude => "Leave blank for the default Claude Code profile, or choose its CLAUDE_CONFIG_DIR. Connect once, then use Claude Code to update the readings.",
                _ => "Select a local JSON snapshot with five_hour and seven_day usage. See the README for the format."
            };
            error.Visibility = Visibility.Collapsed;
        }
        Change();
        source.SelectionChanged += (_, _) => { path.Clear(); Change(); };
        save.Click += (_, _) =>
        {
            Result = Read();
            if (Result != null) DialogResult = true;
        };
        Finish(original == null ? null : () =>
        {
            var extra = original.Source == Source.Claude ? "\nDisconnect first if you also want to remove the status line." : "";
            if (MessageBox.Show(this, $"Remove {original.Name} from the list?{extra}",
                "Remove account", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            { Result = null; DialogResult = true; }
        });
        return ShowDialog() == true;
    }
}
