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
            try testViews()
            return
        }
        let app = NSApplication.shared
        let delegate = StatusController()
        app.setActivationPolicy(.accessory)
        app.delegate = delegate
        withExtendedLifetime(delegate) { app.run() }
    }
}

@MainActor func testViews() throws {
    _ = NSApplication.shared
    let model = Monitor(preview: true)
    precondition(model.prefs.seconds == 0 && !model.prefs.compact && !model.prefs.pinned && model.prefs.ninja != true)
    precondition(!Source.addable.contains(.gemini) && Source.gemini.isFile)
    let oldPrefs = try JSONDecoder().decode(Preferences.self, from: Data(#"{"accounts":[],"theme":"Light","compact":false,"pinned":false,"seconds":60}"#.utf8))
    precondition(oldPrefs.backgroundOpacity == 0.85 && oldPrefs.checkOnStartup != false && oldPrefs.twelveHour != true)
    precondition(oldPrefs.ninja == nil && oldPrefs.ninjaStyle == nil)
    for name in NinjaStyle.Outfit.allCases.map(\.rawValue) + NinjaStyle.Scarf.allCases.map(\.rawValue) {
        precondition(NinjaArt.sheet(name)?.width == 972)
    }
    precondition(NinjaArt.sheet("smoke")?.width == 1344)
    var ninjaPrefs = oldPrefs
    ninjaPrefs.ninjaStyle = NinjaStyle(enabled: false, outfit: .jade, scarf: .coral)
    ninjaPrefs.seconds = 73
    ninjaPrefs.toggleRefresh()
    precondition(ninjaPrefs.seconds == 0 && ninjaPrefs.interval == 73)
    ninjaPrefs.toggleRefresh()
    precondition(ninjaPrefs.seconds == 73)
    ninjaPrefs.checkOnStartup = false
    ninjaPrefs.twelveHour = true
    ninjaPrefs.cycleWindowMode()
    let saved = try JSONDecoder().decode(Preferences.self, from: JSONEncoder().encode(ninjaPrefs))
    precondition(saved.ninjaStyle == ninjaPrefs.ninjaStyle)
    precondition(saved.ninja == true && !saved.pinned && saved.checkOnStartup == false)
    precondition(saved.time(Date()).count == 8 && oldPrefs.time(Date()).count == 5)
    ninjaPrefs.cycleWindowMode()
    ninjaPrefs.cycleWindowMode()
    precondition(!ninjaPrefs.pinned && ninjaPrefs.ninja == false)
    _ = try render(WidgetSettings(model: model), "settings")
    _ = try render(FeedbackPanel(model: model), "feedback")
    model.lastRefresh = Date()
    precondition(model.prefs.accounts.isEmpty)
    _ = try render(Dashboard(model: model), "empty")
    let accounts = [Account(), Account(source: .claude), Account()]
    model.prefs.accounts = accounts
    for (i, a) in accounts.enumerated() {
        let quotas = i == 2 ? [Quota(minutes: 43200, remaining: 100, reset: Date().addingTimeInterval(2220000))] :
            [Quota(minutes: 300, remaining: i == 0 ? 86 : 19, reset: Date().addingTimeInterval(7400)),
             Quota(minutes: 10080, remaining: i == 0 ? 48 : 8, reset: Date().addingTimeInterval(340000))]
        model.readings[a.id] = Reading(windows: quotas, email: "member\(i)@example.com", tier: ["Edu Plus","Team","Free"][i], date: Date())
    }
    func render<V: View>(_ view: V, _ name: String) throws -> CGFloat {
        let host = NSHostingView(rootView: view)
        host.frame.size = host.fittingSize
        host.layoutSubtreeIfNeeded()
        guard let bitmap = host.bitmapImageRepForCachingDisplay(in: host.bounds) else { throw Problem("Unable to render view") }
        host.cacheDisplay(in: host.bounds, to: bitmap)
        try bitmap.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: "out/mac-\(name).png"))
        return host.bounds.height
    }
    let detail = try render(Dashboard(model: model), "detail")
    model.prefs.compact = true
    model.prefs.toggleRefresh()
    _ = try render(Dashboard(model: model), "auto")
    model.prefs.toggleRefresh()
    model.prefs.ninja = true
    _ = try render(Dashboard(model: model), "ninja")
    model.prefs.ninja = false
    model.prefs.pinned = true
    _ = try render(Dashboard(model: model), "pinned")
    model.prefs.pinned = false
    for theme in Theme.allCases {
        model.prefs.theme = theme
        let compact = try render(Dashboard(model: model), theme.rawValue)
        precondition(compact < detail)
    }
    _ = try render(Editor(model: model, original: Account()).frame(width: 440, height: 520), "editor")
    model.prefs.compact = false
    model.prefs.theme = .light
    model.readings[accounts[0].id]?.error = "This is a long message to check wrapping. The last line needs to be visible, even when the full text spans three or more lines in the card. Try again after signing in."
    model.readings[accounts[0].id]?.email = "an-extra-long-example-name-for-an-account-at-a-university@example.com"
    model.listHeight = 544
    _ = try render(Dashboard(model: model), "wrap")
    _ = try render(Editor(model: model, original: accounts[1]).frame(width: 440, height: 520), "claude-editor")
    model.prefs.compact = true
    model.prefs.accounts = [accounts[1]]
    _ = try render(Dashboard(model: model), "tiny")
    model.prefs.twelveHour = true
    model.prefs.seconds = 0
    _ = try render(Dashboard(model: model), "idle")
    model.prefs.accounts = accounts
    precondition(model.reorder(accounts[0].id.uuidString, over: accounts[2].id))
    precondition(model.prefs.accounts.last == accounts[0])
    print("PASS SwiftUI layouts, themes, account editor and reordering")
}

func testProviders() throws {
    try testMacUpdates()
    let now = Date()
    let expired = Quota(minutes: 10080, remaining: 0, reset: now.addingTimeInterval(-1))
    let weekly = Quota(minutes: 10080, remaining: 94, reset: now.addingTimeInterval(604800))
    var retries = 0
    let recovered = try Provider.freshCodex(read: {
        Reading(windows: [retries == 0 ? expired : weekly], date: now)
    }, reconnect: { retries += 1 })
    precondition(recovered.windows.first?.remaining == 94 && retries == 1)
    let stale = try? Provider.freshCodex(read: { Reading(windows: [expired], date: now) }, reconnect: {})
    precondition(stale == nil)
    print("PASS Codex reconnects on expired windows and never invents a fresh allowance")
    let local = try Reading.parse(["five_hour": ["used_percentage": 12], "seven_day": ["used_percentage": 90]])
    precondition(local.windows.map(\.remaining) == [88, 10])
    let free = try Reading.parse(["rateLimitsByLimitId": ["codex": ["planType": "free",
        "primary": ["usedPercent": 32, "windowDurationMins": 43200]]]], codex: true)
    precondition(free.tier == "free" && free.windows[0].label(true) == "30d")
    precondition((try? Reading.parse(["five_hour": ["used_percentage": 110]])) == nil)
    let dir = fm.temporaryDirectory.appendingPathComponent(UUID().uuidString)
    try fm.createDirectory(at: dir, withIntermediateDirectories: true)
    defer { try? fm.removeItem(at: dir) }
    try testSetup(dir)
    let fake = dir.appendingPathComponent("mock-codex")
    let script = #"""
    #!/bin/sh
    set -eu
    test "$1" = app-server
    read -r init
    echo '{"id":1,"result":{}}'
    read -r initialized
    for id in 2 4; do
        read -r login
        echo '{"method":"test/notification"}'
        echo '{"id":'$id',"result":{"account":{"email":"member@example.com","planType":"plus"}}}'
        read -r usage
        echo '{"id":'$((id+1))',"result":{"rateLimits":{"primary":{"usedPercent":18,"windowDurationMins":300}}}}'
    done
    read -r end
    """#
    try script.write(to: fake, atomically: true, encoding: .utf8)
    try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: fake.path)
    let rpc = try RPC(Command(executable: fake))
    for _ in 1...2 {
        let data = try rpc.read()
        precondition(data.email == "member@example.com" && data.tier == "plus" && data.windows.first?.remaining == 82)
    }
    print("PASS two refreshes on one isolated Codex subprocess")
    let login = dir.appendingPathComponent("mock-login")
    let loginScript = #"""
    #!/bin/sh
    set -eu
    test "$1" = app-server
    read -r init
    echo '{"id":1,"result":{}}'
    read -r initialized
    read -r start
    echo "$start" | grep -q 'chatgpt' || exit 1
    echo '{"id":2,"result":{"type":"chatgpt","loginId":"test","authUrl":"https://auth.openai.com/test"}}'
    echo '{"method":"account/login/completed","params":{"loginId":"other","success":false}}'
    echo '{"method":"account/login/completed","params":{"loginId":"test","success":true}}'
    read -r end
    """#
    try loginScript.write(to: login, atomically: true, encoding: .utf8)
    try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: login.path)
    var opened: URL?
    try RPC(Command(executable: login)).signIn(cancelled: { false }) { opened = $0 }
    precondition(opened?.absoluteString == "https://auth.openai.com/test")
    print("PASS browser URL handoff and matching completion")
    let rejected = dir.appendingPathComponent("mock-invalid-url")
    try loginScript.replacingOccurrences(of: "auth.openai.com", with: "invalid.example").write(to: rejected, atomically: true, encoding: .utf8)
    try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: rejected.path)
    do {
        try RPC(Command(executable: rejected)).signIn(cancelled: { false }) { _ in fatalError("Unexpected login host") }
        fatalError("Unexpected success")
    } catch is Problem {}
    do {
        try RPC(Command(executable: login)).signIn(cancelled: { true }) { _ in fatalError("Cancelled sign-in launched browser") }
        fatalError("Expected cancellation")
    } catch is CancellationError {}
    print("PASS cancelled sign-in and invalid browser link rejection")
    try testClaudeUsage(dir)
    let account = Account(source: .claude, path: dir.path)
    let settings = dir.appendingPathComponent("settings.json")
    try Data(#"{"theme":"dark"}"#.utf8).write(to: settings)
    try Claude.configure(account, enable: true)
    precondition(Claude.hasLegacyStatus(account))
    try Claude.configure(account, enable: false)
    precondition(!Claude.hasLegacyStatus(account))
    let restored = try decode(Data(contentsOf: settings))
    precondition(restored["theme"] as? String == "dark" && restored["statusLine"] == nil)
    try Data(#"{"statusLine":{"command":"custom"}}"#.utf8).write(to: settings)
    precondition(!Claude.hasLegacyStatus(account))
    do { try Claude.configure(account, enable: true); fatalError("Replaced a custom command") } catch is Problem {}
    print("PASS quota windows, free tier, validation, Claude connect/disconnect and custom status line")
}
