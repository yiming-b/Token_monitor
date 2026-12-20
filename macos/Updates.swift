import AppKit
import Foundation

struct MacRelease {
    let number: String
    let installer: URL
    static let page = URL(string: "https://github.com/yiming-b/Token_monitor/releases")!
    static let feedback = URL(string: "mailto:yiming.bian1217@gmail.com?subject=Token%20Monitor%20feedback")!

    // A newer Windows-only release must not hide the most recent Mac package.
    static func latest(_ data: Data) throws -> MacRelease {
        struct Release: Decodable {
            struct Asset: Decodable { let name, state: String }
            let tag_name: String
            let draft, prerelease: Bool
            let assets: [Asset]
        }
        let releases = try JSONDecoder().decode([Release].self, from: data)
        let versions = releases.compactMap { release -> MacRelease? in
            let tag = release.tag_name
            guard !release.draft, !release.prerelease,
                  tag.wholeMatch(of: #/v[0-9]{1,8}\.[0-9]{1,8}\.[0-9]{1,8}/#) != nil else { return nil }
            let number = String(tag.dropFirst())
            let file = "TokenMonitor-\(number)-macos-universal.pkg"
            guard release.assets.contains(where: { $0.name == file && $0.state == "uploaded" }) else { return nil }
            return MacRelease(number: number, installer: page.appendingPathComponent("download/\(tag)/\(file)"))
        }
        guard let best = versions.max(by: { $0.number.compare($1.number, options: .numeric) == .orderedAscending })
        else { throw Problem("No Mac release found.") }
        return best
    }

    static func check() async throws -> MacRelease {
        var request = URLRequest(url: URL(string: "https://api.github.com/repos/yiming-b/Token_monitor/releases?per_page=100")!,
                                 cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 12)
        request.setValue("TokenMonitor/\(version)", forHTTPHeaderField: "User-Agent")
        let (data, response) = try await URLSession.shared.data(for: request)
        guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw Problem("GitHub unavailable.") }
        return try latest(data)
    }

    @MainActor static func present() async {
        let alert = NSAlert()
        var destination: URL?
        do {
            let release = try await check()
            if release.number.compare(version, options: .numeric) == .orderedDescending {
                destination = release.installer
                alert.messageText = "Token Monitor \(release.number) is available"
                alert.informativeText = "You have \(version). Download the Mac installer from GitHub, then quit Token Monitor before installing."
                alert.addButton(withTitle: "Download")
            } else {
                alert.messageText = "You’re up to date"
                alert.informativeText = "Token Monitor \(version) for macOS"
            }
        } catch {
            destination = page
            alert.messageText = "Couldn’t check for updates"
            alert.informativeText = "Try again later or check the releases on GitHub."
            alert.addButton(withTitle: "Open GitHub")
        }
        alert.addButton(withTitle: destination == nil ? "OK" : "Cancel")
        if alert.runModal() == .alertFirstButtonReturn, let destination { open(destination) }
    }

    @MainActor static func open(_ url: URL) {
        guard !NSWorkspace.shared.open(url) else { return }
        let alert = NSAlert()
        alert.messageText = url == feedback ? "Email feedback to yiming.bian1217@gmail.com" : "Couldn’t open your browser"
        alert.informativeText = url == feedback ? "Set up a mail app or use your webmail." : page.absoluteString
        alert.runModal()
    }
}

func testMacUpdates() throws {
    let fixture = #"""
    [
      {"tag_name":"v0.9.0","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.9.0-macos-universal.pkg","state":"uploaded"}]},
      {"tag_name":"v0.11.0","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.11.0-windows-x64.msi","state":"uploaded"}]},
      {"tag_name":"v0.10.0","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.10.0-macos-universal.pkg","state":"uploaded"}]},
      {"tag_name":"v0.12.0","draft":false,"prerelease":true,"assets":[{"name":"TokenMonitor-0.12.0-macos-universal.pkg","state":"uploaded"}]},
      {"tag_name":"v1.0.0","draft":true,"prerelease":false,"assets":[{"name":"TokenMonitor-1.0.0-macos-universal.pkg","state":"uploaded"}]}
    ]
    """#
    let result = try MacRelease.latest(Data(fixture.utf8))
    precondition(result.number == "0.10.0" && result.installer.absoluteString == "https://github.com/yiming-b/Token_monitor/releases/download/v0.10.0/TokenMonitor-0.10.0-macos-universal.pkg")
    precondition((try? MacRelease.latest(Data("[]".utf8))) == nil)
    print("PASS stable Mac update selection and installer URL")
}
