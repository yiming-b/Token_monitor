import Foundation
import Darwin

enum ClaudeUsage {
    // Use the signed-in CLI's built-in /usage command in a private terminal.
    // No stdin is sent and terminal output stays in memory.
    static func read(_ command: Command) throws -> Reading? {
        var master: Int32 = -1, slave: Int32 = -1
        var size = winsize(ws_row: 55, ws_col: 160, ws_xpixel: 0, ws_ypixel: 0)
        guard openpty(&master, &slave, nil, nil, &size) == 0 else { return nil }
        let input = FileHandle(fileDescriptor: master, closeOnDealloc: true)
        let terminal = FileHandle(fileDescriptor: slave, closeOnDealloc: true)
        let p = Process()
        p.executableURL = command.url
        var settings = try decode(Data(command.options[1].utf8))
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
        p.standardOutput = terminal
        p.standardInput = terminal
        p.standardError = terminal
        try p.run()
        try? terminal.close()
        defer {
            if p.isRunning { p.terminate() }
            try? input.close()
        }
        let end = ProcessInfo.processInfo.systemUptime + 12
        var buffer = Data()
        var descriptor = pollfd(fd: master, events: Int16(POLLIN), revents: 0)
        while buffer.count < 500000 && ProcessInfo.processInfo.systemUptime < end {
            if poll(&descriptor, 1, 400) > 0 {
                guard descriptor.revents & Int16(POLLIN) != 0,
                      let data = try input.read(upToCount: 16384), !data.isEmpty else { break }
                buffer.append(data)
            } else if let result = parse(String(decoding: buffer, as: UTF8.self)) {
                return result
            } else if !p.isRunning { break }
        }
        return parse(String(decoding: buffer, as: UTF8.self))
    }

    static func parse(_ output: String) -> Reading? {
        let text = output.replacingOccurrences(of: #"\x1b\[[0-?]*[ -/]*[@-~]|\s+"#, with: "", options: .regularExpression).lowercased()
        guard let first = text.range(of: "currentsession", options: .backwards),
              let second = text.range(of: "currentweek(allmodels)", range: first.upperBound..<text.endIndex) else { return nil }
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
