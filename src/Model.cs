using System.Text.Json;
using System.Text.Json.Serialization;

namespace TokenMonitor;

enum Source { Codex, Claude, File, Gemini }

record Account(Source Source, string Name, string Path = "", string? Photo = null)
{
    [JsonIgnore]
    public bool IsFile => Source is Source.File or Source.Gemini;
    [JsonIgnore]
    public string Label => Source switch
    {
        Source.Codex => "ChatGPT · Codex",
        Source.Claude => "Claude Code",
        Source.Gemini => "Gemini · Local JSON",
        _ => "Local JSON"
    };

    [JsonIgnore]
    public string Location
    {
        get
        {
            if (Path.Length > 0) return Path;
            var env = Source == Source.Codex ? "CODEX_HOME" : "CLAUDE_CONFIG_DIR";
            var folder = Source == Source.Codex ? ".codex" : ".claude";
            return Environment.GetEnvironmentVariable(env)
                ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), folder);
        }
    }

    public bool SameProfile(Account other) => (Source == other.Source || (IsFile && other.IsFile)) &&
        StringComparer.OrdinalIgnoreCase.Equals(System.IO.Path.TrimEndingDirectorySeparator(Location),
            System.IO.Path.TrimEndingDirectorySeparator(other.Location));
}

record Settings
{
    public List<Account> Accounts { get; set; } = [new(Source.Codex, "ChatGPT_1")];
    public int? Seconds { get; set; } = 60;
    public bool Pinned { get; set; }
    public double? Left { get; set; }
    public double? Top { get; set; }

    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TokenMonitor");
    public static readonly string FileName = Path.Combine(Folder, "settings.json");
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static Settings Load(string path)
    {
        if (!File.Exists(path)) return new();
        var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options);
        if (s == null || s.Seconds is < 1 or > 3600 || s.Accounts == null ||
            s.Accounts.Any(a => a == null || !Enum.IsDefined(a.Source) || string.IsNullOrWhiteSpace(a.Name)
                || a.Path == null || (a.IsFile && a.Path.Length == 0)
                || (a.Path.Length != 0 && !Path.IsPathFullyQualified(a.Path))) ||
            s.Accounts.Distinct().Count() != s.Accounts.Count)
            throw new InvalidDataException("Invalid account or refresh settings.");
        return s;
    }

    public void Save(string path) => Atomic.Write(path, JsonSerializer.Serialize(this, Options));

    public static int? Interval(string input, bool minutes)
    {
        if (!int.TryParse(input, out var value) || value < 1 || value > (minutes ? 60 : 3600))
            return null;
        return minutes ? value * 60 : value;
    }
}

static class Atomic
{
    public static void Write(string path, string data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, data);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}

record Quota(int Minutes, double Remaining, DateTimeOffset? Reset)
{
    public string Label => Minutes switch
    {
        1 => "1 minute",
        60 => "1 hour",
        1440 => "Daily",
        10080 => "Weekly",
        _ when Minutes % 1440 == 0 => $"{Minutes / 1440} days",
        _ when Minutes % 60 == 0 => $"{Minutes / 60} hours",
        _ => $"{Minutes} min"
    };

    public bool Expired(DateTimeOffset now) => Reset <= now;
    public string Display => Remaining switch
    {
        > 0 and < 1 => "<1%",
        > 99 and < 100 => ">99%",
        _ => $"{Remaining:0.#}%"
    };
}

record Usage(IReadOnlyList<Quota> Windows, DateTimeOffset Observed, string? Plan = null)
{
    public Quota? FiveHour => Windows.FirstOrDefault(q => q.Minutes == 300);
    public Quota? Weekly => Windows.FirstOrDefault(q => q.Minutes == 10080);

    public static Usage FromCodex(JsonElement result)
    {
        var limits = result.GetProperty("rateLimits");
        if (result.TryGetProperty("rateLimitsByLimitId", out var ids) &&
            ids.ValueKind == JsonValueKind.Object && ids.TryGetProperty("codex", out var codex) &&
            codex.ValueKind == JsonValueKind.Object)
            limits = codex;
        if (limits.ValueKind != JsonValueKind.Object)
            throw new UsageException("Codex did not report usage limits for this account.");
        var windows = new List<Quota>(2);
        foreach (var key in new[] { "primary", "secondary" })
        {
            if (!limits.TryGetProperty(key, out var w) || w.ValueKind != JsonValueKind.Object) continue;
            if (!w.TryGetProperty("windowDurationMins", out var duration) || duration.ValueKind != JsonValueKind.Number ||
                !duration.TryGetInt32(out int minutes) || minutes <= 0) continue;
            if (Parse(w, minutes, "usedPercent", "resetsAt") is { } quota) windows.Add(quota);
        }
        if (windows.Count == 0)
            throw new UsageException("Codex did not report usage limits for this account.");
        windows.Sort((a, b) => a.Minutes.CompareTo(b.Minutes));
        string? plan = limits.TryGetProperty("planType", out var p) && p.ValueKind == JsonValueKind.String
            ? p.GetString() : null;
        return new(windows, DateTimeOffset.UtcNow, plan);
    }

    public static Usage FromSnapshot(JsonElement root, DateTimeOffset observed)
    {
        if (root.TryGetProperty("rate_limits", out var limits)) root = limits;
        var windows = new List<Quota>(2);
        foreach (var (key, minutes) in new[] { ("five_hour", 300), ("seven_day", 10080) })
        {
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(key, out var w) &&
                w.ValueKind == JsonValueKind.Object &&
                Parse(w, minutes, "used_percentage", "resets_at") is { } quota) windows.Add(quota);
        }
        return new(windows, observed);
    }

    private static Quota? Parse(JsonElement window, int minutes, string percent, string reset)
    {
        if (!window.TryGetProperty(percent, out var used) || used.ValueKind == JsonValueKind.Null) return null;
        double value = used.GetDouble();
        if (!double.IsFinite(value) || value < 0 || value > 100) throw new JsonException();
        DateTimeOffset? time = window.TryGetProperty(reset, out var timestamp) &&
            timestamp.ValueKind == JsonValueKind.Number
            ? DateTimeOffset.FromUnixTimeSeconds(timestamp.GetInt64()) : null;
        return new(minutes, 100 - value, time);
    }
}

class UsageException(string message) : Exception(message);
