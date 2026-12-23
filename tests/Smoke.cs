using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TokenMonitor;

static class Smoke
{
    // Exercise the actual WPF controls with an isolated local profile.
    public static void Run(string folder)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var path = Path.Combine(folder, "smoke.json");
        var data = Path.Combine(folder, "usage.json");
        void Write(int used) => File.WriteAllText(data, System.Text.Json.JsonSerializer.Serialize(new { five_hour = new { used_percentage = used } }));
        Write(12);
        var settings = new Settings { Seconds = null, Accounts = [new Account(Source.File, "Sample", data)] };
        var window = new MonitorWindow(settings, path, lookupClaude: false) { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
        void CheckUpdateDialog(bool startup, Func<Task<WindowsRelease>> lookup, string expected)
        {
            bool seen = false;
            var inspection = window.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () =>
            {
                var dialog = Application.Current.Windows.OfType<Editor>().SingleOrDefault(w => w.IsVisible);
                if (dialog == null) return;
                try
                {
                    dialog.UpdateLayout();
                    seen = HasText(dialog, expected) && dialog.Owner == (window.IsLoaded ? window : null);
                    if (expected == "You’re up to date") Preview(dialog, "update-current");
                }
                finally { dialog.Close(); }
            });
            window.CheckUpdates(startup, lookup).GetAwaiter().GetResult();
            inspection.Abort();
            if (!seen) throw new Exception("Missing update dialog: " + expected);
        }
        CheckUpdateDialog(true, () => Task.FromResult(new WindowsRelease(new Version(99, 0, 0), "unused", null)),
            "Token Monitor 99.0.0 is available");
        Console.WriteLine("PASS startup update prompt before first tray click");
        window.Show();
        try
        {
            Wait(() => HasText(window, "88%"));
            var checks = 0;
            Task<WindowsRelease> CurrentVersion()
            {
                checks++;
                return Task.FromResult(new WindowsRelease(WindowsRelease.Current, "unused", null));
            }
            settings.CheckOnStartup = false;
            window.CheckUpdates(true, CurrentVersion).GetAwaiter().GetResult();
            if (checks != 0) throw new Exception("Disabled startup check contacted the release service");
            settings.CheckOnStartup = true;
            window.CheckUpdates(true, CurrentVersion).GetAwaiter().GetResult();
            window.CheckUpdates(true, () => Task.FromException<WindowsRelease>(new IOException("offline"))).GetAwaiter().GetResult();
            if (checks != 1) throw new Exception("Expected a single check on startup");
            Console.WriteLine("PASS disabled, up-to-date and offline startup checks stay quiet");
            CheckUpdateDialog(false, CurrentVersion, "You’re up to date");
            CheckUpdateDialog(false, () => Task.FromException<WindowsRelease>(new IOException("offline")), "Couldn’t check for updates");
            var pending = new TaskCompletionSource<WindowsRelease>();
            CheckUpdateDialog(false, () => pending.Task, "Checking for updates");
            pending.SetResult(CurrentVersion().Result);
            Console.WriteLine("PASS manual update progress, cancellation, offline and current version dialogs");
            if (HasText(window, "Remaining usage")) throw new Exception("Old header still visible");
            window.UpdateLayout();
            if (HasText(window, "  Add") || HasText(window, "If you have any suggestion or advice, please email yiming.bian1217@gmail.com"))
                throw new Exception("Unexpected banner action or feedback footer");
            Click(window, "More");
            var labels = Find<Button>(window.MenuPopup!.Child).Select(b => b.ToolTip as string);
            if (!labels.SequenceEqual(new[] { "Add account", "Settings", "Check for updates", "Send feedback", "Exit Token Monitor" })
                || Find<TextBlock>(window.MenuPopup.Child).Any(t => t.Text.EndsWith('…') || t.Text.EndsWith("...")))
                throw new Exception("Missing icon menu item");
            PreviewControl((FrameworkElement)window.MenuPopup.Child, "icon-menu");
            window.MenuPopup.IsOpen = false;
            WithDialog(window, "Send feedback", dialog =>
            {
                Preview(dialog, "feedback");
                if (Find<TextBox>(dialog).Single().Text != "yiming.bian1217@gmail.com" ||
                    !Find<Button>(dialog).Any(b => Equals(b.ToolTip, "Open GitHub Issues")))
                    throw new Exception("Missing feedback options");
                Click(dialog, "Done");
            });
            Console.WriteLine("PASS More commands and permanent toolbar");
            TestPhoto(window, folder);
            Write(24);
            Click(window, "Refresh now (F5)");
            Wait(() => HasText(window, "76%"));
            WithDialog(window, "Edit Sample", dialog =>
            {
                Find<TextBox>(dialog).First().Text = "Changed";
                Click(dialog, "Save changes");
            });
            Wait(() => HasText(window, "Changed") && HasText(window, "76%"));
            WithDialog(window, "Settings", dialog =>
            {
                Preview(dialog, "settings");
                Find<RadioButton>(dialog).Last().IsChecked = true;
                var value = Find<TextBox>(dialog).First();
                value.Text = "3601";
                Click(dialog, "Save changes");
                if (!dialog.IsVisible) throw new Exception("Invalid interval accepted");
                value.Text = "1";
                Click(dialog, "Save changes");
            });
            bool ManualToolbar() => Find<Button>(window).Single(b => Equals(b.ToolTip, "Refresh now (F5)")).IsVisible &&
                Find<Button>(window).Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Toggle refresh").Content is System.Windows.Shapes.Path { Tag: ToolbarGlyph.Symbol.Manual };
            if (ManualToolbar() || Find<Button>(window).Any(b => Equals(b.ToolTip, "Refresh now (F5)") && b.IsVisible))
                throw new Exception("Auto mode should only show the clock");
            Click(window, "Toggle refresh");
            if (!ManualToolbar()) throw new Exception("Missing manual gearshift or refresh button");
            if (settings.Seconds != null || settings.AutoSeconds != 1) throw new Exception("Quick manual toggle failed");
            Click(window, "Toggle refresh");
            if (settings.Seconds != 1) throw new Exception("Interval was lost");
            Write(50);
            Wait(() => HasText(window, "50%"));
            WithDialog(window, "Refresh context", dialog =>
            {
                Find<RadioButton>(dialog).First().IsChecked = true;
                Click(dialog, "Save changes");
            });
            WithDialog(window, "Add account", dialog =>
            {
                dialog.Claude = new TestLogin();
                Preview(dialog, "providers");
                Click(dialog, "Claude Code");
                dialog.UpdateLayout();
                if (Find<TextBox>(dialog).First().Text != "") throw new Exception("Expected automatic email by default");
                Preview(dialog, "claude");
                Click(dialog, "Back to providers");
                dialog.UpdateLayout();
                Click(dialog, "ChatGPT · Codex");
                dialog.UpdateLayout();
                Preview(dialog, "codex");
                Click(dialog, "Back to providers");
                dialog.UpdateLayout();
                if (HasText(dialog, "Gemini")) throw new Exception("Untested provider offered");
                Click(dialog, "Other provider");
                dialog.UpdateLayout();
                Click(dialog, "Save changes");
                if (!dialog.IsVisible) throw new Exception("Empty file path accepted");
                Click(dialog, "Cancel");
            });
            var second = Path.Combine(folder, "second.json");
            File.Copy(data, second);
            WithDialog(window, "Add account", dialog =>
            {
                Click(dialog, "Other provider");
                dialog.UpdateLayout();
                var field = Find<TextBox>(dialog).Last();
                field.Text = data;
                Click(dialog, "Save changes");
                if (!dialog.IsVisible) throw new Exception("Duplicate file accepted");
                field.Text = second;
                Click(dialog, "Save changes");
                Wait(() => !dialog.IsVisible);
            });
            Wait(() => HasText(window, "Local_1"));
            File.WriteAllText(second, """
                {"email":"reader@example.com","subscription_tier":"pro",
                 "windows":[{"duration_minutes":1440,"used_percentage":21}]}
                """);
            Click(window, "Refresh now (F5)");
            Wait(() => HasText(window, "reader@example.com") && HasText(window, "Local JSON · Pro") &&
                HasText(window, "Daily") && HasText(window, "79%"));
            WithDialog(window, "Edit reader@example.com", dialog =>
            {
                Find<TextBox>(dialog).First().Text = "Personal";
                Find<ComboBox>(dialog).Single().Text = "Family";
                Click(dialog, "Save changes");
            });
            Wait(() => HasText(window, "Personal") && HasText(window, "Local JSON · Family"));
            WithDialog(window, "Edit Personal", dialog =>
            {
                Find<TextBox>(dialog).First().Clear();
                Find<ComboBox>(dialog).Single().Text = "";
                Click(dialog, "Save changes");
            });
            Wait(() => HasText(window, "reader@example.com") && HasText(window, "Local JSON · Pro"));
            if (File.ReadAllText(path).Contains("reader@example.com")) throw new Exception("Detected email persisted");
            Console.WriteLine("PASS automatic names, tier override, restore and metadata privacy");
            TestClaude(window, folder, settings);
            Wait(() => HasText(window, "79%") && HasText(window, "63%"));
            TestOrder(window, path, settings);
            TestCompact(window, path, settings);
        }
        catch { Console.WriteLine(string.Join(" | ", Find<TextBlock>(window).Select(b => b.Text))); throw; }
        finally { window.Close(); }
        var saved = Settings.Load(path);
        if (saved.Seconds != null || saved.Accounts.Count != 4 || saved.Accounts[0].Name != "Changed")
            throw new Exception("Settings failed to save");
        Console.WriteLine("PASS WPF manual refresh, edit, interval validation, automatic polling and account dialog");
        TestTray(folder);
    }

    static void TestTray(string folder)
    {
        var file = Path.Combine(folder, "tray.json");
        void Write(int used) => File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(new { five_hour = new { used_percentage = used } }));
        Write(20);
        var settings = new Settings { Compact = true, Seconds = 1, Accounts = [new(Source.File, "Example", file)] };
        var window = new MonitorWindow(settings, Path.Combine(folder, "tray-settings.json"), lookupClaude: false)
            { Opacity = 0, ShowActivated = false };
        bool quit = false;
        using var tray = new Tray(window, () => quit = true);
        window.StartTracking();
        if (window.IsVisible || window.ShowInTaskbar) throw new Exception("Expected a silent tray launch");
        tray.Show();
        Wait(() => HasText(window, "80%"));
        if (!window.IsVisible || window.Width != 266 || window.ShowInTaskbar)
            throw new Exception("Unexpected tray panel dimensions");
        if (!HasText(window, "Last refresh") || HasText(window, "Snapshot"))
            throw new Exception("Expected a single permanent toolbar");
        window.Close();
        if (window.IsVisible) throw new Exception("Expected close to hide");
        Write(40);
        Wait(() => HasText(window, "60%"));
        if (window.IsVisible) throw new Exception("Polling reopened the panel");
        settings.Seconds = 3600;
        Write(17);
        tray.PrimaryClick();
        Wait(() => window.IsVisible && HasText(window, "83%"));
        Write(19);
        tray.PrimaryClick();
        Wait(() => !window.IsVisible && HasText(window, "81%"));
        settings.Seconds = null;
        Write(29);
        tray.PrimaryClick();
        var quiet = System.Diagnostics.Stopwatch.StartNew();
        Wait(() => quiet.ElapsedMilliseconds > 250);
        if (!window.IsVisible || !HasText(window, "81%"))
            throw new Exception("Manual mode without Ninja should keep the existing reading");
        Click(window, "Window mode");
        window.Hide();
        tray.PrimaryClick();
        Wait(() => window.IsVisible && HasText(window, "71%"));
        window.Hide();
        settings.Seconds = 3600;
        Write(38);
        tray.PrimaryClick();
        Wait(() => window.IsVisible && HasText(window, "62%"));
        Click(window, "Window mode");
        Click(window, "Window mode");
        Console.WriteLine("PASS tray clicks refresh all mode combinations except manual without Ninja");
        // The tray opens on the pointer's monitor. SystemParameters.WorkArea
        // describes only the primary display, which may be somewhere else.
        window.UpdateLayout();
        var rightEdge = window.Left + window.ActualWidth;
        Click(window, "Detailed view");
        window.UpdateLayout();
        if (window.ActualWidth != 404 || Math.Abs(window.Left + window.ActualWidth - rightEdge) > 1)
            throw new Exception("Tray expansion lost its monitor's right edge");
        if (Find<Button>(window).Any(b => Equals(b.ToolTip, "Hide panel"))) throw new Exception("Unexpected close button");
        tray.PrimaryClick();
        if (quit || window.IsVisible) throw new Exception("Close should only hide the panel");
        tray.Show();
        Click(window, "Window mode");
        var ninja = Settings.Load(Path.Combine(folder, "tray-settings.json"));
        if (!window.Topmost || !ninja.Ninja || ninja.Pinned)
            throw new Exception("Ninja should float without persisting a permanent pin");
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        Wait(() => elapsed.Elapsed.TotalSeconds >= 1.2);
        if (SystemParameters.ClientAreaAnimation && !window.NinjaVisible) throw new Exception("Missing ninja");
        window.Hide();
        if (window.NinjaVisible) throw new Exception("Ninja did not cancel on hide");
        settings.AnimateNinja = false;
        tray.Show();
        elapsed.Restart();
        var other = new Window { Opacity = 0, ShowInTaskbar = false, Width = 80, Height = 80 };
        try
        {
            other.Show();
            other.Activate();
            Wait(() => elapsed.Elapsed.TotalSeconds >= 2.4);
            if (window.IsActive || !window.IsVisible || !window.Topmost)
                throw new Exception("Ninja must stay on top after another window takes focus");
            Wait(() => !window.IsVisible);
        }
        finally { other.Close(); }
        Console.WriteLine("PASS Ninja stays on top after losing focus and hides on schedule");
        if (window.NinjaVisible) throw new Exception("Smoke should be disabled");
        settings.AnimateNinja = true;
        if (elapsed.Elapsed.TotalSeconds < 2.9) throw new Exception("Reopen needs a fresh three seconds");
        tray.Show();
        Wait(() => !window.IsVisible);
        if (SystemParameters.ClientAreaAnimation)
        {
            Wait(() => window.NinjaVisible);
            Wait(() => !window.NinjaVisible);
        }
        Console.WriteLine("PASS optional Ninja animation and smoke cleanup");
        tray.Show();
        Click(window, "Window mode");
        if (!window.Topmost || settings.Ninja) throw new Exception("Pin should replace Ninja mode");
        elapsed.Restart();
        Wait(() => elapsed.Elapsed.TotalSeconds >= 3.25);
        if (!window.IsVisible) throw new Exception("Pinned panel unexpectedly hidden");
        Console.WriteLine("PASS Ninja mode timing, reopening, persistence and pin override");
        Click(window, "Window mode");
        if (window.Topmost || settings.Ninja) throw new Exception("Expected normal mode");
        var target = SystemParameters.VirtualScreenLeft - 97;
        window.MovePanel(target, 90);
        window.SetCompact(true);
        window.Hide();
        tray.Show();
        window.UpdateLayout();
        if (Math.Abs(window.Left - target) > 1 || Math.Abs(window.Top - 90) > 1)
            throw new Exception("Partially off-screen placement changed");
        tray.ResetLocation();
        if (window.HasCustomPosition || Math.Abs(window.Left - target) < 1) throw new Exception("Reset failed");
        Console.WriteLine("PASS preserve dragged position and reset location");
        window.Hide();
        tray.Show();
        Click(window, "Exit Token Monitor");
        if (!quit || window.TrayMode) throw new Exception("Menu did not request exit");
        window.Close();
        Console.WriteLine("PASS silent tray launch, hidden polling, reopen, resize and hide");
    }

    static void TestCompact(MonitorWindow window, string path, Settings settings)
    {
        var cards = Find<UsageCard>(window).ToList();
        var initial = settings.Accounts.ToArray();
        Click(window, "Compact view");
        window.UpdateLayout();
        if (cards.Count != 4 || !cards.All(c => Math.Abs(c.ActualHeight - c.ActualWidth) < 1))
            throw new Exception("Tiles must be square");
        var positions = cards.Select(c => c.TranslatePoint(new Point(50, 50), window)).ToArray();
        if (positions[0].Y != positions[1].Y || positions[2].Y <= positions[0].Y || positions[2].X != positions[0].X)
            throw new Exception("Expected two columns and a second row");
        void Drag(int from, int to)
        {
            window.Drag.Begin(Find<UsageCard>(window).ElementAt(from), positions[from]);
            window.Drag.Move(positions[to]);
            window.Drag.Drop();
            window.UpdateLayout();
        }
        Drag(0, 2);
        if (settings.Accounts[2] != initial[0]) throw new Exception("Horizontal reorder failed");
        Drag(2, 3);
        if (settings.Accounts[3] != initial[0]) throw new Exception("Cross-row reorder failed");
        Drag(3, 0);
        if (!settings.Accounts.SequenceEqual(initial)) throw new Exception("Tile order failed to restore");
        var beforeTheme = Themes.CardGlass.GradientStops[0].Color;
        WithDialog(window, "Settings", dialog =>
        {
            var fields = Find<ComboBox>(dialog).ToArray();
            fields[0].SelectedItem = WindowTheme.Midnight;
            fields[1].SelectedIndex = (int)MeterColors.Ocean;
            Find<Slider>(dialog).Single().Value = 35;
            fields[2].SelectedIndex = 1;
            if (Themes.CardGlass.GradientStops[0].Color == beforeTheme || Math.Abs(Themes.PanelGlass.Opacity - .65) > .001 ||
                settings.Theme == WindowTheme.Midnight || Settings.Load(path).Theme == WindowTheme.Midnight)
                throw new Exception("Appearance must preview before saving without changing the profile");
            var beforeNinja = Find<Image>(dialog).Single().Source;
            fields[3].SelectedItem = NinjaOutfit.Plum;
            fields[4].SelectedItem = NinjaScarf.Mint;
            if (Find<Image>(dialog).Single().Source == beforeNinja || settings.Outfit != NinjaOutfit.Navy)
                throw new Exception("Ninja preview must update independently of saved colors");
            Find<CheckBox>(dialog).Single(b => Equals(b.Content, "Animate Ninja mode")).IsChecked = false;
            Find<CheckBox>(dialog).Single(b => Equals(b.Content, "Check for updates on startup")).IsChecked = false;
            Click(dialog, "Save changes");
        });
        var persisted = Settings.Load(path);
        if (persisted.AnimateNinja || persisted.Outfit != NinjaOutfit.Plum || persisted.Scarf != NinjaScarf.Mint)
            throw new Exception("Ninja settings did not persist");
        if (!persisted.Compact || persisted.Theme != WindowTheme.Midnight || persisted.Transparency != 35 ||
            persisted.MeterColors != MeterColors.Ocean || persisted.CheckOnStartup || !persisted.TwelveHour ||
            !HasText(window, "Last refresh") || Math.Abs(Themes.PanelGlass.Opacity - .65) > .001)
            throw new Exception("View or theme did not persist");
        WithDialog(window, "Settings", dialog =>
        {
            Click(dialog, "Reset appearance");
            if (Find<Slider>(dialog).Single().Value != 15 || Math.Abs(Themes.PanelGlass.Opacity - .85) > .001) throw new Exception("Appearance reset failed");
            Click(dialog, "Cancel");
        });
        if (settings.AnimateNinja || settings.Outfit != NinjaOutfit.Plum || settings.Scarf != NinjaScarf.Mint)
            throw new Exception("Cancelling reset changed the ninja");
        if (settings.Theme != WindowTheme.Midnight || settings.Transparency != 35 || Math.Abs(Themes.PanelGlass.Opacity - .65) > .001)
            throw new Exception("Cancel changed preferences");
        Console.WriteLine("PASS appearance, startup update preference, clock format, reset and cancellation");
        if (cards[0].Background != Themes.CardGlass || beforeTheme == Themes.CardGlass.GradientStops[0].Color)
            throw new Exception("Theme did not repaint existing card");
        Click(window, "Detailed view");
        window.UpdateLayout();
        if (Settings.Load(path).Compact || !Find<UsageCard>(window).SequenceEqual(cards) ||
            !HasText(window, "79%")) throw new Exception("Lost card state on view toggle");
        Console.WriteLine("PASS compact toggle, cross-row tile drag, theme picker and persisted settings");
    }

    static void TestOrder(MonitorWindow window, string path, Settings settings)
    {
        window.UpdateLayout();
        var cards = Find<UsageCard>(window).ToList();
        var initial = settings.Accounts.ToArray();
        var top = cards[0].TranslatePoint(new Point(40, 30), window);
        var next = cards[1].TranslatePoint(new Point(40, 30), window);
        window.Drag.Begin(cards[0], top);
        window.Drag.Move(next);
        window.Drag.Cancel();
        if (!settings.Accounts.SequenceEqual(initial)) throw new Exception("Cancelling reordered cards");
        window.Drag.Begin(cards[0], top);
        window.Drag.Move(next);
        window.Drag.Drop();
        window.UpdateLayout();
        if (Settings.Load(path).Accounts[1] != initial[0] || Find<UsageCard>(window).ElementAt(1) != cards[0])
            throw new Exception("Reordering down failed");
        window.Drag.Begin(cards[0], next);
        window.Drag.Move(top);
        window.Drag.Drop();
        if (!Settings.Load(path).Accounts.SequenceEqual(initial) || Find<UsageCard>(window).First() != cards[0])
            throw new Exception("Reordering up failed");
        Console.WriteLine("PASS drag preview, cancellation, both directions and saved order");
    }

    sealed class TestLogin(bool wait = false) : IClaudeLogin
    {
        public string? Used;
        public Task<bool> SignedIn(string profile, CancellationToken token) => Task.FromResult(true);
        public Task SignIn(string profile, CancellationToken token)
        {
            Used = profile;
            return wait ? Task.Delay(Timeout.Infinite, token) : Task.CompletedTask;
        }
    }

    static void TestClaude(Window window, string folder, Settings settings)
    {
        var previous = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
        var local = Directory.CreateDirectory(Path.Combine(folder, "local-claude")).FullName;
        var profiles = Path.Combine(folder, "profiles");
        var fake = new TestLogin();
        void Choose(Editor dialog, TestLogin login)
        {
            dialog.Claude = login;
            dialog.Profiles = profiles;
            Click(dialog, "Claude Code");
            dialog.UpdateLayout();
        }
        try
        {
            Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", local);
            File.WriteAllText(Path.Combine(local, "settings.json"), """{"statusLine":{"command":"custom"}}""");
            WithDialog(window, "Add account", dialog =>
            {
                Choose(dialog, fake);
                Click(dialog, "Use existing login");
            });
            if (ClaudeStatus.Connected(local) || fake.Used != null || settings.Accounts.Count != 3 ||
                !File.ReadAllText(Path.Combine(local, "settings.json")).Contains("custom"))
                throw new Exception("Did not reuse existing login");
            Wait(() => HasText(window, "ClaudeCode_1"));
            bool LauncherVisible(Window owner) => Find<Button>(owner).Any(b => b.IsVisible &&
                System.Windows.Automation.AutomationProperties.GetName(b) == "Open Claude Code for ClaudeCode_1");
            Wait(() => LauncherVisible(window));
            File.WriteAllText(ClaudeStatus.Snapshot(local), """{"five_hour":{"used_percentage":37}}""");
            Click(window, "Refresh now (F5)");
            Wait(() => HasText(window, "63%") && !LauncherVisible(window));
            WithDialog(window, "Edit ClaudeCode_1", dialog =>
            {
                if (!LauncherVisible(dialog)) throw new Exception("Missing launcher in Claude account editor");
                Click(dialog, "Cancel");
            });
            Console.WriteLine("PASS Claude launcher appears during setup, then stays available from Edit");
            var initial = File.ReadAllText(Path.Combine(local, "settings.json"));
            WithDialog(window, "Add account", dialog =>
            {
                Choose(dialog, new TestLogin(true));
                Preview(dialog, "claude-second");
                if (Find<Button>(dialog).Any(b => b.IsVisible && Equals(b.Content, "Use my Claude Code login")))
                    throw new Exception("Duplicate default login offered");
                Click(dialog, "Browser sign-in");
                Click(dialog, "Cancel");
            });
            if (settings.Accounts.Count != 3) throw new Exception("Sign-in cancellation added an account");
            WithDialog(window, "Add account", dialog =>
            {
                Choose(dialog, fake);
                Click(dialog, "Browser sign-in");
            });
            var added = settings.Accounts.Last();
            if (added.Name != "ClaudeCode_2" || added.Location != fake.Used ||
                Path.GetDirectoryName(added.Location) != profiles || File.Exists(Path.Combine(added.Location, "settings.json")) ||
                initial != File.ReadAllText(Path.Combine(local, "settings.json")))
                throw new Exception("Second account setup interfered with the original");
            Console.WriteLine("PASS Claude reuse, duplicate prevention, cancelled sign-in and simulated second login");
        }
        finally { Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", previous); }
    }

    static void TestPhoto(Window owner, string folder)
    {
        // Two equal halves in different colors show whether the selected region survives.
        byte[] pixels = Enumerable.Range(0, 400 * 200)
            .SelectMany(i => i % 400 < 200 ? new byte[] { 0, 0, 255, 255 } : new byte[] { 255, 0, 0, 255 }).ToArray();
        var image = BitmapSource.Create(400, 200, 96, 96, PixelFormats.Bgra32, null, pixels, 400 * 4);
        var photo = PhotoCrop.Encode(image, .5, 0, .5);
        var file = Path.Combine(folder, "avatars.json");
        new Settings { Accounts = [new(Source.Codex, "Example", "", photo)] }.Save(file);
        var badge = Avatar.Badge(Source.Codex, Settings.Load(file).Accounts.Single().Photo);
        var png = (BitmapSource)((ImageBrush)badge.Background).ImageSource;
        byte[] center = new byte[4];
        png.CopyPixels(new Int32Rect(64, 64, 1, 1), center, 4, 0);
        if (png.PixelWidth != 128 || png.PixelHeight != 128 || center[0] != 255 || center[2] != 0)
            throw new Exception("Photo crop or save failed");
        var crop = new PhotoCrop(owner, image) { Opacity = 0, ShowActivated = false };
        crop.Show();
        Find<Slider>(crop).Single().Value = 3;
        crop.UpdateLayout();
        crop.Close();
        Console.WriteLine("PASS square photo region, zoom and settings round trip");
    }

    static void Preview(Editor dialog, string name)
    {
        dialog.UpdateLayout();
        PreviewControl((FrameworkElement)dialog.Content, name);
    }

    static void PreviewControl(FrameworkElement root, string name)
    {
        if (!Environment.GetCommandLineArgs().Contains("--preview")) return;
        root.UpdateLayout();
        var bitmap = new RenderTargetBitmap(3 * (int)Math.Ceiling(root.ActualWidth + root.Margin.Left + root.Margin.Right),
            3 * (int)Math.Ceiling(root.ActualHeight + root.Margin.Top + root.Margin.Bottom), 288, 288, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create($"out/{name}.png");
        encoder.Save(file);
    }

    static void WithDialog(Window window, string action, Action<Editor> edit)
    {
        Exception? failure = null;
        window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var dialog = window.OwnedWindows.OfType<Editor>().Single();
            dialog.Opacity = 0;
            if (dialog.WindowStartupLocation != WindowStartupLocation.CenterScreen) failure = new Exception("Dialog should center on screen");
            try { edit(dialog); }
            catch (Exception e) { failure = e; }
            finally { if (dialog.IsVisible) dialog.Close(); }
        });
        Click(window, action);
        if (failure != null) throw failure;
    }

    static void Wait(Func<bool> condition)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        var stop = DateTime.UtcNow.AddSeconds(4);
        var frame = new DispatcherFrame();
        timer.Tick += (_, _) => { if (condition() || DateTime.UtcNow > stop) frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
        if (!condition()) throw new TimeoutException("Window did not update");
    }

    static void Click(Window window, string tip)
    {
        DependencyObject root = window;
        if (window is MonitorWindow panel)
        {
            window.UpdateLayout();
            if (tip == "Refresh context")
            {
                Find<Button>(window).Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Toggle refresh")
                    .RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,
                        0, System.Windows.Input.MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseRightButtonUpEvent });
                return;
            }
            if (tip is "Add account" or "Send feedback" or "Settings" or "Exit Token Monitor")
            {
                Click(window, "More");
                root = panel.MenuPopup!.Child;
            }
        }
        Find<Button>(root).Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == tip)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    static bool HasText(Window window, string text) => Find<TextBlock>(window).Any(t => t.Text == text);

    static IEnumerable<T> Find<T>(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T item) yield return item;
            foreach (var descendant in Find<T>(child)) yield return descendant;
        }
    }
}
