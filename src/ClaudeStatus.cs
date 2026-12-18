using System.Text.Json;
using System.Text.Json.Nodes;

namespace TokenMonitor;

static class ClaudeStatus
{
    public static string Snapshot(string directory) => Path.Combine(directory, "token-monitor.json");

    // A short-lived second instance runs only when Claude invokes the status line.
    // Discard all other input, including session, project and transcript information.
    public static void Capture(string directory, TextReader input, TextWriter output)
    {
        using var doc = JsonDocument.Parse(input.ReadToEnd());
        var usage = Usage.FromSnapshot(doc.RootElement, DateTimeOffset.UtcNow);
        if (usage.FiveHour == null && usage.Weekly == null) return;
        static object? Data(Quota? q) => q == null ? null : new
        {
            used_percentage = 100 - q.Remaining,
            resets_at = q.Reset?.ToUnixTimeSeconds()
        };
        var data = JsonSerializer.Serialize(new
        {
            five_hour = Data(usage.FiveHour),
            seven_day = Data(usage.Weekly)
        });
        Atomic.Write(Snapshot(directory), data);
        output.WriteLine($"5h {usage.FiveHour?.Display ?? "-"} | Weekly {usage.Weekly?.Display ?? "-"} remaining");
    }

    // Claude Code runs the command through Bash on Windows. Literal quoting
    // keeps paths containing spaces or shell metacharacters intact.
    static string Quote(string path) => "'" + path.Replace('\\', '/').Replace("'", "'\"'\"'") + "'";
    public static string Command(string directory) =>
        $"{Quote(Environment.ProcessPath!)} --claude-status {Quote(directory)}";

    public static bool Connected(string directory)
    {
        try
        {
            var file = Path.Combine(directory, "settings.json");
            return File.Exists(file) && JsonNode.Parse(File.ReadAllText(file))?["statusLine"]?["command"]?.ToString()
                == Command(directory);
        }
        catch { return false; }
    }

    public static void Configure(string directory, bool enable)
    {
        var path = Path.Combine(directory, "settings.json");
        var original = File.Exists(path) ? File.ReadAllText(path) : null;
        var root = original == null ? new JsonObject() :
            JsonNode.Parse(original)?.AsObject() ?? throw new InvalidDataException();
        var existing = root["statusLine"];
        var ours = existing is JsonObject status &&
            status["command"]?.ToString() == Command(directory);
        if (enable && existing != null && !ours)
            throw new UsageException("Claude already has a custom status line. We left it unchanged. Use browser sign-in for a separate account or see the guide to keep your setup.");
        if (!enable && !ours)
            throw new UsageException("This installation has no status line to remove from that profile.");
        if (enable && ours) return;
        if (enable) root["statusLine"] = new JsonObject { ["type"] = "command", ["command"] = Command(directory) };
        else root.Remove("statusLine");
        if (original != null)
            File.Copy(path, path + ".token-monitor-" + DateTime.UtcNow.Ticks + ".bak");
        Atomic.Write(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}
