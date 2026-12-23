using System.Text.Json;
using System.Text.Json.Serialization;

namespace TokenMonitor;

enum Source { Codex, Claude, File, Gemini }

record Account(Source Source, string Name, string Path = "", string? Photo = null,
    bool? AutomaticName = null, string? Tier = null)
{
    public static string Prefix(Source source) => source switch
    {
        Source.Codex => "ChatGPT",
        Source.Claude => "ClaudeCode",
        Source.Gemini => "Gemini",
        _ => "Local"
    };

    // Settings before 0.5 saved a numbered placeholder for unnamed accounts.
    [JsonIgnore]
    public bool UsesLogin => AutomaticName ?? System.Text.RegularExpressions.Regex.IsMatch(
        Name, $"^{Prefix(Source)}_[1-9][0-9]*$");

    public string DisplayName(string? login) =>
        UsesLogin && !string.IsNullOrWhiteSpace(login) ? login.Trim() : Name;

    public string? TierLabel(string? plan)
    {
        if (!string.IsNullOrWhiteSpace(Tier)) return Tier;
        if (string.IsNullOrWhiteSpace(plan) || plan is "unknown" or "other") return null;
        var words = plan.Trim().Replace('_', ' ').Replace('-', ' ');
        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(words);
    }
    public string Subtitle(string? plan) => TierLabel(plan) is string tier ? $"{Label} · {tier}" : Label;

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

// Provider metadata stays in memory. Only user-supplied overrides are saved.
record LoginInfo(string? Login, string? Tier)
{
    public static LoginInfo Read(JsonElement root, string tierKey)
    {
        string? Field(string key) => root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty(key, out var field) && field.ValueKind == JsonValueKind.String &&
            field.GetString()?.Trim() is { Length: > 0 } value ? value : null;
        var tier = Field(tierKey) ?? Field("tier") ?? Field("plan");
        if (tierKey == "subscriptionType" && tier is null or "unknown" or "other" or "max")
        {
            var detail = Field("planTier");
            if (detail is not (null or "other" or "unknown")) tier = detail;
        }
        return new(Field("email") ?? Field("display_name") ?? Field("name"), tier);
    }
}

record Settings
{
    public List<Account> Accounts { get; set; } = [new(Source.Codex, "ChatGPT_1")];
    public int? Seconds { get; set; }
    public bool Pinned { get; set; }
    public bool Ninja { get; set; }
    public bool AnimateNinja { get; set; } = true;
    public NinjaOutfit Outfit { get; set; } = NinjaOutfit.Navy;
    public NinjaScarf Scarf { get; set; } = NinjaScarf.Gold;
    public bool Compact { get; set; }
    public WindowTheme Theme { get; set; }
    public MeterColors MeterColors { get; set; }
    public int Transparency { get; set; } = 15;
    public bool CheckOnStartup { get; set; } = true;
    public bool TwelveHour { get; set; }
    public int AutoSeconds { get; set; } = 60;
    public bool CustomPosition { get; set; }
    public void ToggleRefresh()
    {
        if (Seconds is int current) { AutoSeconds = current; Seconds = null; }
        else Seconds = AutoSeconds;
    }

    public string Time(DateTime? date) =>
        date?.ToString(TwelveHour ? "hh:mm tt" : "HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? "—";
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
        if (s == null || !Enum.IsDefined(s.Theme) || !Enum.IsDefined(s.MeterColors) || s.Transparency is < 0 or > 60 ||
            s.Seconds is < 1 or > 3600 || s.Accounts == null ||
            s.Accounts.Any(a => a == null || !Enum.IsDefined(a.Source) || string.IsNullOrWhiteSpace(a.Name)
                || a.Path == null || (a.IsFile && a.Path.Length == 0)
                || (a.Path.Length != 0 && !Path.IsPathFullyQualified(a.Path))) ||
            s.Accounts.Distinct().Count() != s.Accounts.Count)
            throw new InvalidDataException("Invalid account or refresh settings.");
        if (!Enum.IsDefined(s.Outfit)) s.Outfit = NinjaOutfit.Navy;
        if (!Enum.IsDefined(s.Scarf)) s.Scarf = NinjaScarf.Gold;
        if (s.AutoSeconds is < 1 or > 3600) s.AutoSeconds = 60;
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
            // A file watcher can briefly lock the destination during rapid saves.
            // Keep the atomic replacement and let persistent failures reach the caller.
            for (int attempt = 0; ; attempt++)
            {
                try { File.Move(temp, path, true); break; }
                catch (Exception ex) when (attempt < 4 && File.Exists(path) &&
                    (ex is UnauthorizedAccessException || ex is IOException { HResult: unchecked((int)0x80070020) }))
                {
                    Thread.Sleep(10 << attempt);
                }
            }
        }
        finally { File.Delete(temp); }
    }
}

record Quota(int Minutes, double Remaining, DateTimeOffset? Reset)
{
    public string ShortLabel => Minutes % 1440 == 0 ? $"{Minutes / 1440}d" :
        Minutes % 60 == 0 ? $"{Minutes / 60}h" : $"{Minutes}m";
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

    public static Usage FromFile(JsonElement root, DateTimeOffset observed)
    {
        if (!root.TryGetProperty("windows", out var array)) return FromSnapshot(root, observed);
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() is < 1 or > 2)
            throw new UsageException("Include one or two usage windows in the file.");
        var windows = new List<Quota>(2);
        foreach (var window in array.EnumerateArray())
        {
            if (window.ValueKind != JsonValueKind.Object ||
                !window.TryGetProperty("duration_minutes", out var duration) ||
                duration.ValueKind != JsonValueKind.Number || !duration.TryGetInt32(out int minutes) || minutes <= 0 ||
                Parse(window, minutes, "used_percentage", "resets_at") is not { } quota)
                throw new UsageException("Check each window’s duration_minutes and used_percentage.");
            windows.Add(quota);
        }
        windows.Sort((a, b) => a.Minutes.CompareTo(b.Minutes));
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
