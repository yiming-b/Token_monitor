using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TokenMonitor;

static class Tests
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        Console.WriteLine("PASS " + message);
    }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--codex-live"))
        {
            using var reader = new CodexReader(new Account(Source.Codex, "ChatGPT"));
            foreach (bool force in new[] { false, true })
            {
                var live = reader.ReadAsync(default, force).GetAwaiter().GetResult();
                foreach (var w in live.Windows)
                    Console.WriteLine($"{w.Label} expired={w.Expired(DateTimeOffset.UtcNow)}, hasReset={w.Reset != null}, empty={w.Remaining == 0}");
                Check(live.Windows.Count > 0, "Codex returned limits");
            }
            return;
        }
        if (args.Contains("--updates-live") || args.Contains("--download-test"))
        {
            var latest = WindowsRelease.LatestAsync().GetAwaiter().GetResult();
            Console.WriteLine($"GitHub returned {latest.Number} at {latest.Installer}");
            if (args.Contains("--download-test"))
            {
                var folder = Directory.CreateTempSubdirectory("TokenMonitor-Test-");
                var file = latest.DownloadAsync(default, folder.FullName).GetAwaiter().GetResult();
                try
                {
                    Check(File.ReadAllText(file + ":Zone.Identifier").Contains("ZoneId=3"),
                        "verified live package retains Internet origin");
                }
                finally { File.Delete(file); folder.Delete(); }
                Check(!File.Exists(file), "download test removed its temporary package without installing");
            }
            return;
        }
        TestReleases();
        TestReset();
        if (args.Contains("--claude-live"))
        {
            var card = Settings.Load(Settings.FileName).Accounts.FirstOrDefault(a => a.Source == Source.Claude)
                ?? new Account(Source.Claude, "ClaudeCode_1");
            var command = ClaudeCli.UsageCommand(card.Path);
            Check(command.CreateNoWindow && command.RedirectStandardInput && command.RedirectStandardOutput &&
                command.RedirectStandardError && command.ArgumentList.Skip(2).SequenceEqual(new[] {
                    "--setting-sources", "", "--strict-mcp-config", "--tools", "", "--no-session-persistence",
                    "--output-format", "json", "--print", "/usage" }), "Claude uses isolated print mode");
            using var reader = IUsageReader.For(card);
            var start = DateTimeOffset.UtcNow;
            var first = reader.ReadAsync(default).GetAwaiter().GetResult();
            var second = reader.ReadAsync(default, true).GetAwaiter().GetResult();
            Check(first.Observed >= start && second.Observed > first.Observed && second.Windows.Count > 0 &&
                reader.Warning == null, "Claude /usage refresh advances snapshot time");
            Console.WriteLine("Live Claude limits: " + string.Join(", ", second.Windows.Select(w => w.Label +
                (w.Reset != null ? " with reset" : ""))));
            return;
        }
        string path = Directory.CreateTempSubdirectory("token-monitor-test-").FullName;
        try
        {
            Check(Settings.Interval("1", false) == 1 && Settings.Interval("3600", false) == 3600 &&
                Settings.Interval("60", true) == 3600, "interval boundaries");
            Check(new[] { "0", "-1", "3601", "1.5", "x", "999999999999" }.All(s =>
                Settings.Interval(s, false) == null) && Settings.Interval("61", true) == null, "invalid intervals");
            var sample = new Settings { Seconds = null, Pinned = true };
            sample.Accounts.Add(new Account(Source.Claude, "ClaudeCode_1", path));
            sample.Accounts[0] = sample.Accounts[0] with { Name = "Research" };
            var config = Path.Combine(path, "monitor.json");
            File.WriteAllText(config, """{"Theme":"Forest","Accounts":[]}""");
            Check(new Settings() is { Seconds: null, Ninja: false, Compact: false, Pinned: false }, "manual, detailed, normal defaults");
            var previous = Settings.Load(config);
            var afternoon = new DateTime(2026, 1, 1, 13, 4, 39);
            Check(previous.Time(afternoon) == "13:04" && (previous with { TwelveHour = true }).Time(afternoon) == "01:04 PM", "minute-only toolbar clocks");
            Check(!previous.Ninja && previous.Theme == WindowTheme.Forest && previous.Transparency == 15 && previous.CheckOnStartup && !previous.TwelveHour
                && previous.MeterColors == MeterColors.Automatic, "older appearance preferences load with defaults");
            using (var locked = File.Open(config, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var release = Task.Run(() => { Thread.Sleep(40); locked.Close(); });
                sample.Save(config);
                release.GetAwaiter().GetResult();
            }
            var saved = Settings.Load(config);
            Check(saved.Seconds == null && saved.Pinned && saved.Accounts.SequenceEqual(sample.Accounts),
                "manual mode, multiple profiles and renamed account persist");
            Check(saved.Accounts[0].DisplayName("test@example.com") == "Research" &&
                saved.Accounts[1].DisplayName("test@example.com") == "test@example.com" &&
                new Account(Source.Codex, "ChatGPT_2").DisplayName("second@example.com") == "second@example.com",
                "legacy numbered names use login and custom labels survive");
            Check(new Account(Source.Claude, "ClaudeCode_1", AutomaticName: false, Tier: "Max 5x")
                .Subtitle("team") == "Claude Code · Max 5x" &&
                sample.Accounts[0].Subtitle("edu_plus") == "ChatGPT · Codex · Edu Plus",
                "manual and automatic tier labels");
            Check(new Account(Source.Codex, "Other", path + "\\").SameProfile(new(Source.Codex, "One", path))
                && !sample.Accounts[0].SameProfile(sample.Accounts[1]), "duplicate profile detection");

            using var raw = JsonDocument.Parse("""
                {"rateLimits":{"primary":{"usedPercent":70,"windowDurationMins":10080},
                "secondary":{"usedPercent":13,"windowDurationMins":300}}}
                """);
            var result = Usage.FromCodex(raw.RootElement);
            Check(result.Weekly?.Remaining == 30 && result.FiveHour?.Remaining == 87, "duration-based mapping");
            using var single = JsonDocument.Parse("""
                {"rateLimits":{"primary":{"usedPercent":4,"windowDurationMins":15},
                "secondary":{"usedPercent":0,"windowDurationMins":10080}}}
                """);
            var partial = Usage.FromCodex(single.RootElement);
            Check(partial.FiveHour == null && partial.Weekly?.Remaining == 100 &&
                partial.Windows[0].Label == "15 min" && partial.Windows[0].Remaining == 96,
                "short windows use the reported duration");
            using var free = JsonDocument.Parse("""
                {"rateLimits":{"planType":"free","primary":{"usedPercent":0,"windowDurationMins":43200,
                "resetsAt":1900000000},"secondary":null}}
                """);
            var monthly = Usage.FromCodex(free.RootElement);
            Check(monthly.Plan == "free" && monthly.Windows.Single().Label == "30 days" &&
                monthly.Windows.Single().Remaining == 100 && monthly.Windows.Single().Reset?.ToUnixTimeSeconds() == 1900000000 &&
                monthly.FiveHour == null && monthly.Weekly == null, "Free profile uses its single 30-day window");
            using var emptyWindows = JsonDocument.Parse("""
                {"rateLimits":{"primary":{"windowDurationMins":0,"usedPercent":0},"secondary":null}}
                """);
            bool missing = false;
            try { Usage.FromCodex(emptyWindows.RootElement); } catch (UsageException) { missing = true; }
            Check(missing, "missing limits never become a full allowance");

            var file = Path.Combine(path, "settings.json");
            File.WriteAllText(file, """{"theme":"dark","statusLine":{"command":"my-script"}}""");
            bool refused = false;
            try { ClaudeStatus.Configure(path, true); } catch (UsageException) { refused = true; }
            Check(refused && File.ReadAllText(file).Contains("my-script"), "existing Claude command protected");
            File.WriteAllText(file, """{"theme":"dark"}""");
            ClaudeStatus.Configure(path, true);
            Check(File.ReadAllText(file).Contains("--claude-status") && Directory.GetFiles(path, "*.bak").Length == 1,
                "status line connected with backup");
            ClaudeStatus.Configure(path, false);
            Check(File.ReadAllText(file).Contains("dark") && !File.ReadAllText(file).Contains("statusLine"),
                "disconnect preserves unrelated settings");
            var input = new StringReader("""
                {"session_id":"private_info","rate_limits":{"five_hour":{"used_percentage":100,"resets_at":1},
                "seven_day":{"used_percentage":32.5}}}
                """);
            ClaudeStatus.Capture(path, input, TextWriter.Null);
            var snapshot = ClaudeStatus.Snapshot(path);
            Check(!File.ReadAllText(snapshot).Contains("private_info"), "capture discards unrelated fields");
            var usage = new SnapshotReader(sample.Accounts[1]).ReadAsync(default).GetAwaiter().GetResult();
            Check(usage.FiveHour?.Remaining == 0 && usage.FiveHour.Expired(DateTimeOffset.Now)
                && usage.Weekly?.Remaining == 67.5, "Claude snapshot and expiration");
            var current = TestClaudeUsage();
            int calls = 0;
            using var simulated = new SnapshotReader(sample.Accounts[1],
                (_, _) => Task.FromResult<LoginInfo?>(new("test@example.com", "team")),
                (_, _) => ++calls == 1 ? Task.FromResult(current) : throw new UsageException("Rate limited"));
            var captured = simulated.ReadAsync(default, true).GetAwaiter().GetResult();
            var cached = simulated.ReadAsync(default).GetAwaiter().GetResult();
            var retry = simulated.ReadAsync(default, true).GetAwaiter().GetResult();
            Check(calls == 2 && captured == current && cached == current && retry == current && simulated.Warning == "Rate limited",
                "manual checks bypass throttle, failed probe retains original timestamp");
            using var unavailable = new SnapshotReader(new Account(Source.Claude, "Error", Path.Combine(path, "no-snapshot")),
                (_, _) => Task.FromResult<LoginInfo?>(new("test@example.com", "team")),
                (_, _) => throw new UsageException("Timed out"));
            try { unavailable.ReadAsync(default).GetAwaiter().GetResult(); throw new Exception("Missing error"); }
            catch (UsageException e) { Check(e.Message == "Timed out", "first failure keeps the specific usage error"); }
            File.WriteAllText(snapshot, """{"five_hour":{"used_percentage":-1}}""");
            bool invalid = false;
            try { new SnapshotReader(sample.Accounts[1]).ReadAsync(default).GetAwaiter().GetResult(); }
            catch (JsonException) { invalid = true; }
            Check(invalid, "invalid readings rejected");
            using var gateway = JsonDocument.Parse("""
                {"loggedIn":true,"authMethod":"oauth_token","apiProvider":"firstParty"}
                """);
            using var team = JsonDocument.Parse("""
                {"loggedIn":true,"authMethod":"claude.ai","apiProvider":"firstParty","subscriptionType":"team"}
                """);
            Check(!ClaudeCli.UsesSubscription(gateway.RootElement) && ClaudeCli.UsesSubscription(team.RootElement),
                "distinguish gateway credentials from a Claude Team browser login");
            if (args.Contains("--live"))
            {
                var claude = new ClaudeCli();
                var profile = ClaudeCli.ProfileAsync("", default).GetAwaiter().GetResult();
                Console.WriteLine($"Claude login present: {profile?.Login != null}, tier: {profile?.Tier}");
                var empty = Directory.CreateDirectory(Path.Combine(path, "empty-claude")).FullName;
                Check(!claude.SignedIn(empty, default).GetAwaiter().GetResult(), "separate Claude account starts signed out");
                var auth = ClaudeCli.Command(empty, true, "auth", "login", "--claudeai");
                Check(auth.Environment["CLAUDE_CONFIG_DIR"] == empty && !auth.RedirectStandardOutput &&
                    !auth.RedirectStandardInput, "Claude sign-in uses isolated profile and interactive browser fallback");
                var open = ClaudeCli.Command("", true);
                var status = ClaudeCli.Command("", false, "auth", "status", "--json");
                Check(open.ArgumentList.Count == 2 && open.ArgumentList[0] == "--settings" &&
                    open.ArgumentList[1] == status.ArgumentList[1] && open.ArgumentList[1] == auth.ArgumentList[1] &&
                    status.WorkingDirectory == open.WorkingDirectory, "Claude checks, login and launch use the same settings");
                using var scoped = JsonDocument.Parse(open.ArgumentList[1]);
                var env = scoped.RootElement.GetProperty("env");
                Check(env.GetProperty("ANTHROPIC_BASE_URL").GetString() == "https://api.anthropic.com" &&
                    new[] { "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_CUSTOM_HEADERS", "ANTHROPIC_MODEL" }
                    .All(k => env.GetProperty(k).GetString() == "" && !open.Environment.ContainsKey(k)),
                    "session clears gateway headers, credentials and model overrides");
                var command = CodexReader.LoginCommand(path);
                Check(command.Environment["CODEX_HOME"] == path && command.Arguments == "login",
                    "browser login uses a separate Codex home");
                if (File.Exists(Settings.FileName))
                {
                    var existing = Settings.Load(Settings.FileName);
                    var copy = Path.Combine(path, "local-copy.json");
                    existing.Save(copy);
                    Check(Settings.Load(copy).Accounts.SequenceEqual(existing.Accounts), "installed settings compatibility");
                    foreach (var card in existing.Accounts.Where(a => a.Source == Source.Claude &&
                        File.Exists(ClaudeStatus.Snapshot(a.Location))))
                    {
                        using var liveReader = IUsageReader.For(card);
                        var reading = liveReader.ReadAsync(default).GetAwaiter().GetResult();
                        Check(reading.FiveHour != null || reading.Weekly != null, "installed Claude card reads real usage");
                        Check(liveReader.Identity is { Login.Length: > 0, Tier.Length: > 0 },
                            "installed Claude login and tier are available");
                    }
                    if (args.Contains("--profiles"))
                        foreach (var card in existing.Accounts.Where(a => a.Source == Source.Codex && a.Path.Length > 0))
                        {
                            using var extraReader = IUsageReader.For(card);
                            var reading = extraReader.ReadAsync(default).GetAwaiter().GetResult();
                            Check(extraReader.Identity is { Login.Length: > 0, Tier.Length: > 0 },
                                "additional Codex profile has login and tier");
                            Check(reading.Windows.Count > 0, "separate Codex profile reads live " +
                                string.Join(" + ", reading.Windows.Select(w => $"{w.Label} ({w.Display})")));
                        }
                }
                using var reader = new CodexReader(sample.Accounts[0]);
                for (int i = 1; i <= 2; i++)
                {
                    var live = reader.ReadAsync(default).GetAwaiter().GetResult();
                    Check(reader.Identity is { Login.Length: > 0, Tier.Length: > 0 }, "default Codex profile has login and tier");
                    Check(live.Windows.Count > 0, $"live Codex refresh {i} " +
                        string.Join(" + ", live.Windows.Select(w => w.Label)));
                }
            }
            if (args.Contains("--preview") || args.Contains("--ui"))
            {
                var app = new App { ResourcesOnly = true, ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.InitializeComponent();
                if (args.Contains("--preview")) Preview(Path.Combine(path, "preview.json"));
                if (args.Contains("--ui")) Smoke.Run(path);
            }
        }
        finally { Directory.Delete(path, true); }
    }

    static void TestReset()
    {
        var now = DateTimeOffset.UtcNow;
        Usage stale = new([new Quota(10080, 0, now.AddMinutes(-1))], now);
        Usage fresh = new([new Quota(300, 68, now.AddHours(1)), new Quota(10080, 93, now.AddDays(6))], now);
        int retries = 0;
        Usage Read(Func<Task<Usage>> call) =>
            CodexReader.Fresh(_ => call(), () => retries++, default).GetAwaiter().GetResult();
        var reset = Read(() => Task.FromResult(retries == 0 ? stale : fresh));
        Check(reset == fresh && retries == 1, "expired weekly quota reconnects and uses the actual new allowance");
        retries = 0;
        var resumed = Read(() => retries == 0 ? throw new IOException("closed pipe") : Task.FromResult(fresh));
        Check(resumed == fresh && retries == 1, "broken Codex connection recovers within one refresh");
        retries = 0;
        try { Read(() => Task.FromResult(stale)); throw new Exception("Stale report was accepted"); }
        catch (UsageException) { Check(retries == 1, "expired responses stop after one retry without assuming 100%"); }
        retries = 0;
        var partial = Read(() => Task.FromResult(new Usage([fresh.FiveHour!, stale.Weekly!], now)));
        Check(partial.FiveHour?.Remaining == 68 && partial.Weekly!.Expired(now) && retries == 1,
            "unexpired session remains visible during delayed weekly rollover");
    }

    static void TestReleases()
    {
        var release = WindowsRelease.Latest("""
            [
              {"tag_name":"v0.9.4","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.9.4-windows-x64.msi","state":"uploaded"}]},
              {"tag_name":"v1.1.0","draft":false,"prerelease":true,"assets":[{"name":"TokenMonitor-1.1.0-windows-x64.msi","state":"uploaded"}]},
              {"tag_name":"v0.11.0","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.11.0-macos-universal.pkg","state":"uploaded"}]},
              {"tag_name":"v0.10.0","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.10.0-windows-x64.msi","state":"uploaded","digest":"sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"}]},
              {"tag_name":"v1.2.0","draft":true,"prerelease":false,"assets":[{"name":"TokenMonitor-1.2.0-windows-x64.msi","state":"uploaded"}]}
            ]
            """u8.ToArray());
        Check(release.Number == new Version(0,10,0) &&
              release.Installer == "https://github.com/yiming-b/Token_monitor/releases/download/v0.10.0/TokenMonitor-0.10.0-windows-x64.msi",
            "latest stable Windows installer across platform-specific releases");
        try { WindowsRelease.Latest("[]"u8.ToArray()); throw new Exception("Missing release accepted"); }
        catch (InvalidDataException) { Check(true, "missing MSI handled"); }
        foreach (var bad in new[] { release, release with { Digest = null } })
        {
            try { bad.StageAsync("wrong"u8.ToArray(), default).GetAwaiter().GetResult(); throw new Exception("Accepted invalid digest"); }
            catch (InvalidDataException) { Check(true, "reject mismatched or missing installer digest"); }
        }
        Check(Path.IsPathFullyQualified(WindowsRelease.Downloads()), "resolve Windows Downloads location");
        var folder = Directory.CreateTempSubdirectory("TokenMonitor-Test-");
        try
        {
            var first = release.StageAsync("abc"u8.ToArray(), default, folder.FullName).GetAwaiter().GetResult();
            var second = release.StageAsync("abc"u8.ToArray(), default, folder.FullName).GetAwaiter().GetResult();
            Check(first != second && File.ReadAllText(first) == "abc" && File.ReadAllText(second) == "abc"
                && folder.GetFiles().Length == 2 && second.EndsWith(" (1).msi"), "verified downloads retained without overwriting");
            try { release.StageAsync("abc"u8.ToArray(), new CancellationToken(true), folder.FullName).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { }
            Check(folder.GetFiles().Length == 2, "cancel leaves completed installers alone");
        }
        finally { folder.Delete(true); }
    }

    static Usage TestClaudeUsage()
    {
        var now = DateTimeOffset.Parse("2026-12-31T23:30:00Z");
        Usage Report(string text, bool failed = false, int turns = 0) => ClaudeUsage.Parse(
            JsonSerializer.SerializeToElement(new { result = text, is_error = failed, num_turns = turns }), now);
        const string report = """
            Current week (all models): 28% used · day 2 of 7 · resets Jan 5, 1pm (America/New_York)
            Current session: 7% used · 1h 8m of 5h · resets Dec 31, 8:10pm (America/New_York)
            Current week (Sonnet): 92% used
            """;
        var both = Report(report);
        Check(both.Windows.Count == 2 && both.Windows[0].Remaining == 93 && both.Windows[1].Remaining == 72 &&
            both.FiveHour?.Reset == DateTimeOffset.Parse("2027-01-01T01:10:00Z") &&
            both.Weekly?.Reset == DateTimeOffset.Parse("2027-01-05T18:00:00Z"),
            "Claude print report, all-model weekly allowance, time zone and year rollover");
        Check(Report("Current session: 0% used").Windows.Single().Remaining == 100 &&
            Report("Current week (all models): 12.5% remaining").Windows.Single() is { Minutes: 10080, Remaining: 12.5 },
            "session-only and weekly-only Claude usage");
        foreach (var (message, expected, failed, turns) in new[] {
            ("Current session: 101% used\nCurrent week (Opus): 20% used", "no supported limits", false, 0),
            ("429 Too Many Requests", "limiting usage checks", true, 0),
            ("Not logged in", "new login", true, 0),
            ("Network error", "connection", true, 0),
            (report, "no supported limits", false, 1),
            (report, "no supported limits", true, 0) })
        {
            try { Report(message + " PRIVATE", failed, turns); throw new Exception("Invalid response accepted"); }
            catch (UsageException e) { Check(e.Message.Contains(expected) && !e.Message.Contains("PRIVATE"), expected); }
        }
        var payload = JsonSerializer.SerializeToUtf8Bytes(new { meta = new { test = true }, padding = new string('x', 9000), result = report });
        using var stream = new MemoryStream(payload);
        var current = ClaudeUsage.ReadAsync(stream, default).GetAwaiter().GetResult();
        Check(current.FiveHour?.Remaining == 93 && current.Weekly?.Remaining == 72, "split Claude JSON response");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try { ClaudeUsage.ReadAsync(stream, cancelled.Token).GetAwaiter().GetResult(); throw new Exception("Expected cancellation"); }
        catch (OperationCanceledException) { Check(true, "cancel Claude response read"); }
        return current;
    }

    static void Preview(string path)
    {

        var settings = new Settings();
        settings.Accounts.Add(new Account(Source.Claude, "ClaudeCode_1"));
        settings.Accounts.Add(new Account(Source.Codex, "ChatGPT_2"));
        var window = new MonitorWindow(settings, path, lookupClaude: false);
        var root = (FrameworkElement)window.Content;
        var now = DateTimeOffset.Now;

        void Layout()
        {
            root.InvalidateMeasure();
            root.Measure(new Size(window.Width, 1000));
            root.Arrange(new Rect(0, 0, window.Width, root.DesiredSize.Height));
            root.UpdateLayout();
        }
        Layout();
        var cards = Descendants(root).OfType<UsageCard>().ToList();
        Check(cards.Count == 3, "three account cards visible");
        cards[0].Render(new([new(300, 86, now.AddMinutes(125)), new(10080, 48, now.AddHours(84))], now, "edu_plus"), null,
            new("alex@campus.example", "edu_plus"));
        cards[1].Render(new([new(300, 19, now.AddMinutes(39)), new(10080, 8, now.AddHours(12))], now), null,
            new("alex@studio.example", "team"));
        cards[2].Render(new([new(43200, 100, now.AddDays(29).AddHours(20))], now, "free"), null,
            new("alex@example.com", "free"));
        // Keep the clock consistent across demo captures. Reset timers still use live offsets.
        var previewTime = DateTime.Today.AddHours(13).AddMinutes(35);
        window.UpdateStamp(previewTime);
        Layout();
        Layout();
        Check(cards.All(card => Descendants(card).OfType<System.Windows.Controls.Button>()
            .Any(b => b.Opacity == 0 && !b.IsHitTestVisible)), "edit pencils hidden while idle");
        Check(cards[1].DisplayName == "alex@studio.example" && cards[1].DetectedTier == "team" &&
            !Descendants(cards[1]).OfType<System.Windows.Controls.TextBlock>().Any(t => t.Text.Contains("Snapshot")) &&
            Descendants(root).OfType<System.Windows.Controls.TextBlock>().Any(t => t.Text == "Last refresh"),
            "Claude identity on card, timestamp in toolbar");
        Check(Descendants(cards[1]).OfType<System.Windows.Controls.Button>()
            .All(b => b.Visibility != Visibility.Visible || b.ToolTip?.ToString()?.Contains("/usage") != true),
            "Claude launcher hidden after a reading");
        var meter = Descendants(cards[2]).OfType<System.Windows.Controls.TextBlock>().Single(b => b.Text == "30 days");
        Check(((FrameworkElement)((FrameworkElement)meter.Parent).Parent).ActualWidth > 280,
            "single window uses full card width");
        Console.WriteLine($"Height {root.DesiredSize.Height} actual {root.ActualHeight}");
        Directory.CreateDirectory("out");
        void SavePreview(string filename)
        {
            Layout();
            Layout();
            var bitmap = new RenderTargetBitmap(3 * (int)window.Width, 3 * (int)Math.Ceiling(root.DesiredSize.Height), 288, 288, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create($"out/{filename}.png");
            encoder.Save(stream);
        }
        SavePreview("preview");
        var title = Descendants(root).OfType<System.Windows.Controls.TextBlock>().First(t => t.Text == "Last refresh");
        var banner = Descendants(root).OfType<System.Windows.Controls.Border>().Last(b => Descendants(b).Contains(title));
        var fullHeight = banner.ActualHeight;
        bool NamesVisible() => cards.All(c => Descendants(c).OfType<System.Windows.Controls.TextBlock>()
            .Any(t => t.Text == c.DisplayName && t.Visibility == Visibility.Visible));
        window.SetCompact(true, false);
        foreach (var theme in Enum.GetValues<WindowTheme>())
        {
            Themes.Apply(theme);
            SavePreview($"compact-{theme}");
            Check(banner.ActualHeight < fullHeight && cards.All(c => !Descendants(c)
                .OfType<System.Windows.Controls.TextBlock>().Any(t => t.Text == c.DisplayName && t.Visibility == Visibility.Visible)),
                "compact banner and no visible names");
            Check(cards.All(c => Math.Abs(c.ActualHeight - c.ActualWidth) < .1 && c.ActualWidth is > 100 and < 125),
                $"square compact cards in {theme}");
        }
        Themes.Apply(WindowTheme.Light);
        var refreshSwitch = Descendants(root).OfType<System.Windows.Controls.Button>().Single(b =>
            System.Windows.Automation.AutomationProperties.GetName(b) == "Toggle refresh");
        var refreshNow = Descendants(root).OfType<System.Windows.Controls.Button>().Single(b =>
            System.Windows.Automation.AutomationProperties.GetName(b) == "Refresh now (F5)");
        var icons = Descendants(root).OfType<System.Windows.Shapes.Path>().Where(p => p.Tag is ToolbarGlyph.Symbol).ToList();
        var centerY = icons[0].TranslatePoint(new Point(8, 8), root).Y;
        Check(icons.Count == 5 && icons.All(p => p.ActualHeight == 16 && p.ActualWidth == 16 &&
            p.StrokeThickness == 1.4 && Math.Abs(p.TranslatePoint(new Point(8, 8), root).Y - centerY) < .01),
            "toolbar glyphs share a centered 16 by 16 square and stroke width");
        var manualPosition = refreshSwitch.TranslatePoint(new Point(), root);
        Check(refreshNow.TranslatePoint(new Point(), root).X + refreshNow.ActualWidth <= manualPosition.X,
            "manual refresh button sits to the left of the switch");
        refreshSwitch.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        SavePreview("auto");
        Check(refreshSwitch.TranslatePoint(new Point(), root) == manualPosition,
            "automatic clock stays in the gearshift position");
        refreshSwitch.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        window.CycleWindowMode();
        SavePreview("ninja");
        window.CycleWindowMode();
        SavePreview("pinned");
        window.CycleWindowMode();
        window.SetCompact(false, false);
        Themes.Apply(WindowTheme.Midnight);
        SavePreview("detailed-dark");
        Check(NamesVisible() && banner.ActualHeight == fullHeight, "detailed view restores names and banner");
        Themes.Apply(WindowTheme.Light);
        foreach (var (count, width) in new[] { (0,266), (1,266), (2,280), (4,280), (5,402) })
        {
            settings = new Settings { Compact = true, Accounts = Enumerable.Range(1, count)
                .Select(i => new Account(Source.Claude, $"ClaudeCode_{i}", $"test{i}")).ToList() };
            window = new MonitorWindow(settings, path, lookupClaude: false);
            settings.TwelveHour = count == 1;
            root = (FrameworkElement)window.Content;
            Layout();
            foreach (var card in Descendants(root).OfType<UsageCard>())
                card.Render(new([new(300, 71, now.AddHours(2)), new(10080, 90, now.AddDays(2))], now, "team"), null,
                    new("example@studio.example", "team"));
            window.UpdateStamp(previewTime);
            SavePreview($"tiles-{count}");
            Check(window.Width == width && Descendants(root).OfType<UsageCard>().All(c =>
                count == 1 ? c.ActualWidth > 200 && c.ActualHeight == 114 : c.ActualWidth is >= 113 and <= 115 && Math.Abs(c.ActualHeight - c.ActualWidth) < 1),
                $"adaptive compact panel for {count} accounts");
        }
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
}
