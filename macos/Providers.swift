import Foundation
import AppKit
import Darwin

private let workspace = storage.appendingPathComponent("Workspace")

// A CLI or one of its descendants may leave a pipe open. Never wait for EOF
// past the deadline, even if the child ignores termination.
enum Channel {
    static var now: TimeInterval { ProcessInfo.processInfo.systemUptime }
    static func read(_ fd: Int32, until end: TimeInterval, cancelled: () -> Bool = { false }) throws -> Data {
        var descriptor = pollfd(fd: fd, events: Int16(POLLIN), revents: 0)
        var bytes = [UInt8](repeating: 0, count: 16384)
        while now < end {
            if cancelled() { throw CancellationError() }
            let ready = poll(&descriptor, 1, 100)
            if ready == 0 || (ready < 0 && errno == EINTR) { continue }
            guard ready > 0, descriptor.revents & Int16(POLLIN) != 0 else { return Data() }
            let count = Darwin.read(fd, &bytes, bytes.count)
            if count < 0 && (errno == EINTR || errno == EAGAIN) { continue }
            return count > 0 ? Data(bytes.prefix(count)) : Data()
        }
        throw Problem("The connection timed out. Please try again.")
    }
    static func stop(_ p: Process) {
        guard p.isRunning else { return }
        p.terminate()
        DispatchQueue.global().asyncAfter(deadline: .now() + 0.5) {
            if p.isRunning { kill(p.processIdentifier, SIGKILL) }
        }
    }
}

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
        let locator = ToolLocator.local
        var env = ProcessInfo.processInfo.environment
        guard let executable = locator.find(source) else {
            throw Problem("Couldn’t find the \(source.toolName). Open Edit for installation steps.")
        }
        url = executable
        env["PATH"] = ([url.deletingLastPathComponent().path] + locator.path).joined(separator: ":")
        if !account.path.isEmpty { env[source.key] = account.path }
        if source == .claude {
            env.removeValue(forKey: "CLAUDE_CODE_OAUTH_TOKEN")
            env["DISABLE_AUTOUPDATER"] = "1"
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

    func launch(_ args: [String], timeout: Double, stdin: Pipe? = nil, stdout: Pipe? = nil, combineOutput: Bool = false) throws -> Process {
        let p = Process()
        p.executableURL = url
        p.arguments = options + args
        p.environment = environment
        try fm.createDirectory(at: workspace, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        p.currentDirectoryURL = workspace
        p.standardInput = stdin?.fileHandleForReading ?? FileHandle.nullDevice
        p.standardOutput = stdout?.fileHandleForWriting ?? FileHandle.nullDevice
        p.standardError = combineOutput ? p.standardOutput : FileHandle.nullDevice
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

    func identity(timeout: Double = 4) throws -> Object {
        let output = Pipe()
        let p = try launch(["auth", "status", "--json"], timeout: 0, stdout: output)
        defer { Channel.stop(p) }
        var data = Data()
        let end = Channel.now + timeout
        while data.count < 256000 {
            let chunk = try Channel.read(output.fileHandleForReading.fileDescriptor, until: end)
            if chunk.isEmpty { break }
            data.append(chunk)
            if (try? decode(data)) != nil { break }
        }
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

    // Claude Code opens the default browser itself and owns the OAuth callback.
    // Retain only a validated retry URL, never log or display raw login output.
    static func claudeLink(_ data: Data) -> URL? {
        let text = String(decoding: data, as: UTF8.self)
            .replacingOccurrences(of: #"\x1b\[[0-?]*[ -/]*[@-~]"#, with: "", options: .regularExpression)
        for line in text.split(whereSeparator: \.isNewline).dropLast(text.last?.isNewline == true ? 0 : 1) {
            guard let range = line.range(of: "https://") else { continue }
            let candidate = line[range.lowerBound...].prefix { !$0.isWhitespace }
            if let url = URL(string: String(candidate)), url.user == nil, url.password == nil,
               let name = url.host?.lowercased(),
               ["claude.ai", "claude.com", "platform.claude.com", "console.anthropic.com"].contains(name),
               url.path.hasSuffix("/oauth/authorize"), url.query != nil { return url }
        }
        return nil
    }

    func signInClaude(cancelled: () -> Bool, retryLink: (URL) -> Void) throws -> Object {
        if cancelled() { throw CancellationError() }
        let input = Pipe(), output = Pipe()
        let p = try launch(["auth", "login", "--claudeai"], timeout: 0, stdin: input, stdout: output, combineOutput: true)
        defer {
            try? input.fileHandleForWriting.close()
            Channel.stop(p)
        }
        var received = Data()
        var offeredLink = false
        let end = Channel.now + 240
        while p.isRunning && Channel.now < end {
            if cancelled() { throw CancellationError() }
            if let chunk = try? Channel.read(output.fileHandleForReading.fileDescriptor, until: min(end, Channel.now + 0.25), cancelled: cancelled) {
                if chunk.isEmpty { Thread.sleep(forTimeInterval: 0.05); continue }
                if !offeredLink && received.count < 64000 {
                    received.append(chunk)
                    if let url = Self.claudeLink(received) {
                        offeredLink = true
                        retryLink(url)
                        received.removeAll()
                    }
                }
            }
        }
        if cancelled() { throw CancellationError() }
        guard !p.isRunning, p.terminationStatus == 0 else {
            throw Problem("Claude sign-in did not finish. Update the Claude Code CLI and try signing in again.")
        }
        return try identity()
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
        Channel.stop(process)
    }
    func send(_ data: Object) throws {
        try input.fileHandleForWriting.write(contentsOf: JSONSerialization.data(withJSONObject: data) + Data([10]))
    }
    func receive(until end: TimeInterval, cancelled: () -> Bool = { false }) throws -> Object {
        while Channel.now < end && buffer.count < 4_000_000 {
            if cancelled() { throw CancellationError() }
            if let end = buffer.firstIndex(of: 10) {
                let row = buffer.prefix(upTo: end)
                buffer.removeSubrange(...end)
                if let message = try? decode(row) { return message }
                continue
            }
            let chunk = try Channel.read(output.fileHandleForReading.fileDescriptor, until: end, cancelled: cancelled)
            if chunk.isEmpty { break }
            buffer.append(chunk)
        }
        throw Problem("Codex stopped responding. Refresh to reconnect.")
    }
    func request(_ method: String, _ params: Any = NSNull(), cancelled: () -> Bool = { false }) throws -> Object {
        sequence += 1
        try send(["id": sequence, "method": method, "params": params])
        let end = Channel.now + 10
        while true {
            let message = try receive(until: end, cancelled: cancelled)
            guard message["id"] as? Int == sequence else { continue }
            guard let result = message["result"] as? Object else {
                throw Problem(method == "account/login/start" ? "Codex could not start browser sign-in. Update Codex and retry." : "Codex could not read usage. Check your login and refresh.")
            }
            return result
        }
    }
    func initialize(cancelled: () -> Bool = { false }) throws {
        if sequence == 0 {
            _ = try request("initialize", ["clientInfo": ["name": "token_monitor", "title": "Token Monitor", "version": version]], cancelled: cancelled)
            try send(["method": "initialized"])
        }
    }
    func signIn(cancelled: () -> Bool, open: (URL) -> Void) throws {
        try initialize(cancelled: cancelled)
        let start = try request("account/login/start", ["type": "chatgpt"], cancelled: cancelled)
        guard let id = start["loginId"] as? String, !id.isEmpty,
              let address = start["authUrl"] as? String, let url = URL(string: address),
              url.scheme == "https", url.user == nil, url.password == nil,
              let host = url.host?.lowercased(), ["auth.openai.com", "chatgpt.com", "auth.chatgpt.com"].contains(host)
        else { throw Problem("Codex did not return a valid ChatGPT sign-in link. Update Codex and try again.") }
        var finished = false
        defer {
            if !finished { try? send(["id": sequence + 1, "method": "account/login/cancel", "params": ["loginId": id]]) }
        }
        if cancelled() { throw CancellationError() }
        open(url)
        let end = Channel.now + 240
        while true {
            let event = try receive(until: end, cancelled: cancelled)
            guard event["method"] as? String == "account/login/completed",
                  let params = event["params"] as? Object, params["loginId"] as? String == id else { continue }
            finished = true
            guard params["success"] as? Bool == true else { throw Problem("ChatGPT sign-in did not finish. Try again.") }
            return
        }
    }
    func read() throws -> Reading {
        let timeout = Command.deadline(process, seconds: 20)
        defer { timeout.cancel() }
        try initialize()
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
    private var nextReset: Date?
    private var identity = Object()
    private var identityError: String?
    private var checked = Date.distantPast
    private var lastLive: Reading?
    private var nextCheck = Date.distantPast
    private var lastAttempt = Date.distantPast
    private var usageError: String?
    init(verified: Object? = nil) {
        if let verified {
            identity = verified
            checked = Date()
        }
    }
    static func snapshot(_ file: URL) throws -> Reading {
        let attrs = try file.resourceValues(forKeys: [.fileSizeKey, .contentModificationDateKey, .isRegularFileKey])
        guard attrs.isRegularFile == true, (attrs.fileSize ?? 0) < 2_000_000 else { throw Problem("Choose a usage JSON file under 2 MB.") }
        return try Reading.parse(decode(Data(contentsOf: file)), date: attrs.contentModificationDate ?? Date())
    }
    static func freshCodex(read: () throws -> Reading, reconnect: () -> Void) throws -> Reading {
        let waiting = "Codex hasn’t reported the new allowance yet. Refresh in a moment."
        for attempt in 0...1 {
            do {
                var result = try read()
                let observed = result.date ?? Date()
                let expired = result.windows.filter { $0.value(observed) == nil }
                if expired.isEmpty { return result }
                if attempt == 1 {
                    if expired.count == result.windows.count { throw Problem(waiting) }
                    result.error = waiting
                    return result
                }
            } catch {
                reconnect()
                if attempt == 1 || (error as? Problem)?.message.contains("Sign in") == true { throw error }
                continue
            }
            reconnect()
        }
        throw Problem(waiting)
    }

    func read(_ account: Account, force: Bool) throws -> Reading {
        dispatchPrecondition(condition: .onQueue(queue))
        if account.source == .codex {
            if force || (nextReset ?? .distantFuture) <= Date() { rpc = nil }
            let fresh = try Self.freshCodex(read: {
                if rpc?.process.isRunning != true { rpc = try RPC(Command(account)) }
                return try rpc!.read()
            }, reconnect: { rpc = nil })
            nextReset = fresh.windows.compactMap(\.reset).filter { $0 > Date() }.min()
            return fresh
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
            if identityError == nil {
                do {
                    lastLive = try ClaudeUsage.read(Command(account))
                    usageError = nil
                } catch { usageError = error.localizedDescription }
            }
            let unavailable = identityError != nil || usageError != nil
            nextCheck = Date().addingTimeInterval(unavailable ? 60 : 300)
            if !unavailable, let reset = lastLive?.windows.compactMap(\.reset).min() {
                nextCheck = min(nextCheck, reset.addingTimeInterval(1))
            }
        }
        let stamp = try? account.snapshot.resourceValues(forKeys: [.contentModificationDateKey]).contentModificationDate
        if account.source == .claude, let lastLive, (lastLive.date ?? .distantPast) >= (stamp ?? .distantPast) {
            reading = lastLive
        } else if account.source == .claude && !fm.fileExists(atPath: account.snapshot.path) {
            reading.error = "No reading yet. Refresh to check Claude usage."
        } else {
            reading = try Self.snapshot(account.snapshot)
        }
        if account.source == .claude {
            reading.email = identity["email"] as? String ?? ""
            reading.tier = identity["subscriptionType"] as? String ?? ""
            if let usageError, (reading.date ?? .distantPast) < lastAttempt {
                reading.error = usageError
            }
            if let identityError { reading.error = identityError }
        }
        return reading
    }
}
