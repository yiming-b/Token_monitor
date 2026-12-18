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

    internal static ProcessStartInfo Command(string profile, string arguments, bool interactive)
    {
        var start = new ProcessStartInfo(Executable(), arguments)
        {
            WorkingDirectory = Home,
            UseShellExecute = false,
            CreateNoWindow = !interactive,
            RedirectStandardOutput = !interactive,
            RedirectStandardError = !interactive
        };
        // Explicitly setting the default directory changes where Claude looks
        // for its global state. Inherit the environment for the usual login.
        if (profile.Length != 0)
        {
            start.Environment["CLAUDE_CONFIG_DIR"] = profile;
            foreach (var key in new[] { "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "CLAUDE_CODE_OAUTH_TOKEN" })
                start.Environment.Remove(key);
        }
        return start;
    }

    public async Task<bool> SignedIn(string profile, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        var command = Command(profile, "auth status --json", false);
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
            return check.ExitCode == 0 && root.GetProperty("loggedIn").GetBoolean()
                && root.GetProperty("authMethod").GetString() is "claude.ai" or "oauth_token";
        }
        finally { if (!check.HasExited) check.Kill(); }
    }

    public async Task SignIn(string profile, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(profile)) throw new ArgumentException("A separate profile is required.");
        var command = Command(profile, "auth login --claudeai", true);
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

    public static void Open(Account account)
    {
        var command = Command(account.Path, "", true);
        command.WorkingDirectory = Directory.CreateDirectory(Path.Combine(Settings.Folder, "Workspace")).FullName;
        using var terminal = Process.Start(command) ?? throw new UsageException("Could not open Claude Code.");
    }
}
