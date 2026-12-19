using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TokenMonitor;

static class ClaudeUsage
{
    const string Missing = "Claude Code didn’t return a usage report. Update Claude Code and refresh.";

    public static async Task<Usage> ReadAsync(Stream output, CancellationToken token)
    {
        // Stop at the complete JSON result even when a child keeps stdout open.
        using var data = new MemoryStream();
        var buffer = new byte[8192];
        while (data.Length < 512_000)
        {
            int count = await output.ReadAsync(buffer, token);
            if (count == 0) break;
            data.Write(buffer, 0, count);
            if (!buffer.AsSpan(0, count).Contains((byte)'}')) continue;
            try
            {
                using var doc = JsonDocument.Parse(data.GetBuffer().AsMemory(0, (int)data.Length));
                return Parse(doc.RootElement, DateTimeOffset.UtcNow);
            }
            catch (JsonException) { /* A nested object may end before the response. */ }
        }
        throw new UsageException(Missing);
    }

    internal static Usage Parse(JsonElement response, DateTimeOffset now)
    {
        if (response.ValueKind != JsonValueKind.Object ||
            !response.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.String)
            throw new UsageException(Missing);
        string text = result.GetString()!;
        if ((response.TryGetProperty("is_error", out var error) && error.ValueKind != JsonValueKind.False) ||
            (response.TryGetProperty("num_turns", out var turns) &&
             (turns.ValueKind != JsonValueKind.Number || !turns.TryGetInt32(out int n) || n != 0)))
            throw Failure(text);

        // Ignore separate model allowances and extra credits. Some plans only
        // report one window, and the week can appear before the session.
        var windows = new SortedDictionary<int, Quota>();
        foreach (var line in text.Split('\n'))
        {
            var match = Regex.Match(line.Trim(),
                @"^Current\s+(session|week(?:\s*\(all models\))?)\s*:?\s*(\d{1,3}(?:\.\d+)?)%\s*(used|remaining|left)\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!match.Success || !double.TryParse(match.Groups[2].Value, NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out double value) || value > 100) continue;
            int minutes = match.Groups[1].Value.Equals("session", StringComparison.OrdinalIgnoreCase) ? 300 : 10080;
            bool used = match.Groups[3].Value.Equals("used", StringComparison.OrdinalIgnoreCase);
            windows[minutes] = new(minutes, used ? 100 - value : value, Reset(line, now, minutes));
        }
        if (windows.Count == 0) throw Failure(text);
        return new(windows.Values.ToArray(), now);
    }

    static DateTimeOffset? Reset(string line, DateTimeOffset now, int minutes)
    {
        var reset = Regex.Match(line,
            @"\bresets\s+(?:([a-z]{3}\s+\d{1,2}),?\s+)?(\d{1,2}(?::\d{2})?)\s*(am|pm)\b(?:\s*\(([^)]+)\))?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!reset.Success) return null;
        var g = reset.Groups;
        var zone = TimeZoneInfo.Local;
        if (g[4].Success && TimeZoneInfo.TryFindSystemTimeZoneById(g[4].Value, out var reported)) zone = reported;
        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        if (!TimeOnly.TryParseExact(g[2].Value + g[3].Value, ["htt", "h:mmtt"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return null;
        // Match only dates in the allowance window, including Dec → Jan.
        for (int day = 0; day <= minutes / 1440 + 1; day++)
        {
            var date = local.Date.AddDays(day);
            if (g[1].Success && !date.ToString("MMM d", CultureInfo.InvariantCulture)
                    .Equals(g[1].Value, StringComparison.OrdinalIgnoreCase)) continue;
            var candidate = date.Add(time.ToTimeSpan());
            if (zone.IsInvalidTime(candidate)) continue;
            var deadline = new DateTimeOffset(candidate, zone.GetUtcOffset(candidate));
            if (deadline > now && deadline - now <= TimeSpan.FromMinutes(minutes + 60)) return deadline;
        }
        return null;
    }

    // Never expose raw CLI output in the card or logs.
    static UsageException Failure(string text)
    {
        bool Has(params string[] phrases) => phrases.Any(p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
        if (Has("429", "too many requests", "rate limit", "rate-limit"))
            return new("Claude is limiting usage checks. Wait a few minutes before refreshing.");
        if (Has("not logged in", "please log in", "please run /login", "invalid authentication", "401 unauthorized"))
            return new("Claude Code needs a new login. Sign in to Claude Code for this profile.");
        if (Has("unable to connect", "network error", "timed out", "failed to fetch", "connection error", "econn"))
            return new("Claude couldn’t reach the usage service. Check your connection and refresh.");
        if (Has("subscription") && Has("only available", "requires a"))
            return new("Claude didn’t report plan limits. Check your subscription at claude.ai/settings/usage.");
        return new("Claude returned no supported limits. Update Claude Code or check claude.ai/settings/usage.");
    }
}
