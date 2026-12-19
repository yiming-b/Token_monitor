import Foundation

extension Source {
    var toolName: String { self == .codex ? "Codex CLI" : "Claude Code CLI" }
    var installGuide: URL {
        URL(string: self == .codex ? "https://learn.chatgpt.com/docs/codex/cli" : "https://code.claude.com/docs/en/quickstart")!
    }
    var installer: String {
        self == .codex ? "curl -fsSL https://chatgpt.com/codex/install.sh | sh" : "curl -fsSL https://claude.ai/install.sh | bash"
    }
}

// Finder-launched apps usually inherit a much shorter PATH than Terminal.
// Resolve the executable afresh so desktop upgrades and new installs work
// without a restart. Never use the Claude desktop GUI as the CLI.
struct ToolLocator {
    let home: String
    let applications: [String]
    let path: [String]

    static var local: ToolLocator {
        let home = fm.homeDirectoryForCurrentUser.path
        let inherited = (ProcessInfo.processInfo.environment["PATH"] ?? "").split(separator: ":").map(String.init)
        let bins = [home + "/.local/bin", "/opt/homebrew/bin", "/usr/local/bin",
                    home + "/.npm-global/bin", home + "/.volta/bin", home + "/.bun/bin",
                    home + "/.codex/bin", home + "/Library/pnpm"]
        return ToolLocator(home: home, applications: [home + "/Applications", "/Applications"],
                           path: bins + inherited.filter { $0.hasPrefix("/") } + ["/usr/bin", "/bin"])
    }

    private func versions(_ base: String) -> [String] {
        let names = (try? fm.contentsOfDirectory(atPath: base)) ?? []
        return names.filter { $0.range(of: #"^v?[0-9]+(\.[0-9]+)+([+-][A-Za-z0-9.-]+)?$"#, options: .regularExpression) != nil }
            .sorted { $0.compare($1, options: .numeric) == .orderedDescending }
            .map { base + "/" + $0 }
    }

    func find(_ source: Source) -> URL? {
        guard !source.isFile else { return nil }
        var candidates = path.map { $0 + "/" + source.tool }
        candidates += versions(home + "/.nvm/versions/node").map { $0 + "/bin/" + source.tool }
        if source == .codex {
            for folder in applications {
                for name in ["ChatGPT", "Codex"] {
                    let base = folder + "/" + name + ".app/Contents/Resources/"
                    candidates += ["codex-cli/bin/codex", "codex-cli/CodexCLI.app/Contents/MacOS/codex", "codex"].map { base + $0 }
                }
            }
        } else {
            let base = home + "/Library/Application Support/Claude/claude-code"
            for directory in versions(base) + [base] {
                candidates += [directory + "/claude.app/Contents/MacOS/claude", directory + "/claude"]
            }
            for folder in applications {
                let resources = folder + "/Claude.app/Contents/Resources/"
                candidates += ["claude-code/claude.app/Contents/MacOS/claude", "claude-code/claude", "claude"].map { resources + $0 }
            }
        }
        for file in candidates where fm.isExecutableFile(atPath: file) {
            var directory: ObjCBool = false
            if fm.fileExists(atPath: file, isDirectory: &directory), !directory.boolValue {
                return URL(fileURLWithPath: file)
            }
        }
        return nil
    }
}
