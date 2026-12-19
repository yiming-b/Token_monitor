import Foundation

enum ClaudeUsage {
    // Run Claude's built-in command in print mode. Browser profiles may never
    // have completed the interactive terminal's first-run dialogs.
    static func read(_ command: Command, timeout: Double = 12) throws -> Reading {
        var cli = command
        var settings = cli.options.count >= 2 ? try decode(Data(cli.options[1].utf8)) : Object()
        settings["remoteControlAtStartup"] = false
        settings["disableAllHooks"] = true
        let json = try JSONSerialization.data(withJSONObject: settings)
        cli.options = ["--settings", String(decoding: json, as: UTF8.self)]
        let output = Pipe()
        let p = try cli.launch(["--setting-sources", "", "--strict-mcp-config", "--tools", "",
                                "--no-session-persistence", "--output-format", "json", "--print", "/usage"],
                               timeout: 0, stdout: output)
        defer { Channel.stop(p) }
        let end = Channel.now + timeout
        var data = Data()
        while data.count < 512_000 {
            let chunk: Data
            do { chunk = try Channel.read(output.fileHandleForReading.fileDescriptor, until: end) }
            catch { throw Problem("Claude’s usage check timed out. Check your connection and refresh.") }
            if chunk.isEmpty { break }
            data.append(chunk)
            if let response = try? decode(data) { return try reading(response) }
        }
        throw Problem("Claude Code didn’t return a usage report. Update the Claude Code CLI and refresh.")
    }

    static func reading(_ response: Object) throws -> Reading {
        let text = response["result"] as? String ?? ""
        let lower = text.lowercased()
        if response["is_error"] as? Bool != true,
           (response["num_turns"] as? Int ?? 0) == 0,
           let result = parse(text) { return result }

        // Never put raw CLI responses, which can include private data, in the UI.
        if ["429", "too many requests", "rate limit", "rate-limit"].contains(where: lower.contains) {
            throw Problem("Claude is limiting usage checks. Wait a few minutes before refreshing.")
        }
        if ["not logged in", "please log in", "please run /login", "invalid authentication", "401 unauthorized"].contains(where: lower.contains) {
            throw Problem("Claude Code needs a new login. Sign in with Claude in Edit.")
        }
        if ["unable to connect", "network error", "timed out", "failed to fetch", "connection error", "econn"].contains(where: lower.contains) {
            throw Problem("Claude couldn’t reach the usage service. Check your connection and refresh.")
        }
        if lower.contains("subscription") && (lower.contains("only available") || lower.contains("requires a")) {
            throw Problem("Claude didn’t report plan limits. Check your subscription at claude.ai/settings/usage.")
        }
        throw Problem("Claude returned no supported limits. Update Claude Code or check claude.ai/settings/usage.")
    }

    static func parse(_ output: String, now: Date = Date()) -> Reading? {
        var limits = [Int: Quota]()
        for line in output.split(whereSeparator: \.isNewline) {
            // Only the aggregate week belongs on this card. Other rows may
            // show separate allowances for individual models or usage credits.
            let text = line.lowercased().trimmingCharacters(in: .whitespaces)
            guard let m = text.prefixMatch(of: #/^current\s+(session|week(?:\s*\(all models\))?)\s*:?\s*(\d{1,3}(?:\.\d+)?)%\s*(used|remaining|left)\b/#),
                  let number = Double(m.2), number <= 100 else { continue }
            let minutes = m.1 == "session" ? 300 : 10080
            let reset = resetDate(String(text[m.range.upperBound...]), minutes: minutes, now: now)
            limits[minutes] = Quota(minutes: minutes, remaining: m.3 == "used" ? 100 - number : number, reset: reset)
        }
        guard !limits.isEmpty else { return nil }
        return Reading(windows: [300, 10080].compactMap { limits[$0] }, date: now)
    }

    private static func resetDate(_ text: String, minutes: Int, now: Date) -> Date? {
        // A duration such as "day 2 of 7" can precede the reset timestamp.
        guard let m = text.firstMatch(of: #/\bresets\s+(?:([a-z]{3})\s+(\d{1,2}),?\s+)?(\d{1,2})(?::(\d{2}))?\s*(am|pm)\b/#),
              let hour = Int(m.3), (1...12).contains(hour),
              let minute = Int(m.4 ?? "0"), minute < 60 else { return nil }
        var calendar = Calendar(identifier: .gregorian)
        if let zone = text[m.range.upperBound...].prefixMatch(of: #/^\s*\(([^)]+)\)/#),
           let name = TimeZone.knownTimeZoneIdentifiers.first(where: { $0.lowercased() == zone.1 }) {
            calendar.timeZone = TimeZone(identifier: name) ?? .current
        }
        var parts = DateComponents()
        parts.hour = hour % 12 + (m.5 == "pm" ? 12 : 0)
        parts.minute = minute
        if let month = m.1, let day = m.2 {
            let names = ["jan","feb","mar","apr","may","jun","jul","aug","sep","oct","nov","dec"]
            guard let index = names.firstIndex(of: String(month)), let value = Int(day), (1...31).contains(value) else { return nil }
            parts.month = index + 1
            parts.day = value
        }
        guard let reset = calendar.nextDate(after: now, matching: parts, matchingPolicy: .strict),
              reset.timeIntervalSince(now) <= Double(minutes + 60) * 60 else { return nil }
        return reset
    }
}
