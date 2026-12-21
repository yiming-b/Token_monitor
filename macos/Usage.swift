import Foundation

typealias Object = [String: Any]
let fm = FileManager.default
let storage = fm.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("TokenMonitor")
let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "dev"

struct Problem: LocalizedError {
    let message: String
    init(_ message: String) { self.message = message }
    var errorDescription: String? { message }
}

enum Source: String, CaseIterable, Codable {
    case codex = "ChatGPT · Codex", claude = "Claude Code", gemini = "Gemini", file = "Local JSON"
    static let addable: [Source] = [.codex, .claude, .file]
    var isFile: Bool { self == .file || self == .gemini }
    var tool: String { self == .codex ? "codex" : "claude" }
    var key: String { self == .codex ? "CODEX_HOME" : "CLAUDE_CONFIG_DIR" }
    var standard: URL {
        if let path = ProcessInfo.processInfo.environment[key], !path.isEmpty { return URL(fileURLWithPath: path) }
        return fm.homeDirectoryForCurrentUser.appendingPathComponent("." + tool)
    }
}

struct Account: Identifiable, Codable, Equatable {
    var id = UUID()
    var source: Source = .codex
    var name = ""
    var tier = ""
    var path = ""
    var photo: Data?
    var browserProfile: Account {
        var selected = self
        if path.isEmpty && !source.isFile {
            selected.path = storage.appendingPathComponent("Profiles/\(id.uuidString)").path
        }
        return selected
    }
    var location: URL { path.isEmpty ? source.standard : URL(fileURLWithPath: path) }
    var snapshot: URL { source.isFile ? location : location.appendingPathComponent("token-monitor.json") }
    func matches(_ other: Account) -> Bool {
        (source == other.source || (source.isFile && other.source.isFile)) &&
            location.resolvingSymlinksInPath().standardizedFileURL.path == other.location.resolvingSymlinksInPath().standardizedFileURL.path
    }
}

struct Quota {
    let minutes: Int
    let remaining: Double
    let reset: Date?
    func label(_ short: Bool) -> String {
        switch minutes {
        case 10080: return short ? "7d" : "Weekly"
        case 1440: return short ? "1d" : "Daily"
        case let m where m % 1440 == 0: return "\(m/1440)" + (short ? "d" : " days")
        case let m where m % 60 == 0: return "\(m/60)" + (short ? "h" : m == 60 ? " hour" : " hours")
        default: return "\(minutes)m"
        }
    }
    func value(_ now: Date) -> Double? { if let reset, reset <= now { return nil }; return remaining }
    func resetText(_ now: Date) -> String {
        guard let reset else { return "Reset unknown" }
        let s = Int(reset.timeIntervalSince(now))
        if s <= 0 { return "Waiting for new limit" }
        return "Resets in " + (s >= 86400 ? "\(s/86400)d \(s/3600%24)h" : s >= 3600 ? "\(s/3600)h \(s/60%60)m" : "\(s/60)m \(s%60)s")
    }
}

struct Reading {
    var windows: [Quota] = []
    var email = ""
    var tier = ""
    var date: Date?
    var error: String?
    static func parse(_ input: Object, codex: Bool = false, date: Date = Date()) throws -> Reading {
        let byID = input["rateLimitsByLimitId"] as? Object
        let limits = byID?["codex"] as? Object ?? input["rateLimits"] as? Object ?? input
        let rows: [(Object, Int)]
        if codex {
            rows = ["primary", "secondary"].compactMap { key in
                guard let row = limits[key] as? Object else { return nil }
                return (row, row["windowDurationMins"] as? Int ?? 0)
            }
        } else if let list = input["windows"] as? [Object] {
            rows = list.map { ($0, $0["duration_minutes"] as? Int ?? 0) }
        } else {
            rows = [("five_hour", 300), ("seven_day", 10080)].compactMap { key, minutes in
                guard let row = input[key] as? Object else { return nil }
                return (row, minutes)
            }
        }
        let quotas = try rows.map { row, minutes -> Quota in
            guard minutes > 0, let used = row[codex ? "usedPercent" : "used_percentage"] as? NSNumber,
                  CFGetTypeID(used) != CFBooleanGetTypeID(), (0...100).contains(used.doubleValue) else {
                throw Problem("Invalid usage data.")
            }
            let reset = (row[codex ? "resetsAt" : "resets_at"] as? Double).map(Date.init(timeIntervalSince1970:))
            if let reset, reset.timeIntervalSince1970 > 253402300799 { throw Problem("Invalid reset time.") }
            return Quota(minutes: minutes, remaining: 100 - used.doubleValue, reset: reset)
        }.sorted { $0.minutes < $1.minutes }
        return Reading(windows: quotas, email: input["email"] as? String ?? input["display_name"] as? String ?? "",
                       tier: limits[codex ? "planType" : "subscription_tier"] as? String ?? input["tier"] as? String ?? "",
                       date: date, error: quotas.isEmpty ? "No limits reported for this account." : nil)
    }
}

func decode(_ data: Data) throws -> Object {
    guard let object = try JSONSerialization.jsonObject(with: data) as? Object else { throw Problem("Invalid JSON.") }
    return object
}

func quote(_ text: String) -> String {
    "'" + text.replacingOccurrences(of: "'", with: "'\\''") + "'"
}

enum Claude {
    static func hasLegacyStatus(_ account: Account) -> Bool {
        guard account.source == .claude,
              let data = try? Data(contentsOf: account.location.appendingPathComponent("settings.json")),
              let status = (try? decode(data))?["statusLine"] as? Object else { return false }
        return status["command"] as? String == quote(Bundle.main.executableURL!.path) + " --claude-status " + quote(account.location.path)
    }
    static func capture(_ data: Data, folder: URL) throws {
        guard let limits = try decode(data)["rate_limits"] as? Object else { return }
        let parsed = try Reading.parse(limits)
        var result = Object()
        for window in parsed.windows {
            var row: Object = ["used_percentage": 100 - window.remaining]
            if let reset = window.reset { row["resets_at"] = reset.timeIntervalSince1970 }
            result[window.minutes == 300 ? "five_hour" : "seven_day"] = row
        }
        guard !result.isEmpty else { return }
        try JSONSerialization.data(withJSONObject: result).write(to: folder.appendingPathComponent("token-monitor.json"), options: .atomic)
        print(parsed.windows.map { "\($0.label(true)) \(Int($0.remaining.rounded()))% left" }.joined(separator: " · "))
    }

    static func configure(_ account: Account, enable: Bool) throws {
        let folder = account.location
        let file = folder.appendingPathComponent("settings.json")
        let command = quote(Bundle.main.executableURL!.path) + " --claude-status " + quote(folder.path)
        let exists = fm.fileExists(atPath: file.path)
        var settings = exists ? try decode(Data(contentsOf: file)) : Object()
        if let old = settings["statusLine"] {
            guard let line = old as? Object, line["command"] as? String == command else {
                throw Problem("A custom status line is already in use. Your settings were left untouched.")
            }
            if enable { return }
        } else if !enable { return }
        if enable { settings["statusLine"] = ["type": "command", "command": command] }
        else { settings.removeValue(forKey: "statusLine") }
        try fm.createDirectory(at: folder, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        if exists { try fm.copyItem(at: file, to: folder.appendingPathComponent("settings.\(UUID()).backup.json")) }
        try JSONSerialization.data(withJSONObject: settings, options: [.prettyPrinted, .sortedKeys]).write(to: file, options: .atomic)
    }
}
