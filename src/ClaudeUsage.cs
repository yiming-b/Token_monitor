using System.Globalization;
using System.Text.RegularExpressions;

namespace TokenMonitor;

static class ClaudeUsage
{
    // ConPTY sends screen differences, not complete lines. Restore cursor motion
    // before looking for labels, so unchanged characters in a repaint survive.
    static string Screen(string raw)
    {
        var rows = Enumerable.Range(0, 55).Select(_ => new string(' ', 160).ToCharArray()).ToArray();
        int x = 0, y = 0;
        foreach (Match token in Regex.Matches(raw, @"\x1B\] .*? (?:\x07|\x1B\\) | \x1B\[ ([0-?]*) [ -/]* ([@-~]) | [^\x1B]+", RegexOptions.IgnorePatternWhitespace))
        {
            if (token.Groups[2].Success)
            {
                var args = token.Groups[1].Value.Split(';');
                int n = int.TryParse(args[0], out var value) ? Math.Max(1, value) : 1;
                switch (token.Groups[2].Value)
                {
                    case "H": case "f":
                        y = n - 1;
                        x = args.Length > 1 && int.TryParse(args[1], out var col) ? col - 1 : 0;
                        break;
                    case "G": x = n - 1; break;
                    case "d": y = n - 1; break;
                    case "A": y -= n; break;
                    case "B": y += n; break;
                    case "C": x += n; break;
                    case "D": x -= n; break;
                    case "K": Array.Fill(rows[y], ' ', n == 2 ? 0 : x, n == 2 ? 160 : 160 - x); break;
                    case "X": Array.Fill(rows[y], ' ', x, Math.Min(n, 160 - x)); break;
                    case "J":
                        for (int i = n == 2 ? 0 : y; i < rows.Length; i++)
                        {
                            int start = n == 2 || i != y ? 0 : x;
                            Array.Fill(rows[i], ' ', start, 160 - start);
                        }
                        break;
                }
                x = Math.Clamp(x, 0, 159);
                y = Math.Clamp(y, 0, 54);
            }
            else if (!token.Value.StartsWith('\x1B'))
            {
                foreach (char c in token.Value)
                {
                    if (c == '\r') x = 0;
                    else if (c == '\n') y = Math.Min(54, y + 1);
                    else if (c == '\b') x = Math.Max(0, x - 1);
                    else if (c >= ' ') { rows[y][x] = c; x = Math.Min(159, x + 1); }
                }
            }
        }
        return string.Join('\n', rows.Select(row => new string(row).Trim()));
    }

    public static Usage? Parse(string raw)
    {
        var screen = Regex.Replace(Screen(raw), @"\s+", "").ToLowerInvariant();
        var session = screen.IndexOf("currentsession", StringComparison.Ordinal);
        var week = screen.IndexOf("currentweek(allmodels)", StringComparison.Ordinal);
        if (session < 0 || week <= session) return null;
        var now = DateTimeOffset.Now;
        var five = Window(screen[session..week], 300, now);
        var weekly = Window(screen[week..], 10080, now);
        return five == null || weekly == null ? null : new Usage([five, weekly], now);
    }

    static Quota? Window(string section, int minutes, DateTimeOffset now)
    {
        var match = Regex.Match(section, @"^current(?:session|week\(allmodels\))[^0-9%]{0,180}(\d{1,3}(?:\.\d+)?)%used");
        if (!match.Success || !double.TryParse(match.Groups[1].Value, NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out double used) || used > 100) return null;
        var text = section[match.Length..];
        var reset = Regex.Match(text, @"^resets(?:([a-z]{3})(\d{1,2}),)?(\d{1,2})(?::(\d{2}))?(am|pm)");
        DateTimeOffset? deadline = null;
        if (reset.Success)
        {
            var g = reset.Groups;
            var date = now.Date;
            if (g[1].Success)
            {
                string day = $"{g[1].Value} {g[2].Value} {now.Year}";
                if (!DateTime.TryParseExact(day, "MMM d yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                    return new(minutes, 100 - used, null);
            }
            var time = date.AddHours(int.Parse(g[3].Value) % 12 + (g[5].Value == "pm" ? 12 : 0))
                .AddMinutes(g[4].Success ? int.Parse(g[4].Value) : 0);
            if (time < now.LocalDateTime) time = g[1].Success ? time.AddYears(1) : time.AddDays(1);
            if (time - now.LocalDateTime <= TimeSpan.FromMinutes(minutes + 60)) deadline = time;
        }
        return new(minutes, 100 - used, deadline);
    }
}
