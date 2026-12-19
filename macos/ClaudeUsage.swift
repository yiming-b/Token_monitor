import Foundation
import Darwin

enum ClaudeUsage {
    // Use the signed-in CLI's built-in /usage command in a private terminal.
    // No stdin is sent and terminal output stays in memory.
    static func read(_ command: Command, timeout: Double = 6) throws -> Reading? {
        var master: Int32 = -1, slave: Int32 = -1
        var size = winsize(ws_row: 55, ws_col: 160, ws_xpixel: 0, ws_ypixel: 0)
        guard openpty(&master, &slave, nil, nil, &size) == 0 else { return nil }
        let input = FileHandle(fileDescriptor: master, closeOnDealloc: true)
        let terminal = FileHandle(fileDescriptor: slave, closeOnDealloc: true)
        let p = Process()
        p.executableURL = command.url
        var settings = command.options.count >= 2 ? try decode(Data(command.options[1].utf8)) : Object()
        settings["remoteControlAtStartup"] = false
        settings["disableAllHooks"] = true
        let json = try JSONSerialization.data(withJSONObject: settings)
        p.arguments = ["--settings", String(decoding: json, as: UTF8.self),
                       "--strict-mcp-config", "--tools", "", "--", "/usage"]
        var environment = command.environment
        environment["TERM"] = "xterm-256color"
        environment["LANG"] = "en_US.UTF-8"
        environment["DISABLE_AUTOUPDATER"] = "1"
        p.environment = environment
        p.currentDirectoryURL = storage.appendingPathComponent("Workspace")
        try fm.createDirectory(at: p.currentDirectoryURL!, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        p.standardOutput = terminal
        p.standardInput = terminal
        p.standardError = terminal
        try p.run()
        try? terminal.close()
        defer {
            Channel.stop(p)
            try? input.close()
        }
        let end = Channel.now + timeout
        var buffer = Data()
        // Claude redraws a spinner while the Usage tab is open. Parse the
        // screen as soon as limits arrive, without waiting for a quiet period.
        var nextParse = 0.0
        while buffer.count < 500000 && Channel.now < end {
            guard let data = try? Channel.read(master, until: min(end, Channel.now + 0.12)) else {
                if buffer.isEmpty { continue }
                if let result = parse(String(decoding: buffer, as: UTF8.self)) { return result }
                continue
            }
            if data.isEmpty { break }
            buffer.append(data)
            if Channel.now >= nextParse {
                nextParse = Channel.now + 0.1
                let screen = String(decoding: buffer, as: UTF8.self)
                if let result = parse(screen) { return result }
                if screen.contains("Do you trust the files") || screen.contains("trust this folder") {
                    throw Problem("Claude needs a workspace review. Choose Edit → Review workspace, then refresh.")
                }
            }
        }
        return parse(String(decoding: buffer, as: UTF8.self))
    }

    static func parse(_ output: String) -> Reading? {
        let text = output.replacingOccurrences(of: #"\x1b\[[0-?]*[ -/]*[@-~]|\x1b\][^\x07]*\x07|\s+"#, with: "", options: .regularExpression).lowercased()
        guard let first = text.range(of: "currentsession", options: .backwards),
              let second = text.range(of: #"currentweek(?:\(allmodels\))?"#, options: .regularExpression, range: first.upperBound..<text.endIndex) else { return nil }
        let now = Date()
        func window(_ section: Substring, _ minutes: Int) -> Quota? {
            guard let m = section.prefix(300).prefixMatch(of: #/^[^0-9%]{0,180}(\d{1,3}(?:\.\d+)?)%used/#),
                  let used = Double(m.1), used <= 100 else { return nil }
            var reset: Date?
            if let r = section[m.range.upperBound...].prefixMatch(of: #/^resets(?:([a-z]{3})(\d{1,2}),)?(\d{1,2})(?::(\d{2}))?(am|pm)/#) {
                let formatter = DateFormatter()
                formatter.locale = Locale(identifier: "en_US_POSIX")
                formatter.defaultDate = now
                var value = "\(r.3):\(r.4 ?? "00")\(r.5)"
                formatter.dateFormat = "h:mma"
                if let month = r.1, let day = r.2 {
                    formatter.dateFormat = "MMM d h:mma"
                    value = "\(month) \(day) " + value
                }
                if var date = formatter.date(from: value) {
                    if date < now { date = Calendar.current.date(byAdding: r.1 == nil ? .day : .year, value: 1, to: date) ?? date }
                    if date > now && date.timeIntervalSince(now) <= Double(minutes + 60) * 60 { reset = date }
                }
            }
            return Quota(minutes: minutes, remaining: 100 - used, reset: reset)
        }
        guard let short = window(text[first.upperBound..<second.lowerBound], 300),
              let week = window(text[second.upperBound...], 10080) else { return nil }
        return Reading(windows: [short, week], date: now)
    }
}
