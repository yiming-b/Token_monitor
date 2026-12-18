using Microsoft.Win32;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace TokenMonitor;

interface IUsageReader : IDisposable
{
    LoginInfo? Identity { get; }
    Task<Usage> ReadAsync(CancellationToken cancellation, bool force = false);
    string? Warning => null;

    static IUsageReader For(Account account, bool lookupClaude = true) => account.Source switch
    {
        Source.Codex => new CodexReader(account),
        Source.Claude when lookupClaude => new SnapshotReader(account, ClaudeCli.ProfileAsync, ClaudeTerminal.Run),
        _ => new SnapshotReader(account)
    };
}

sealed class SnapshotReader(Account account,
    Func<string, CancellationToken, Task<LoginInfo?>>? profile = null,
    Func<string, CancellationToken, Usage?>? probe = null) : IUsageReader
{
    public LoginInfo? Identity { get; private set; }
    public string? Warning { get; private set; }
    Usage? live;
    DateTimeOffset nextCheck, lastAttempt;
    DateTimeOffset nextLookup;

    public async Task<Usage> ReadAsync(CancellationToken cancellation, bool force = false)
    {
        var claude = account.Source == Source.Claude;
        // A one-second snapshot interval shouldn't launch the CLI every second.
        if (profile != null && (force || DateTimeOffset.UtcNow >= nextLookup))
        {
            nextLookup = DateTimeOffset.UtcNow.AddMinutes(5);
            try
            {
                var current = await profile(account.Path, cancellation);
                if (current?.Login != Identity?.Login) live = null;
                Identity = current;
            }
            catch (Exception) when (!cancellation.IsCancellationRequested)
            {
                // A local snapshot remains usable if the CLI is temporarily unavailable.
                nextLookup = DateTimeOffset.UtcNow.AddMinutes(1);
            }
        }
        var path = claude ? ClaudeStatus.Snapshot(account.Location) : account.Location;
        if (claude && probe != null && (force || DateTimeOffset.UtcNow >= nextCheck))
        {
            lastAttempt = DateTimeOffset.UtcNow;
            Usage? fresh = null;
            if (Identity != null)
            {
                try { fresh = await Task.Run(() => probe(account.Path, cancellation), cancellation); }
                catch (Exception) when (!cancellation.IsCancellationRequested) { }
            }
            cancellation.ThrowIfCancellationRequested();
            if (fresh != null) live = fresh;
            Warning = fresh == null ? "Live check unavailable. Run /usage in Claude Code." : null;
            nextCheck = DateTimeOffset.UtcNow.AddMinutes(5);
            if (fresh != null)
                foreach (var q in fresh.Windows)
                    if (q.Reset is { } reset && reset > fresh.Observed && reset < nextCheck)
                        nextCheck = reset.AddSeconds(1);
        }
        if (live != null && (!File.Exists(path) || File.GetLastWriteTimeUtc(path) <= live.Observed.UtcDateTime))
            return live;
        if (!File.Exists(path))
        {
            if (!claude) throw new UsageException("Snapshot file not found.");
            throw new UsageException(ClaudeStatus.Connected(account.Location)
                ? "Open Claude Code, enter /usage, then refresh here."
                : "Use the pencil to turn on Claude usage reporting.");
        }
        var observed = File.GetLastWriteTimeUtc(path);
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(path, cancellation));
        if (!claude) Identity = LoginInfo.Read(doc.RootElement, "subscription_tier");
        var usage = claude ? Usage.FromSnapshot(doc.RootElement, observed) : Usage.FromFile(doc.RootElement, observed);
        if (usage.Windows.Count == 0)
            throw new UsageException("No 5-hour or weekly data in snapshot.");
        if (claude && observed > lastAttempt) Warning = null;
        return usage;
    }

    public void Dispose() { }
}

// One stdio app server per signed-in profile. Unlike a model request, a
// rateLimits/read call does not start a thread or send a prompt.
sealed class CodexReader(Account account) : IUsageReader
{
    public LoginInfo? Identity { get; private set; }
    Process? server;
    int sequence;
    static readonly Lazy<string?> Binary = new(Locate);

    internal static ProcessStartInfo LoginCommand(string folder)
    {
        var binary = Binary.Value ?? throw new UsageException("Install Codex and restart Token Monitor.");
        var start = new ProcessStartInfo(binary, "login")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.Environment["CODEX_HOME"] = folder;
        return start;
    }

    public static async Task SignIn(string folder, CancellationToken token)
    {
        var start = LoginCommand(folder);
        Directory.CreateDirectory(folder);
        using var login = Process.Start(start) ?? throw new UsageException("Could not launch Codex.");
        login.BeginErrorReadLine();
        login.BeginOutputReadLine();
        try
        {
            await login.WaitForExitAsync(token);
            if (login.ExitCode != 0)
                throw new UsageException("Sign-in didn't finish. Retry or select a signed-in Codex folder.");
        }
        finally
        {
            // Close only the CLI listener. The browser belongs to the user.
            if (!login.HasExited) login.Kill();
        }
    }

    static string? Locate()
    {
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim().Trim('"')).Where(Path.IsPathFullyQualified);
        foreach (var dir in paths)
        {
            var exe = Path.Combine(dir, "codex.exe");
            if (File.Exists(exe)) return exe;
            // npm distributions put the binary below the package's vendor folder.
            var npm = Path.Combine(dir, "node_modules", "@openai", "codex");
            foreach (var root in new[] { npm, Path.Combine(npm, "node_modules", "@openai", "codex-win32-x64") })
            {
                var native = Path.Combine(root, "vendor", "x86_64-pc-windows-msvc", "codex", "codex.exe");
                if (File.Exists(native)) return native;
            }
        }

        // When launched from Explorer, the Codex desktop app isn't usually on PATH.
        using var packages = Registry.CurrentUser.OpenSubKey(
            @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
        if (packages != null)
            foreach (var key in packages.GetSubKeyNames().Where(x => x.StartsWith("OpenAI.Codex_")
                && x.EndsWith("__2p2nqsd0c76g0")).OrderDescending())
            {
                using var package = packages.OpenSubKey(key);
                if (package?.GetValue("PackageRootFolder") is string folder)
                {
                    var exe = Path.Combine(folder, "app", "resources", "codex.exe");
                    if (File.Exists(exe)) return exe;
                }
            }
        return null;
    }

    public async Task<Usage> ReadAsync(CancellationToken cancellation, bool force = false)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        try
        {
            token.ThrowIfCancellationRequested();
            if (server == null || server.HasExited)
            {
                Dispose();
                if (!Directory.Exists(account.Location)) throw new UsageException("Sign in to this Codex profile first.");
                var binary = Binary.Value ?? throw new UsageException("Install Codex and restart Token Monitor.");
                var start = new ProcessStartInfo(binary, "app-server")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardInputEncoding = new UTF8Encoding(false),
                    StandardOutputEncoding = Encoding.UTF8,
                    WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                };
                start.Environment["CODEX_HOME"] = account.Location;
                server = Process.Start(start) ?? throw new UsageException("Could not start Codex.");
                server.BeginErrorReadLine();
                await Request("initialize", new
                {
                    clientInfo = new
                    {
                        name = "token_monitor",
                        title = "Token Monitor",
                        version = "0.9.0"
                    }
                }, token);
                await server.StandardInput.WriteLineAsync("{\"method\":\"initialized\"}".AsMemory(), token);
            }
            // Read the active login from this profile's existing app server, never from auth.json.
            try
            {
                var result = await Request("account/read", new { refreshToken = false }, token);
                Identity = result.TryGetProperty("account", out var user) && user.ValueKind == JsonValueKind.Object
                    ? LoginInfo.Read(user, "planType") : null;
            }
            catch (UsageException) { Identity = null; }
            return Usage.FromCodex(await Request("account/rateLimits/read", null, token));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    async Task<JsonElement> Request(string method, object? parameters, CancellationToken token)
    {
        int id = ++sequence;
        string request = JsonSerializer.Serialize(new { method, id, @params = parameters });
        await server!.StandardInput.WriteLineAsync(request.AsMemory(), token);
        await server.StandardInput.FlushAsync(token);
        while (await server.StandardOutput.ReadLineAsync(token) is { } line)
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (!root.TryGetProperty("id", out var key) || key.ValueKind != JsonValueKind.Number ||
                key.GetInt32() != id || root.TryGetProperty("method", out _)) continue;
            if (root.TryGetProperty("error", out _))
                throw new UsageException("Check Codex sign-in and connection, then refresh.");
            return root.GetProperty("result").Clone();
        }
        throw new UsageException("Codex stopped responding. Try refreshing.");
    }

    public void Dispose()
    {
        if (server == null) return;
        try { if (!server.HasExited) server.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        server.Dispose();
        server = null;
    }
}
