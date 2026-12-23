import AppKit
import Foundation
import CryptoKit

struct MacRelease {
    let number: String
    let installer: URL
    let digest: String?
    static let page = URL(string: "https://github.com/yiming-b/Token_monitor/releases")!

    // A newer Windows-only release must not hide the most recent Mac package.
    static func latest(_ data: Data) throws -> MacRelease {
        struct Release: Decodable {
            struct Asset: Decodable { let name, state: String; let digest: String? }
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
            guard let asset = release.assets.first(where: { $0.name == file && $0.state == "uploaded" }) else { return nil }
            return MacRelease(number: number, installer: page.appendingPathComponent("download/\(tag)/\(file)"), digest: asset.digest)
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

    func stage(_ data: Data, in directory: URL? = nil) throws -> URL {
        let checksum = SHA256.hash(data: data).map { String(format: "%02x", $0) }.joined()
        guard !data.isEmpty, digest == "sha256:" + checksum else {
            throw Problem("The Mac installer did not match the GitHub release.")
        }
        guard let folder = directory ?? fm.urls(for: .downloadsDirectory, in: .userDomainMask).first else {
            throw Problem("Downloads is unavailable.")
        }
        try fm.createDirectory(at: folder, withIntermediateDirectories: true)
        // Keep previous downloads, including copies with the same version.
        let base = installer.deletingPathExtension().lastPathComponent
        for index in 0...999 {
            let suffix = index == 0 ? "" : " (\(index))"
            let file = folder.appendingPathComponent(base + suffix + ".pkg")
            do {
                try data.write(to: file, options: .withoutOverwriting)
                return file
            } catch CocoaError.fileWriteFileExists { continue }
        }
        throw Problem("Choose another download location or clear older copies.")
    }

    func download() async throws -> URL {
        let request = URLRequest(url: installer, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 90)
        let session = URLSession(configuration: .ephemeral)
        defer { session.finishTasksAndInvalidate() }
        let (data, response) = try await session.data(for: request)
        guard (response as? HTTPURLResponse)?.statusCode == 200, response.url?.scheme == "https" else {
            throw Problem("Couldn’t download the Mac installer.")
        }
        return try stage(data)
    }

    @MainActor static func present(startup: Bool = false) async {
        let alert = NSAlert()
        var installing = false
        do {
            let release = try await check()
            if release.number.compare(version, options: .numeric) == .orderedDescending {
                if startup {
                    guard NSApp.modalWindow == nil else { return }
                    NSApp.activate(ignoringOtherApps: true)
                }
                alert.messageText = "Token Monitor \(release.number) is available"
                alert.informativeText = "Save the verified package in Downloads and open Installer? Installation closes the running copy and starts the new version."
                alert.addButton(withTitle: "Download and install")
                alert.addButton(withTitle: "Cancel")
                guard presentCentered(alert) == .alertFirstButtonReturn else { return }
                installing = true
                let file = try await release.download()
                if !NSWorkspace.shared.open(file) {
                    NSWorkspace.shared.activateFileViewerSelecting([file])
                    let notice = NSAlert()
                    notice.messageText = "Installer couldn’t open the package"
                    notice.informativeText = "The download was saved. You can open it from Finder.\n\n" + file.path
                    presentCentered(notice)
                }
            } else {
                if startup { return }
                alert.messageText = "You’re up to date"
                alert.informativeText = "Token Monitor \(version) for macOS"
                presentCentered(alert)
            }
        } catch {
            if startup && !installing { return }
            let failure = NSAlert()
            failure.messageText = installing ? "Couldn’t prepare the verified installer" : "Couldn’t check for updates"
            failure.informativeText = "Try again later or check the releases on GitHub."
            failure.addButton(withTitle: "Open GitHub")
            failure.addButton(withTitle: "Cancel")
            if presentCentered(failure) == .alertFirstButtonReturn { open(page) }
        }
    }

    @MainActor @discardableResult static func presentCentered(_ alert: NSAlert) -> NSApplication.ModalResponse {
        alert.layout()
        centerDialog(alert.window)
        return alert.runModal()
    }

    @MainActor static func open(_ url: URL) {
        guard !NSWorkspace.shared.open(url) else { return }
        let alert = NSAlert()
        alert.messageText = "Couldn’t open your browser"
        alert.informativeText = page.absoluteString
        presentCentered(alert)
    }
}

func testMacUpdates() throws {
    let fixture = #"""
    [
      {"tag_name":"v0.9.0","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.9.0-macos-universal.pkg","state":"uploaded"}]},
      {"tag_name":"v0.11.0","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.11.0-windows-x64.msi","state":"uploaded"}]},
      {"tag_name":"v0.10.0","draft":false,"prerelease":false,"assets":[{"name":"TokenMonitor-0.10.0-macos-universal.pkg","state":"uploaded","digest":"sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"}]},
      {"tag_name":"v0.12.0","draft":false,"prerelease":true,"assets":[{"name":"TokenMonitor-0.12.0-macos-universal.pkg","state":"uploaded"}]},
      {"tag_name":"v1.0.0","draft":true,"prerelease":false,"assets":[{"name":"TokenMonitor-1.0.0-macos-universal.pkg","state":"uploaded"}]}
    ]
    """#
    let result = try MacRelease.latest(Data(fixture.utf8))
    precondition(result.number == "0.10.0" && result.installer.absoluteString == "https://github.com/yiming-b/Token_monitor/releases/download/v0.10.0/TokenMonitor-0.10.0-macos-universal.pkg")
    precondition((try? MacRelease.latest(Data("[]".utf8))) == nil)
    let folder = fm.temporaryDirectory.appendingPathComponent(UUID().uuidString)
    defer { try? fm.removeItem(at: folder) }
    precondition((try? result.stage(Data("wrong".utf8), in: folder)) == nil)
    let file = try result.stage(Data("abc".utf8), in: folder)
    let second = try result.stage(Data("abc".utf8), in: folder)
    let contents = try Data(contentsOf: file)
    precondition(file != second && contents == Data("abc".utf8) && fm.fileExists(atPath: second.path))
    print("PASS Mac download digest, retention and duplicate file handling")
    print("PASS stable Mac update selection and installer URL")
}
