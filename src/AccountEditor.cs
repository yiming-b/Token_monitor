using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed partial class Editor
{
    internal IClaudeLogin Claude { get; set; } = new ClaudeCli();
    internal string Profiles { get; set; } = Path.Combine(Settings.Folder, "Profiles");

    static TextBlock Hint(string value)
    {
        var hint = Text(value, 13, Muted);
        hint.Margin = new Thickness(0, 5, 0, 9);
        hint.TextWrapping = TextWrapping.Wrap;
        return hint;
    }

    public bool Edit(IReadOnlyList<Account> accounts, Account? original,
        IReadOnlyDictionary<Account, string>? displayNames = null, string? detectedTier = null)
    {
        Width = 456;
        MaxHeight = SystemParameters.WorkArea.Height - 32;
        Content = null;
        using var lifetime = new CancellationTokenSource();
        var token = lifetime.Token;
        Closed += (_, _) => lifetime.Cancel();
        Content = new ScrollViewer
        {
            Content = body,
            Background = Background,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var others = accounts.Where(a => a != original).ToList();
        string Display(Account a) => displayNames?.GetValueOrDefault(a) ?? a.Name;
        var add = original == null;
        Account? Existing(Source type) => others.FirstOrDefault(a => a.SameProfile(new Account(type, "")));
        if (original == null) Picker();
        else Details(original.Source);
        return ShowDialog() == true;

        void Picker()
        {
            body.Children.Clear();
            body.Children.Add(Text("Add an account", 20, Ink, true));
            body.Children.Add(Hint("Choose the service you want to track."));
            void Choice(Source provider, string title, string description)
            {
                var copy = new StackPanel { Width = 287, Margin = new Thickness(12, 0, 8, 0) };
                copy.Children.Add(Text(title, 15, Ink, true));
                var sub = Text(description, 13, Muted);
                sub.TextWrapping = TextWrapping.Wrap;
                copy.Children.Add(sub);
                var item = Button(Row(Avatar.Badge(provider), copy, Glyph("\uE76C", 13)),
                    title, () => Details(provider));
                item.Background = Color(Surface);
                item.Padding = new Thickness(12);
                item.Margin = new Thickness(0, 4, 0, 4);
                body.Children.Add(item);
            }
            string Description(Source type) => Existing(type) == null ?
                "Use this PC’s login or sign in through your browser." :
                "Sign in through your browser to add another account.";
            Choice(Source.Codex, "ChatGPT · Codex", Description(Source.Codex));
            Choice(Source.Claude, "Claude Code", Description(Source.Claude));
            var label = Text("Import from a file", 13, Muted, true);
            label.Margin = new Thickness(0, 14, 0, 4);
            body.Children.Add(label);
            Choice(Source.Gemini, "Gemini", "Read usage from a JSON file.");
            Choice(Source.File, "Other provider", "Read usage from a JSON file.");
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
            var file = type is Source.File or Source.Gemini;
            var claude = type == Source.Claude;
            var existing = Existing(type);
            var prefix = Account.Prefix(type);
            var suggested = Enumerable.Range(1, accounts.Count + 1).Select(i => $"{prefix}_{i}")
                .First(n => !accounts.Any(a => a.Name.Equals(n, StringComparison.OrdinalIgnoreCase)));
            var name = new TextBox { Text = original is { UsesLogin: false } ? original.Name : "", MaxLength = 128 };
            var tier = new ComboBox
            {
                IsEditable = true,
                IsTextSearchEnabled = false,
                ItemsSource = type switch
                {
                    Source.Codex => new[] { "Free", "Go", "Plus", "Pro", "Business", "Enterprise", "Edu", "Edu Plus" },
                    Source.Claude => new[] { "Free", "Pro", "Max 5x", "Max 20x", "Team", "Enterprise" },
                    Source.Gemini => new[] { "Free", "Google AI Plus", "Google AI Pro", "Google AI Ultra" },
                    _ => new[] { "Free", "Plus", "Pro", "Team", "Enterprise" }
                },
                Text = original?.Tier ?? "",
                Padding = new Thickness(6)
            };
            var photo = original?.Photo;
            var title = Text(type switch
            {
                Source.Codex => "ChatGPT · Codex",
                Source.Claude => "Claude Code",
                Source.Gemini => "Gemini",
                _ => "Other provider"
            }, 19, Ink, true);
            var back = Button("‹ Back", "Back to providers", Picker);
            back.Visibility = add ? Visibility.Visible : Visibility.Collapsed;
            var logo = new ContentControl { Content = Avatar.Badge(type, photo, 34) };
            logo.Margin = new Thickness(0, 0, 9, 0);
            body.Children.Add(Pair(Row(logo, title), back));
            var state = Hint("");
            if (add && !file) body.Children.Add(state);
            Field("Display name (optional)", name);
            body.Children.Add(Hint(original is { UsesLogin: true } && Display(original) != original.Name
                ? $"Leave blank to use {Display(original)}."
                : file ? "Leave blank to use the name in the file." : "Leave blank to use the sign-in email."));
            var photoPanel = new StackPanel();
            var reset = Button("Reset icon", "Restore provider logo", () => { });
            void UpdatePhoto()
            {
                logo.Content = Avatar.Badge(type, photo, 34);
                reset.Visibility = photo == null ? Visibility.Collapsed : Visibility.Visible;
            }
            reset.Click += (_, _) => { photo = null; UpdatePhoto(); };
            reset.Visibility = photo == null ? Visibility.Collapsed : Visibility.Visible;
            var choose = Button("Choose photo…", "Choose a photo and crop it to a square", () =>
            {
                try
                {
                    if (Avatar.Choose(this) is not { } selected) return;
                    photo = selected;
                    UpdatePhoto();
                    error.Visibility = Visibility.Collapsed;
                }
                catch { Warn("Couldn’t open this photo. Try a PNG, JPEG or BMP file."); }
            });
            photoPanel.Children.Add(Row(choose, reset));
            if (!add || file) body.Children.Add(photoPanel);

            var path = new TextBox
            {
                Text = original?.Path ?? "",
                Padding = new Thickness(6),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            var browse = Button(file ? "Choose file…" : "Browse…", "Browse", () =>
            {
                if (file)
                {
                    var picker = new OpenFileDialog { Filter = "JSON usage file|*.json" };
                    if (picker.ShowDialog(this) == true) path.Text = picker.FileName;
                }
                else
                {
                    var folder = new OpenFolderDialog { Title = "Choose a signed-in profile" };
                    if (folder.ShowDialog(this) == true) path.Text = folder.FolderName;
                }
            });
            var location = Pair(path, browse);
            location.Margin = new Thickness(0, 5, 0, 0);
            var advanced = new StackPanel();
            var planOptions = new StackPanel { Margin = new Thickness(0, 8, 0, 3) };
            var tierLabel = Text("Subscription tier (optional)", 13, Muted, true);
            tierLabel.Margin = new Thickness(0, 0, 0, 5);
            planOptions.Children.Add(tierLabel);
            planOptions.Children.Add(tier);
            planOptions.Children.Add(Hint("Clear to detect automatically" +
                (string.IsNullOrWhiteSpace(detectedTier) ? "." : $" ({detectedTier}).") +
                " This label doesn’t change your limits."));
            if (file || !add) body.Children.Add(planOptions);
            else advanced.Children.Add(planOptions);
            var progress = Hint("");
            progress.Visibility = Visibility.Collapsed;
            string? newProfile = null;
            bool busy = false;

            save = SaveButton();
            save.Width = double.NaN;
            save.MinWidth = 90;
            save.Content = add ? "Add account" : "Save";
            if (file)
            {
                body.Children.Add(Text("Usage file", 14, Ink, true));
                body.Children.Add(location);
                body.Children.Add(Hint("Select a JSON file with usage percentages like these. Refresh reads the latest saved values."));
                var example = Text("{\n  \"five_hour\": { \"used_percentage\": 15 },\n  \"seven_day\": { \"used_percentage\": 40 }\n}", 12, Muted);
                example.FontFamily = new System.Windows.Media.FontFamily("Consolas");
                body.Children.Add(Box(example, Surface, 8, new Thickness(10)));
            }
            else
            {
                if (add)
                {
                    var actions = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
                    var use = Button(claude ? "Use my Claude Code login" : "Use my Codex login",
                        "Use existing login", () => _ = Submit("", false));
                    var signIn = Button(claude ? "Sign in with Claude in your browser" : "Sign in with ChatGPT",
                        "Browser sign-in", () => _ = Submit("", true));
                    actions.Children.Add(use);
                    actions.Children.Add(signIn);
                    body.Children.Add(actions);
                    var info = Hint(claude
                        ? "Connecting adds a usage line in Claude Code. Open it from your card and run /usage to see your subscription limits."
                        : "Browser sign-in keeps your current Codex login separate.");
                    body.Children.Add(info);
                    void DefaultAvailable(bool available, string message)
                    {
                        state.Text = message;
                        use.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
                        foreach (var action in new[] { use, signIn })
                        {
                            bool primary = available ? action == use : action == signIn;
                            action.Background = Color(primary ? Primary : Surface);
                            action.Foreground = Color(primary ? White : Blue);
                            action.Margin = new Thickness(0, 0, 0, 7);
                            action.Padding = new Thickness(10, 10, 10, 10);
                        }
                    }
                    async Task Detect()
                    {
                        try
                        {
                            bool found = await Claude.SignedIn("", token);
                            if (!token.IsCancellationRequested)
                                DefaultAvailable(found, found ? "You’re signed in to Claude Code on this PC." :
                                    "Sign in through your browser to connect Claude Code.");
                        }
                        catch (Exception ex)
                        {
                            if (!token.IsCancellationRequested)
                                DefaultAvailable(false, ex is UsageException ? ex.Message :
                                    "Couldn’t check this PC’s login. You can still sign in through your browser.");
                        }
                    }
                    if (existing != null)
                        DefaultAvailable(false, $"This PC’s login is already on your list as {Display(existing)}. Sign in through your browser to add another account.");
                    else if (claude)
                    {
                        DefaultAvailable(false, "Checking for a Claude Code login on this PC…");
                        _ = Detect();
                    }
                    else DefaultAvailable(true, "Use the account signed in on this PC or sign in through your browser.");
                    advanced.Children.Add(photoPanel);
                    advanced.Children.Add(Hint("Already using a separate profile? Choose its folder here."));
                    advanced.Children.Add(location);
                    advanced.Children.Add(Button("Use selected profile", "Use selected profile", () => _ = Submit(path.Text, false, true)));
                    save.Visibility = Visibility.Collapsed;
                    save.IsDefault = false;
                }
                else
                {
                    if (claude && original != null)
                    {
                        bool enabled = ClaudeStatus.Connected(original.Location);
                        var reporting = Hint("");
                        var toggle = Button("", "Change usage reporting", () => { });
                        void UpdateReporting()
                        {
                            reporting.Text = enabled
                                ? "Usage reporting is on. Open Claude Code and enter /usage to update the reading."
                                : "Enable reporting to add a usage line in Claude Code.";
                            toggle.Content = enabled ? "Turn off usage reporting" : "Enable usage reporting";
                        }
                        UpdateReporting();
                        toggle.Click += (_, _) =>
                        {
                            try
                            {
                                ClaudeStatus.Configure(original.Location, !enabled);
                                enabled = !enabled;
                                UpdateReporting();
                                error.Visibility = Visibility.Collapsed;
                            }
                            catch (UsageException e) { Warn(e.Message); }
                            catch { Warn("Couldn’t update Claude Code. Check that your settings are writable."); }
                        };
                        body.Children.Add(reporting);
                        body.Children.Add(ClaudeButton(original));
                        toggle.HorizontalAlignment = HorizontalAlignment.Left;
                        body.Children.Add(toggle);
                    }
                    advanced.Children.Add(Hint("To switch profiles, select a signed-in folder. Leave blank for this PC’s usual login."));
                    advanced.Children.Add(location);
                }
                var more = new Expander
                {
                    Header = add ? "Photo and advanced options" : "Advanced options",
                    Content = advanced,
                    Margin = new Thickness(0, 10, 0, 0),
                    Foreground = Color(Muted)
                };
                body.Children.Add(more);
            }
            body.Children.Add(progress);
            save.Click += (_, _) => _ = Submit(path.Text, false, file);
            Finish(original == null ? null : () =>
            {
                var extra = claude && ClaudeStatus.Connected(original.Location)
                    ? "\nTo stop reporting, turn off usage reporting before removing the card." : "";
                if (MessageBox.Show(this, $"Remove {Display(original)} from the list?{extra}",
                    "Remove account", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                { Result = null; DialogResult = true; }
            });

            void Busy(bool value)
            {
                busy = value;
                foreach (UIElement child in body.Children)
                    if (child != footer && child != error && child != progress) child.IsEnabled = !busy;
                save.IsEnabled = !busy;
                if (removeButton != null) removeButton.IsEnabled = !busy;
                progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            }

            async Task Submit(string selected, bool browser, bool requirePath = false)
            {
                if (busy) return;
                bool automatic = string.IsNullOrWhiteSpace(name.Text);
                var label = automatic ? (original is { UsesLogin: true } ? original.Name : suggested) : name.Text.Trim();
                if (others.Any(a => a.Name.Equals(label, StringComparison.OrdinalIgnoreCase)))
                { Warn("Choose a unique display name."); return; }
                string folder = selected.Trim().Trim('"');
                if (browser)
                    folder = newProfile ??= Path.Combine(Profiles, Guid.NewGuid().ToString("N"));
                else if (requirePath || folder.Length > 0)
                {
                    if (!Path.IsPathFullyQualified(folder) || (file ? !File.Exists(folder) : !Directory.Exists(folder)))
                    { Warn(file ? "Choose a JSON usage file." : "Choose an existing profile folder."); return; }
                    folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
                }
                var account = new Account(type, label, folder, photo, automatic,
                    string.IsNullOrWhiteSpace(tier.Text) ? null : tier.Text.Trim());
                var duplicate = others.FirstOrDefault(a => a.SameProfile(account));
                if (duplicate != null)
                { Warn($"Already on your list as {Display(duplicate)}."); return; }
                if (add || original?.Path != folder)
                {
                    Busy(true);
                    error.Visibility = Visibility.Collapsed;
                    progress.Text = browser ? "Finish signing in through your browser. You can cancel here." : "Checking connection…";
                    try
                    {
                        if (claude)
                        {
                            if (browser)
                            {
                                progress.Text = "Finish signing in through your browser. If it doesn’t open, use the link in Claude’s terminal.";
                                await Claude.SignIn(folder, token);
                            }
                            else if (!await Claude.SignedIn(folder, token) && !File.Exists(ClaudeStatus.Snapshot(account.Location)))
                                throw new UsageException("No Claude subscription login found. Choose Sign in with Claude.");
                            token.ThrowIfCancellationRequested();
                            if (!ClaudeStatus.Connected(account.Location) &&
                                !(requirePath && File.Exists(ClaudeStatus.Snapshot(account.Location))))
                                ClaudeStatus.Configure(account.Location, true);
                        }
                        else if (browser) await CodexReader.SignIn(folder, token);
                        else
                        {
                            using var reader = IUsageReader.For(account);
                            await reader.ReadAsync(token);
                        }
                    }
                    catch (Exception ex)
                    {
                        if (token.IsCancellationRequested) return;
                        Busy(false);
                        Warn(ex is UsageException ? ex.Message : file ? "Unable to read usage. Check the JSON format." :
                            claude ? "Couldn’t connect to Claude Code. Check the installation and try again." :
                            "Could not connect. Check your Codex login and try again.");
                        return;
                    }
                }
                if (token.IsCancellationRequested || !IsVisible) return;
                Result = account;
                DialogResult = true;
            }
        }
    }
}
