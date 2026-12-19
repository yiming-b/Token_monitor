import Foundation

func testClaudeUsage(_ dir: URL) throws {
    let iso = ISO8601DateFormatter()
    let start = iso.date(from: "2026-12-31T23:30:00Z")!
    let report = """
    You are currently using your subscription to power your Claude Code usage
    Current session: 23% used · 1h 8m of 5h · resets Dec 31, 8:10pm (America/New_York)
    Current week (all models): 4% used · day 2 of 7 · resets Jan 5, 1pm (America/New_York)
    Current week (Sonnet): 95% used
    """
    let parsed = ClaudeUsage.parse(report, now: start)
    precondition(parsed?.windows.map(\.remaining) == [77, 96])
    precondition(parsed?.windows.first?.reset == iso.date(from: "2027-01-01T01:10:00Z"))
    precondition(parsed?.windows.last?.reset == iso.date(from: "2027-01-05T18:00:00Z"))
    precondition(ClaudeUsage.parse("Current session: 0% used")?.windows.map(\.remaining) == [100])
    let weekly = ClaudeUsage.parse("Current week (all models): 12.5% remaining")
    precondition(weekly?.windows.map(\.minutes) == [10080] && weekly?.windows.first?.remaining == 12.5)
    precondition(ClaudeUsage.parse("Current session: 101% used\nCurrent week (Opus): 5% used") == nil)
    precondition(ClaudeUsage.parse("Loading usage data…") == nil)
    for (message, expected) in [("429 Too Many Requests", "limiting usage checks"),
                                ("Not logged in", "new login"),
                                ("Network error", "connection"),
                                ("Unknown command", "Update Claude Code")] {
        do {
            _ = try ClaudeUsage.reading(["result": message + " PRIVATE", "is_error": true])
            fatalError("Error response was accepted")
        } catch let problem as Problem {
            precondition(problem.message.contains(expected) && !problem.message.contains("PRIVATE"))
        }
    }
    precondition((try? ClaudeUsage.reading(["result": report, "num_turns": 1])) == nil)
    print("PASS Claude session, weekly, partial limits, year rollover, time zone and error handling")

    let claude = dir.appendingPathComponent("mock-claude")
    let script = #"""
    #!/bin/sh
    set -eu
    test "$1" = --settings
    echo "$2" | grep -q '"disableAllHooks":true'
    shift 2
    test "$1" = --setting-sources && test -z "$2" || exit 2
    test "$3" = --strict-mcp-config && test "$4" = --tools && test -z "$5" || exit 2
    shift 5
    test "$*" = "--no-session-persistence --output-format json --print /usage"
    test ! -t 0
    echo 'update available' >&2
    printf '%s' '{"type":"result","subtype":"success","num_turns":0,'
    sleep 0.1
    printf '%s\n' '"is_error":false,"result":"Current session: 25% used · 1h of 5h\nCurrent week (all models): 9% used · day 1 of 7"}'
    exec sleep 12
    """#
    try script.write(to: claude, atomically: true, encoding: .utf8)
    try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: claude.path)
    let began = Channel.now
    let result = try ClaudeUsage.read(Command(executable: claude), timeout: 4)
    precondition(result.windows.map(\.remaining) == [75,91] && Channel.now - began < 3)
    let silent = dir.appendingPathComponent("silent")
    try "#!/bin/sh\nexec sleep 12\n".write(to: silent, atomically: true, encoding: .utf8)
    try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: silent.path)
    let check = Channel.now
    do {
        _ = try ClaudeUsage.read(Command(executable: silent), timeout: 0.4)
        fatalError("Expected timeout")
    } catch let problem as Problem {
        precondition(problem.message.contains("timed out") && Channel.now - check < 2)
    }
    print("PASS noninteractive Claude /usage, split JSON, stderr isolation and timeout")
}
