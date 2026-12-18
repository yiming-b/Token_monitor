import SwiftUI
import AppKit

@main
struct Launcher {
    @MainActor static func main() throws {
        signal(SIGPIPE, SIG_IGN)
        let args = CommandLine.arguments
        if args.count == 3 && args[1] == "--claude-status" {
            do { try Claude.capture(FileHandle.standardInput.readDataToEndOfFile(), folder: URL(fileURLWithPath: args[2])) }
            catch { exit(1) }
            return
        }
        if args.contains("--self-test") {
            try testProviders()
            return
        }
    }
}

func testProviders() throws {
    let local = try Reading.parse(["five_hour": ["used_percentage": 12], "seven_day": ["used_percentage": 90]])
    precondition(local.windows.map(\.remaining) == [88, 10])
    let free = try Reading.parse(["rateLimitsByLimitId": ["codex": ["planType": "free",
        "primary": ["usedPercent": 32, "windowDurationMins": 43200]]]], codex: true)
    precondition(free.tier == "free" && free.windows[0].label(true) == "30d")
    precondition((try? Reading.parse(["five_hour": ["used_percentage": 110]])) == nil)
    let dir = fm.temporaryDirectory.appendingPathComponent(UUID().uuidString)
    try fm.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? fm.removeItem(at: dir) }
    let account = Account(source: .claude, path: dir.path)
    let settings = dir.appendingPathComponent("settings.json")
    try Data(#"{"theme":"dark"}"#.utf8).write(to: settings)
    try Claude.configure(account, enable: true)
    try Claude.configure(account, enable: false)
    let restored = try decode(Data(contentsOf: settings))
    precondition(restored["theme"] as? String == "dark" && restored["statusLine"] == nil)
    try Data(#"{"statusLine":{"command":"custom"}}"#.utf8).write(to: settings)
    do { try Claude.configure(account, enable: true); fatalError("Replaced a custom command") } catch is Problem {}
    print("PASS quota windows, free tier, validation, Claude connect/disconnect and custom status line")
}
