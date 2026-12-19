import Foundation

func testSetup(_ root: URL) throws {
    let a = Account(), b = Account()
    precondition(Preferences().accounts.isEmpty && !a.browserProfile.path.isEmpty)
    precondition(a.browserProfile.path != b.browserProfile.path && a.path.isEmpty)
    let existing = Preferences(accounts: [a, b.browserProfile])
    let roundTrip = try JSONDecoder().decode(Preferences.self, from: JSONEncoder().encode(existing))
    precondition(roundTrip.accounts == existing.accounts)
    print("PASS empty first launch, isolated browser profiles and saved account preservation")

    let locator = ToolLocator(home: root.path, applications: [root.path + "/Applications"], path: [root.path + "/bin"])
    func make(_ file: String, script: String = "#!/bin/sh\nexit 1\n") throws -> URL {
        let url = root.appendingPathComponent(file)
        try fm.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try script.write(to: url, atomically: true, encoding: .utf8)
        try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: url.path)
        return url
    }
    _ = try make("Applications/Claude.app/Contents/MacOS/Claude")
    precondition(locator.find(.codex) == nil && locator.find(.claude) == nil)
    let bundled = try make("Applications/ChatGPT.app/Contents/Resources/codex-cli/CodexCLI.app/Contents/MacOS/codex")
    precondition(locator.find(.codex)?.path == bundled.path)
    let codex = try make("bin/codex")
    precondition(locator.find(.codex)?.path == codex.path)
    let base = "Library/Application Support/Claude/claude-code/"
    let suffix = "/claude.app/Contents/MacOS/claude"
    _ = try make(base + "2.1.9" + suffix)
    let script = #"""
    #!/bin/sh
    set -eu
    case "$*" in
    'auth login --claudeai')
        echo 'Opening browser to sign in...' >&2
        echo 'If the browser did not open, visit: https://claude.com/cai/oauth/authorize?example=1' >&2
        sleep 0.4
        ;;
    'auth status --json')
        echo '{"loggedIn":true,"authMethod":"claude.ai","apiProvider":"firstParty","email":"reader@example.com"}'
        ;;
    *) exit 2 ;;
    esac
    """#
    let newest = try make(base + "2.1.100" + suffix, script: script)
    precondition(locator.find(.claude)?.path == newest.path)
    print("PASS nested ChatGPT binary, standalone tool priority and versioned Claude Desktop discovery")
    let cli = Command(executable: newest)
    var retry: URL?
    let identity = try cli.signInClaude(cancelled: { false }) { retry = $0 }
    precondition(identity["email"] as? String == "reader@example.com" && retry?.host == "claude.com")
    let bad = Data("https://invalid.example/oauth/authorize?example=1\n".utf8)
    precondition(Command.claudeLink(bad) == nil)
    do {
        _ = try cli.signInClaude(cancelled: { true }) { _ in fatalError("Cancelled login opened") }
        fatalError("Expected cancellation")
    } catch is CancellationError {}
    print("PASS Claude browser sign-in callback, automatic verification and cancellation")
}
