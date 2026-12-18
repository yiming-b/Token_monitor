using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed partial class Editor
{
    public bool Edit(IReadOnlyList<Account> accounts, Account? original)
    {
        Width = 456;
        MaxHeight = SystemParameters.WorkArea.Height - 32;
        Content = null;
        using var lifetime = new CancellationTokenSource();
        Closed += (_, _) => lifetime.Cancel();
        Content = new ScrollViewer
        {
            Content = body,
            Background = Background,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        if (original == null) Picker();
        else Details(original.Source);
        return ShowDialog() == true;

        void Picker()
        {
            body.Children.Clear();
            body.Children.Add(Text("Which account do you want to add?", 19, Ink, true));
            var hint = Text("Choose a provider to see how to connect it.", 13, Muted);
            hint.Margin = new Thickness(0, 4, 0, 8);
            body.Children.Add(hint);
            void Choice(Source provider, string title, string description)
            {
                var copy = new StackPanel { Width = 287, Margin = new Thickness(12, 0, 8, 0) };
                copy.Children.Add(Text(title, 15, Ink, true));
                var sub = Text(description, 13, Muted);
                sub.TextWrapping = TextWrapping.Wrap;
                copy.Children.Add(sub);
                var item = Button(Row(Avatar.Badge(provider), copy, Glyph("\uE76C", 13)),
                    title, () => Details(provider));
                item.Background = Color(White);
                item.Padding = new Thickness(12);
                item.Margin = new Thickness(0, 8, 0, 0);
                body.Children.Add(item);
            }
            Choice(Source.Codex, "ChatGPT · Codex", "Sign in with ChatGPT or use a Codex profile on this PC.");
            Choice(Source.Claude, "Claude Code", "Connect the status line in Claude Code to share usage with this gadget.");
            Choice(Source.Gemini, "Gemini", "Import usage from a local JSON file only.");
            Choice(Source.File, "Other provider", "Read a compatible JSON file on this PC.");
            var cancel = Button("Cancel", "Cancel", Close);
            cancel.IsCancel = true;
            cancel.HorizontalAlignment = HorizontalAlignment.Right;
            cancel.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(cancel);
        }

        void Details(Source type)
        {
            body.Children.Clear();
            error.Visibility = Visibility.Collapsed;
            var isAdd = original == null;
            var isFile = type is Source.File or Source.Gemini;
            var isClaude = type == Source.Claude;
            var isCodex = type == Source.Codex;
            var others = accounts.Where(a => a != original).ToList();
            var existing = others.FirstOrDefault(a => a.SameProfile(new Account(type, "")));
            var prefix = type switch
            {
                Source.Codex => "ChatGPT",
                Source.Claude => "ClaudeCode",
                Source.Gemini => "Gemini",
                _ => "Local"
            };
            var suggested = Enumerable.Range(1, accounts.Count + 1).Select(i => $"{prefix}_{i}")
                .First(n => !accounts.Any(a => a.Name.Equals(n, StringComparison.OrdinalIgnoreCase)));
            var name = new TextBox { Text = original?.Name ?? suggested, MaxLength = 48 };
            var photo = original?.Photo;
            var title = Text(type switch
            {
                Source.Codex => "ChatGPT · Codex",
                Source.Claude => "Claude Code",
                Source.Gemini => "Gemini",
                _ => "Other provider"
            }, 20, Ink, true);
            var back = Button("‹ Providers", "Back to providers", Picker);
            back.Visibility = isAdd ? Visibility.Visible : Visibility.Collapsed;
            body.Children.Add(Pair(title, back));
            Field("Display name", name);
            var picture = new ContentControl();
            var reset = Button("Reset icon", "Restore provider logo", () => { });
            reset.Click += (_, _) => { photo = null; UpdatePhoto(); };
            void UpdatePhoto()
            {
                picture.Content = Avatar.Badge(type, photo, 42);
                reset.Visibility = photo == null ? Visibility.Collapsed : Visibility.Visible;
            }
            UpdatePhoto();
            var choose = Button("Choose photo…", "Choose a photo and crop it to a square", () =>
            {
                try
                {
                    var selected = Avatar.Choose(this);
                    if (selected == null) return;
                    photo = selected;
                    UpdatePhoto();
                    error.Visibility = Visibility.Collapsed;
                }
                catch { Warn("Couldn't open this photo. Try a PNG, JPEG or BMP file."); }
            });
            var images = Row(picture, choose, reset);
            images.Margin = new Thickness(0, 12, 0, 12);
            body.Children.Add(images);
            body.Children.Add(Text(isFile ? "Usage file" : "How to connect", 15, Ink, true));

            var options = new StackPanel();
            body.Children.Add(options);
            RadioButton Option(string label)
            {
                var radio = new RadioButton { Content = label, Margin = new Thickness(0, 8, 0, 0) };
                options.Children.Add(radio);
                return radio;
            }
            var current = Option("Use the default profile on this PC");
            current.IsEnabled = existing == null;
            if (existing != null) current.Content = "Default profile already listed";
            var login = Option("Sign in with ChatGPT in your browser");
            login.Visibility = isCodex ? Visibility.Visible : Visibility.Collapsed;
            var custom = Option(isClaude ? "Choose another Claude Code folder" : "Choose a signed-in Codex folder");
            options.Visibility = isFile ? Visibility.Collapsed : Visibility.Visible;
            if (isFile || !string.IsNullOrEmpty(original?.Path)) custom.IsChecked = true;
            else if (existing == null) current.IsChecked = true;
            else if (isCodex) login.IsChecked = true;
            else custom.IsChecked = true;
            var path = new TextBox
            {
                Text = original?.Path ?? "",
                Padding = new Thickness(6),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            var browse = Button(isFile ? "Choose file…" : "Browse…", "Browse", () =>
            {
                if (isFile)
                {
                    var picker = new OpenFileDialog { Filter = "JSON usage file|*.json" };
                    if (picker.ShowDialog(this) == true) path.Text = picker.FileName;
                }
                else
                {
                    var folder = new OpenFolderDialog { Title = "Choose profile folder" };
                    if (folder.ShowDialog(this) == true) path.Text = folder.FolderName;
                }
            });
            var location = Pair(path, browse);
            location.Margin = new Thickness(0, 9, 0, 0);
            body.Children.Add(location);
            var hint = Text("", 13, Muted);
            hint.Margin = new Thickness(0, 10, 0, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(hint);
            string? newProfile = null;

            Account? Read()
            {
                var label = name.Text.Trim();
                if (label.Length == 0) { Warn("Enter a display name."); return null; }
                if (others.Any(a => a.Name.Equals(label, StringComparison.OrdinalIgnoreCase)))
                { Warn("Choose a unique display name."); return null; }
                string file = "";
                if (custom.IsChecked == true)
                {
                    file = path.Text.Trim().Trim('"');
                    if (!Path.IsPathFullyQualified(file) || (isFile ? !File.Exists(file) : !Directory.Exists(file)))
                    { Warn(isFile ? "Choose a JSON usage file." : "Choose an existing profile folder."); return null; }
                    file = Path.TrimEndingDirectorySeparator(Path.GetFullPath(file));
                }
                if (login.IsChecked == true)
                    file = newProfile ??= Path.Combine(Settings.Folder, "Profiles", Guid.NewGuid().ToString("N"));
                var account = new Account(type, label, file, photo);
                var duplicate = others.FirstOrDefault(a => a.SameProfile(account));
                if (duplicate != null)
                { Warn($"Already in use by {duplicate.Name}. Choose a different profile or file."); return null; }
                return account;
            }

            bool Configure(Account account, bool enable)
            {
                string action = enable ? "Connect Claude Code by adding a status line to" : "Remove the Token Monitor status line from";
                if (MessageBox.Show(this, $"{action} {account.Location}\\settings.json?\n\n" +
                    "Existing settings are backed up. A custom status line will be left alone.",
                    "Claude Code", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return false;
                try
                {
                    ClaudeStatus.Configure(account.Location, enable);
                    error.Visibility = Visibility.Collapsed;
                    return true;
                }
                catch (UsageException e) { Warn(e.Message); }
                catch { Warn("Could not change Claude settings. Check the profile folder and settings.json."); }
                return false;
            }
            var connect = new CheckBox
            {
                Content = "Connect the Claude Code status line when adding",
                IsChecked = true,
                Margin = new Thickness(0, 10, 0, 0)
            };
            if (isClaude && isAdd) body.Children.Add(connect);
            if (isClaude && !isAdd)
            {
                void Toggle(bool enable)
                {
                    if (Read() is { } account && Configure(account, enable))
                        MessageBox.Show(this, enable ? "Connected. Use Claude Code to update your readings." :
                            "Status line disconnected.", "Claude Code");
                }
                body.Children.Add(Row(Button("Connect status line", "Set up Claude Code", () => Toggle(true)),
                    Button("Disconnect", "Remove status line", () => Toggle(false))));
            }
            if (isFile)
            {
                var example = Text("{\n  \"five_hour\": { \"used_percentage\": 15 },\n  \"seven_day\": { \"used_percentage\": 40 }\n}", 12, Muted);
                example.FontFamily = new System.Windows.Media.FontFamily("Consolas");
                var panel = Box(example, White, 8, new Thickness(10));
                panel.Margin = new Thickness(0, 8, 0, 0);
                body.Children.Add(panel);
            }

            save = SaveButton();
            save.Width = double.NaN;
            save.MinWidth = 90;
            void RefreshForm()
            {
                error.Visibility = Visibility.Collapsed;
                location.Visibility = custom.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                hint.Text = isFile ? "Choose a JSON file with usage percentages like the example below. Refresh reads the latest saved values." :
                    isClaude ? (custom.IsChecked == true ? "Choose the folder you use as CLAUDE_CONFIG_DIR. " : "") +
                        "After connecting, start a new Claude Code session and send a prompt. Usage updates when Claude reports it." :
                    login.IsChecked == true ? "Choose Sign in, then finish in your browser. Codex saves this login in a separate profile and leaves your current login unchanged." :
                    custom.IsChecked == true ? "Choose the CODEX_HOME folder for the account you already signed in to." :
                    "Uses your current Codex login. If you haven’t signed in yet, choose browser sign-in above.";
                save.Content = login.IsChecked == true ? "Sign in with ChatGPT" : !isAdd ? "Save" :
                    isClaude && connect.IsChecked == true ? "Connect and add" : "Add account";
            }
            RefreshForm();
            foreach (var option in new[] { current, login, custom }) option.Checked += (_, _) => RefreshForm();
            connect.Click += (_, _) => RefreshForm();

            save.Click += async (_, _) =>
            {
                var account = Read();
                if (account == null) return;
                if (isClaude && isAdd && connect.IsChecked == true && !Configure(account, true)) return;
                if (login.IsChecked == true || (isAdd && !isClaude))
                {
                    var signingIn = login.IsChecked == true;
                    void Busy(bool busy)
                    {
                        foreach (UIElement child in body.Children)
                            if (child != footer && child != error && child != hint) child.IsEnabled = !busy;
                        save.IsEnabled = !busy;
                        if (removeButton != null) removeButton.IsEnabled = !busy;
                    }
                    Busy(true);
                    hint.Text = signingIn ? "Finish signing in in your browser. Close this window to cancel." : "Checking usage…";
                    try
                    {
                        if (signingIn) await CodexReader.SignIn(account.Location, lifetime.Token);
                        else
                        {
                            using var reader = IUsageReader.For(account);
                            await reader.ReadAsync(lifetime.Token);
                        }
                    }
                    catch (Exception ex)
                    {
                        if (!IsVisible) return;
                        Busy(false);
                        RefreshForm();
                        Warn(ex is UsageException ? ex.Message : isFile ? "Unable to read usage. Check the JSON format." :
                            "Could not connect. Check your Codex login and try again.");
                        return;
                    }
                }
                if (!IsVisible) return;
                Result = account;
                DialogResult = true;
            };
            Finish(original == null ? null : () =>
            {
                var extra = isClaude ? "\nDisconnect first if you also want to remove the status line." : "";
                if (MessageBox.Show(this, $"Remove {original.Name} from the list?{extra}",
                    "Remove account", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                { Result = null; DialogResult = true; }
            });
        }
    }
}
