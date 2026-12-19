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
    model.feedback = true
    _ = try render(Dashboard(model: model), "tiny")
    model.prefs.accounts = accounts
    precondition(model.reorder(accounts[0].id.uuidString, over: accounts[2].id))
    precondition(model.prefs.accounts.last == accounts[0])
    print("PASS SwiftUI layouts, themes, account editor and reordering")
}

func testProviders() throws {
    let screen = "Current session\n ▉▉▉ 23% used\nCurrent week (all models) 4% used\nResets 10pm"
    precondition(ClaudeUsage.parse(screen)?.windows.map(\.remaining) == [77,96])
    precondition(ClaudeUsage.parse("Loading usage data…") == nil)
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
    let claude = dir.appendingPathComponent("mock-claude")
    let streaming = #"""
    #!/bin/sh
    printf '\033[1mCurrent session\033[0m\n 25%% used\nCurrent week (all models)\n 9%% used\n'
    while true; do printf '\033[1G.'; sleep 0.05; done
    """#
    try streaming.write(to: claude, atomically: true, encoding: .utf8)
    try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: claude.path)
    let start = Channel.now
    let result = try ClaudeUsage.read(Command(executable: claude), timeout: 4)
    precondition(result?.windows.map(\.remaining) == [75,91] && Channel.now - start < 2)
    let silent = dir.appendingPathComponent("silent")
    try "#!/bin/sh\nexec sleep 12\n".write(to: silent, atomically: true, encoding: .utf8)
    try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: silent.path)
    let began = Channel.now
    let empty = try ClaudeUsage.read(Command(executable: silent), timeout: 0.4)
    precondition(empty == nil && Channel.now - began < 2)
    print("PASS live terminal redraw and silent process timeout")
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
