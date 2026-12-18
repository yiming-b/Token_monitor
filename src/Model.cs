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

record Quota(double Remaining, DateTimeOffset? Reset)
{
    public bool Expired(DateTimeOffset now) => Reset <= now;
    public string Display => Remaining switch
    {
        > 0 and < 1 => "<1%",
        > 99 and < 100 => ">99%",
        _ => $"{Remaining:0.#}%"
    };
}

record Usage(Quota? FiveHour, Quota? Weekly, DateTimeOffset Observed)
{
    public static Usage FromCodex(JsonElement result)
    {
        var limits = result.GetProperty("rateLimits");
        if (result.TryGetProperty("rateLimitsByLimitId", out var ids) &&
            ids.ValueKind == JsonValueKind.Object && ids.TryGetProperty("codex", out var codex))
            limits = codex;
        Quota? shortTerm = null, weekly = null;
        foreach (var key in new[] { "primary", "secondary" })
        {
            if (!limits.TryGetProperty(key, out var w) || w.ValueKind != JsonValueKind.Object) continue;
            if (!w.TryGetProperty("windowDurationMins", out var duration) || duration.ValueKind != JsonValueKind.Number) continue;
            switch (duration.GetInt32())
            {
                case 300: shortTerm = Parse(w, "usedPercent", "resetsAt"); break;
                case 10080: weekly = Parse(w, "usedPercent", "resetsAt"); break;
            }
        }
        if (shortTerm == null && weekly == null)
            throw new UsageException("No 5-hour or weekly limit for this profile.");
        return new(shortTerm, weekly, DateTimeOffset.UtcNow);
    }

    public static Usage FromSnapshot(JsonElement root, DateTimeOffset observed)
    {
        if (root.TryGetProperty("rate_limits", out var limits)) root = limits;
        Quota? Read(string key) => root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(key, out var w) && w.ValueKind == JsonValueKind.Object
            ? Parse(w, "used_percentage", "resets_at") : null;
        return new(Read("five_hour"), Read("seven_day"), observed);
    }

    private static Quota? Parse(JsonElement window, string percent, string reset)
    {
        if (!window.TryGetProperty(percent, out var used) || used.ValueKind == JsonValueKind.Null) return null;
        double value = used.GetDouble();
        if (!double.IsFinite(value) || value < 0 || value > 100) throw new JsonException();
        DateTimeOffset? time = window.TryGetProperty(reset, out var timestamp) &&
            timestamp.ValueKind == JsonValueKind.Number
            ? DateTimeOffset.FromUnixTimeSeconds(timestamp.GetInt64()) : null;
        return new(100 - value, time);
    }
}

class UsageException(string message) : Exception(message);
