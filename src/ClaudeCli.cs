using System.Diagnostics;
using System.Text.Json;

namespace TokenMonitor;

interface IClaudeLogin
{
    Task<bool> SignedIn(string profile, CancellationToken token);
    Task SignIn(string profile, CancellationToken token);
}

sealed class ClaudeCli : IClaudeLogin
{
    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    static string Executable()
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
            .Select(p => p.Trim().Trim('"')).Prepend(Path.Combine(Home, ".local", "bin"));
        return paths.Where(Path.IsPathFullyQualified).Select(dir => Path.Combine(dir, "claude.exe"))
            .FirstOrDefault(File.Exists) ?? throw new UsageException("Install Claude Code for Windows, then try again.");
    }

    // A user-level gateway can take precedence over a successful browser login.
    // Scope these overrides to the launcher, including its auth checks. Only
    // non-secret defaults go on the command line. Keep managed settings intact.
    static readonly Dictionary<string, string> SubscriptionEnv = new()
    {
        ["ANTHROPIC_BASE_URL"] = "https://api.anthropic.com",
        ["ANTHROPIC_AUTH_TOKEN"] = "",
        ["ANTHROPIC_API_KEY"] = "",
        ["ANTHROPIC_CUSTOM_HEADERS"] = "",
        ["ANTHROPIC_MODEL"] = "",
        ["ANTHROPIC_DEFAULT_SONNET_MODEL"] = "",
        ["ANTHROPIC_DEFAULT_OPUS_MODEL"] = "",
        ["ANTHROPIC_DEFAULT_HAIKU_MODEL"] = "",
        ["CLAUDE_CODE_USE_BEDROCK"] = "",
        ["CLAUDE_CODE_USE_VERTEX"] = "",
        ["CLAUDE_CODE_USE_FOUNDRY"] = ""
    };

    internal static ProcessStartInfo Command(string profile, bool interactive, params string[] arguments)
        => StartInfo(profile, interactive, false, arguments);

    static ProcessStartInfo StartInfo(string profile, bool interactive, bool usage, params string[] arguments)
    {
        var start = new ProcessStartInfo(Executable())
        {
            WorkingDirectory = Directory.CreateDirectory(Path.Combine(Settings.Folder, "Workspace")).FullName,
            UseShellExecute = false,
            CreateNoWindow = !interactive,
            RedirectStandardInput = usage,
            RedirectStandardOutput = !interactive,
            RedirectStandardError = !interactive
        };
        foreach (var key in SubscriptionEnv.Keys) start.Environment.Remove(key);
        start.Environment.Remove("CLAUDE_CODE_OAUTH_TOKEN");
        start.ArgumentList.Add("--settings");
        if (usage) start.Environment["DISABLE_AUTOUPDATER"] = "1";
        start.ArgumentList.Add(usage
            ? JsonSerializer.Serialize(new { env = SubscriptionEnv, remoteControlAtStartup = false, disableAllHooks = true })
            : JsonSerializer.Serialize(new { env = SubscriptionEnv }));
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        // Explicitly setting the default directory changes where Claude looks
        // for its global state. Inherit the environment for the usual login.
        if (profile.Length != 0)
            start.Environment["CLAUDE_CONFIG_DIR"] = profile;
        return start;
    }

    internal static ProcessStartInfo UsageCommand(string profile) =>
        StartInfo(profile, false, true, "--setting-sources", "", "--strict-mcp-config", "--tools", "",
            "--no-session-persistence", "--output-format", "json", "--print", "/usage");

    public static async Task<Usage> UsageAsync(string profile, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        using var process = Process.Start(UsageCommand(profile)) ?? throw new UsageException("Could not start Claude Code.");
        try
        {
            process.StandardInput.Close();
            process.BeginErrorReadLine();
            var reading = await ClaudeUsage.ReadAsync(process.StandardOutput.BaseStream, timeout.Token).ConfigureAwait(false);
            // Allow the CLI to shut down normally. A descendant holding a pipe
            // open must never delay the card indefinitely.
            timeout.CancelAfter(TimeSpan.FromMilliseconds(500));
            try { await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
            return reading;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new UsageException("Claude’s usage check timed out. Check your connection and refresh.");
        }
        finally
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }

    internal static bool UsesSubscription(JsonElement status) =>
        status.TryGetProperty("loggedIn", out var loggedIn) && loggedIn.ValueKind == JsonValueKind.True &&
        status.TryGetProperty("authMethod", out var method) && method.GetString() == "claude.ai" &&
        status.TryGetProperty("apiProvider", out var provider) && provider.GetString() == "firstParty";

    public async Task<bool> SignedIn(string profile, CancellationToken token) =>
        await ProfileAsync(profile, token) != null;

    public static async Task<LoginInfo?> ProfileAsync(string profile, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        var command = Command(profile, false, "auth", "status", "--json");
        using var check = Process.Start(command) ?? throw new UsageException("Could not check your Claude Code login.");
        check.BeginErrorReadLine();
        try
        {
            var output = await check.StandardOutput.ReadToEndAsync(timeout.Token);
            await check.WaitForExitAsync(timeout.Token);
            using var doc = JsonDocument.Parse(output);
            var root = doc.RootElement;
            if (profile.Length > 0 && root.TryGetProperty("configDirectory", out var actual) &&
                !StringComparer.OrdinalIgnoreCase.Equals(Path.TrimEndingDirectorySeparator(actual.GetString() ?? ""),
                    Path.TrimEndingDirectorySeparator(profile)))
                throw new UsageException("Claude Code opened a different profile. Update Claude Code and try again.");
            return check.ExitCode == 0 && UsesSubscription(root)
                ? LoginInfo.Read(root, "subscriptionType") : null;
        }
        finally { if (!check.HasExited) check.Kill(); }
    }

    public async Task SignIn(string profile, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(profile)) throw new ArgumentException("A separate profile is required.");
        var command = Command(profile, true, "auth", "login", "--claudeai");
        Directory.CreateDirectory(profile);
        // Leave Claude's terminal available for its browser fallback link or
        // an authorization code. Token Monitor never handles either of them.
        using var login = Process.Start(command) ?? throw new UsageException("Could not start Claude Code.");
        try
        {
            await login.WaitForExitAsync(token);
            if (login.ExitCode != 0 || !await SignedIn(profile, token))
                throw new UsageException("Claude sign-in didn’t finish. Try again and complete the browser steps.");
        }
        finally { if (!login.HasExited) login.Kill(); }
    }

    public static async Task OpenAsync(Account account, CancellationToken token)
    {
        if (!await new ClaudeCli().SignedIn(account.Path, token))
            throw new UsageException("No Claude subscription login was detected for this card. Use Add account → Claude Code → Sign in with Claude in your browser.");
        token.ThrowIfCancellationRequested();
        var command = Command(account.Path, true);
        using var terminal = Process.Start(command) ?? throw new UsageException("Could not open Claude Code.");
    }
}
