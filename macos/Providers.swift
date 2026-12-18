import Foundation
import AppKit

private let workspace = storage.appendingPathComponent("Workspace")

struct Command {
    let url: URL
    let environment: [String: String]
    var options = [String]()
    init(executable: URL) {
        url = executable
        environment = ["PATH": "/usr/bin:/bin"]
    }
    init(_ account: Account) throws {
        let source = account.source
        let home = fm.homeDirectoryForCurrentUser.path
        var env = ProcessInfo.processInfo.environment
        let folders = [home + "/.local/bin", "/opt/homebrew/bin", "/usr/local/bin", home + "/.npm-global/bin",
                       "/Applications/Codex.app/Contents/Resources"] + (env["PATH"] ?? "/usr/bin:/bin").components(separatedBy: ":")
        env["PATH"] = folders.filter { $0.hasPrefix("/") }.joined(separator: ":")
        guard let path = folders.filter({ $0.hasPrefix("/") }).map({ $0 + "/" + source.tool }).first(where: fm.isExecutableFile(atPath:)) else {
            throw Problem("Install \(source.tool) CLI, then refresh.")
        }
        url = URL(fileURLWithPath: path)
        if !account.path.isEmpty { env[source.key] = account.path }
        if source == .claude {
            env.removeValue(forKey: "CLAUDE_CODE_OAUTH_TOKEN")
            var session = ["ANTHROPIC_BASE_URL": "https://api.anthropic.com"]
            for key in ["ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_CUSTOM_HEADERS", "ANTHROPIC_MODEL",
                        "ANTHROPIC_DEFAULT_SONNET_MODEL", "ANTHROPIC_DEFAULT_OPUS_MODEL", "ANTHROPIC_DEFAULT_HAIKU_MODEL",
                        "CLAUDE_CODE_USE_BEDROCK", "CLAUDE_CODE_USE_VERTEX", "CLAUDE_CODE_USE_FOUNDRY"] {
                session[key] = ""
            }
            for (key, value) in session { env[key] = value }
            let overrides = try JSONSerialization.data(withJSONObject: ["env": session])
            options = ["--settings", String(decoding: overrides, as: UTF8.self)]
        }
        environment = env
    }

    func launch(_ args: [String], timeout: Double, stdin: Pipe? = nil, stdout: Pipe? = nil) throws -> Process {
        let p = Process()
        p.executableURL = url
        p.arguments = options + args
        p.environment = environment
        try fm.createDirectory(at: workspace, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        p.currentDirectoryURL = workspace
        p.standardInput = stdin?.fileHandleForReading ?? FileHandle.nullDevice
        p.standardOutput = stdout?.fileHandleForWriting ?? FileHandle.nullDevice
        p.standardError = FileHandle.nullDevice
        try p.run()
        try? stdin?.fileHandleForReading.close()
        try? stdout?.fileHandleForWriting.close()
        if timeout > 0 { Self.deadline(p, seconds: timeout) }
        return p
    }

    @discardableResult static func deadline(_ process: Process, seconds: Double) -> DispatchWorkItem {
        let item = DispatchWorkItem { [weak process] in
            if let process, process.isRunning { process.terminate() }
        }
        DispatchQueue.global().asyncAfter(deadline: .now() + seconds, execute: item)
        return item
    }

    func signInCodex() throws {
        let p = try launch(["login"], timeout: 240)
        p.waitUntilExit()
        if p.terminationStatus != 0 { throw Problem("Sign-in did not finish. Check your CLI version and try again.") }
    }

    func identity() throws -> Object {
        let output = Pipe()
        let p = try launch(["auth", "status", "--json"], timeout: 12, stdout: output)
        let data = output.fileHandleForReading.readDataToEndOfFile()
        p.waitUntilExit()
        guard let result = try? decode(data), result["loggedIn"] as? Bool == true else { throw Problem("Sign in to Claude Code.") }
        if let expected = environment["CLAUDE_CONFIG_DIR"], let actual = result["configDirectory"] as? String,
           URL(fileURLWithPath: expected).standardizedFileURL.path != URL(fileURLWithPath: actual).standardizedFileURL.path {
            throw Problem("Claude opened a different profile. Check your Claude Code version.")
        }
        guard result["authMethod"] as? String == "claude.ai", result["apiProvider"] as? String == "firstParty" else {
            throw Problem("Use a Claude subscription login to track usage.")
        }
        return result
    }

    func openClaude(_ account: Account, login: Bool = false) throws {
        let script = storage.appendingPathComponent("Claude-\(account.id)-\(login ? "login" : "open").command")
        var args = ["/usr/bin/env", "-u", "CLAUDE_CONFIG_DIR", "-u", "CLAUDE_CODE_OAUTH_TOKEN",
                    "-u", "ANTHROPIC_AUTH_TOKEN", "-u", "ANTHROPIC_API_KEY", "PATH=" + environment["PATH"]!]
        if let path = environment["CLAUDE_CONFIG_DIR"] { args.append("CLAUDE_CONFIG_DIR=" + path) }
        args += [url.path] + options
        if login { args += ["auth", "login", "--claudeai"] }
        try fm.createDirectory(at: workspace, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        let text = "#!/bin/sh\ncd " + quote(workspace.path) + " || exit 1\nexec " + args.map(quote).joined(separator: " ") + "\n"
        try text.write(to: script, atomically: true, encoding: .utf8)
        try fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: script.path)
        guard NSWorkspace.shared.open(script) else { throw Problem("Unable to open Terminal.") }
    }
}

// Requests are ordered on a private serial queue per account. Keep one stdio connection
// open between refreshes so a short interval does not repeatedly launch Codex.
final class RPC {
    let input = Pipe(), output = Pipe()
    let process: Process
    var buffer = Data()
    var sequence = 0
    init(_ command: Command) throws {
        process = try command.launch(["app-server"], timeout: 0, stdin: input, stdout: output)
    }
    deinit {
        try? input.fileHandleForWriting.close()
        if process.isRunning { process.terminate() }
    }
    func send(_ data: Object) throws {
        try input.fileHandleForWriting.write(contentsOf: JSONSerialization.data(withJSONObject: data) + Data([10]))
    }
    func request(_ method: String, _ params: Any = NSNull()) throws -> Object {
        sequence += 1
        try send(["id": sequence, "method": method, "params": params])
        while process.isRunning || !buffer.isEmpty {
            if let end = buffer.firstIndex(of: 10) {
                let row = buffer.prefix(upTo: end)
                buffer.removeSubrange(...end)
                guard let message = try? decode(row), message["id"] as? Int == sequence else { continue }
                guard let result = message["result"] as? Object else { throw Problem("Codex could not read usage. Check your login and refresh.") }
                return result
            }
            let chunk = output.fileHandleForReading.availableData
            if chunk.isEmpty || buffer.count > 4_000_000 { break }
            buffer.append(chunk)
        }
        throw Problem("Codex stopped responding. Refresh to reconnect.")
    }
    func read() throws -> Reading {
        let timeout = Command.deadline(process, seconds: 20)
        defer { timeout.cancel() }
        if sequence == 0 {
            _ = try request("initialize", ["clientInfo": ["name": "token_monitor", "title": "Token Monitor", "version": version]])
            try send(["method": "initialized"])
        }
        let account = try request("account/read", ["refreshToken": false])
        guard let info = account["account"] as? Object else { throw Problem("Sign in with ChatGPT from Edit.") }
        var reading = try Reading.parse(request("account/rateLimits/read"), codex: true)
        reading.email = info["email"] as? String ?? ""
        if reading.tier.isEmpty { reading.tier = info["planType"] as? String ?? "" }
        return reading
    }
}

// Each account has one serial queue. All mutable connection state is confined to it.
final class Provider: @unchecked Sendable {
    let queue = DispatchQueue(label: "TokenMonitor.usage", qos: .utility)
    private var rpc: RPC?
    private var identity = Object()
    private var identityError: String?
    private var checked = Date.distantPast
    private var lastLive: Reading?
    private var nextCheck = Date.distantPast
    private var lastAttempt = Date.distantPast
    private var unavailable = false
    func read(_ account: Account, force: Bool) throws -> Reading {
        dispatchPrecondition(condition: .onQueue(queue))
        if account.source == .codex {
            do {
                if rpc?.process.isRunning != true { rpc = try RPC(Command(account)) }
                return try rpc!.read()
            } catch { rpc = nil; throw error }
        }
        if account.source == .claude && (force || checked.timeIntervalSinceNow < -60) {
            do {
                let updated = try Command(account).identity()
                if updated["email"] as? String != identity["email"] as? String { lastLive = nil }
                identity = updated
                identityError = nil
            }
            catch { identity = [:]; identityError = error.localizedDescription }
            checked = Date()
        }
        var reading = Reading()
        if account.source == .claude && (force || Date() >= nextCheck) {
            lastAttempt = Date()
            unavailable = true
            if identityError == nil, let result = try? ClaudeUsage.read(Command(account)) {
                lastLive = result
                unavailable = false
            }
            nextCheck = Date().addingTimeInterval(300)
            if !unavailable, let reset = lastLive?.windows.compactMap(\.reset).min() {
                nextCheck = min(nextCheck, reset.addingTimeInterval(1))
            }
        }
        let stamp = try? account.snapshot.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate
        if account.source == .claude, let lastLive, (lastLive.date ?? .distantPast) >= (stamp ?? .distantPast) {
            reading = lastLive
        } else if account.source == .claude && !fm.fileExists(atPath: account.snapshot.path) {
            reading.error = "Connect tracking in Edit, then run /usage in Claude Code."
        } else {
            let file = account.snapshot
            let attrs = try file.resourceValues(forKeys: [.fileSizeKey, .contentModificationDateKey, .isRegularFileKey])
            guard attrs.isRegularFile == true, (attrs.fileSize ?? 0) < 2_000_000 else { throw Problem("Choose a usage JSON file under 2 MB.") }
            reading = try Reading.parse(decode(Data(contentsOf: file)), date: attrs.contentModificationDate ?? Date())
        }
        if account.source == .claude {
            reading.email = identity["email"] as? String ?? ""
            reading.tier = identity["subscriptionType"] as? String ?? ""
            if unavailable && (reading.date ?? .distantPast) < lastAttempt {
                reading.error = "Live check unavailable. Run /usage in Claude Code."
            }
            if let identityError { reading.error = identityError }
        }
        return reading
    }
}
