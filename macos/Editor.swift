import SwiftUI
import UniformTypeIdentifiers

struct Editor: View {
    @ObservedObject var model: Monitor
    @State var account: Account
    @State private var working = false
    @State private var error = ""
    @State private var confirmRemove = false
    @State private var signedIn = false
    @State private var legacyStatus = false
    @State private var missingTool = false
    @State private var browserURL: URL?
    @State private var pending: Progress?
    @State private var verified: Object?
    let isNew: Bool
    init(model: Monitor, original: Account) {
        self.model = model
        self.isNew = !model.prefs.accounts.contains(where: { $0.id == original.id })
        self._account = State(initialValue: original)
        self._missingTool = State(initialValue: !original.source.isFile && ToolLocator.local.find(original.source) == nil)
        self._legacyStatus = State(initialValue: !isNew && Claude.hasLegacyStatus(original))
    }

    var duplicate: Bool { model.prefs.accounts.contains { $0.id != account.id && $0.matches(account) } }
    var canSave: Bool { !duplicate && (account.source.isFile ? !account.path.isEmpty : !isNew || signedIn) }
    func checkTool() {
        missingTool = !account.source.isFile && ToolLocator.local.find(account.source) == nil
    }
    func attempt(_ action: () throws -> Void) {
        error = ""
        do { try action() } catch { self.error = error.localizedDescription }
    }
    func choosePhoto() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.png, .jpeg, .heic, .bmp]
        guard panel.runModal() == .OK, let url = panel.url,
              let image = NSImage(contentsOf: url), image.isValid else { return }
        let w = image.size.width, h = image.size.height, edge = min(w, h)
        guard edge > 0, let bitmap = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: 128, pixelsHigh: 128,
            bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB,
            bytesPerRow: 0, bitsPerPixel: 0) else { return }
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: bitmap)
        image.draw(in: NSRect(x: 0, y: 0, width: 128, height: 128),
                   from: NSRect(x: (w-edge)/2, y: (h-edge)/2, width: edge, height: edge), operation: .copy, fraction: 1)
        NSGraphicsContext.restoreGraphicsState()
        account.photo = bitmap.representation(using: .png, properties: [:])
    }
    func openBrowser(_ url: URL) {
        browserURL = url
        error = NSWorkspace.shared.open(url) ? "" : "Your default browser could not open the sign-in page. Use Copy link and paste it in a browser."
    }
    func cancelLogin() {
        pending?.cancel()
        pending = nil
        browserURL = nil
        working = false
        error = ""
    }
    func signIn() {
        let selected = account.browserProfile
        error = ""
        checkTool()
        guard !missingTool else { return }
        working = true
        let progress = Progress(totalUnitCount: 1)
        pending = progress
        DispatchQueue.global(qos: .userInitiated).async {
            let result = Result<Object?, Error> {
                try fm.createDirectory(at: selected.location, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
                let command = try Command(selected)
                if selected.source == .claude {
                    return try command.signInClaude(cancelled: { progress.isCancelled }) { url in
                        DispatchQueue.main.async {
                            if !progress.isCancelled { browserURL = url }
                        }
                    }
                }
                try RPC(command).signIn(cancelled: { progress.isCancelled }) { url in
                    DispatchQueue.main.async {
                        if !progress.isCancelled { openBrowser(url) }
                    }
                }
                return nil
            }
            DispatchQueue.main.async {
                guard !progress.isCancelled else { return }
                pending = nil
                browserURL = nil
                working = false
                switch result {
                case .success(let identity):
                    account.path = selected.path
                    verified = identity
                    signedIn = true
                    error = ""
                case .failure(let failure):
                    checkTool()
                    error = failure.localizedDescription
                }
            }
        }
    }

    var prerequisites: some View {
        let source = account.source
        return VStack(alignment: .leading, spacing: 10) {
            Label("\(source.toolName) required", systemImage: "exclamationmark.circle").font(.headline)
            Text("Token Monitor couldn’t find the command-line tool that reads usage. A desktop app alone may not include it.")
            Text("Open Terminal and run the official installer. Then click Check again.")
            Text(verbatim: source.installer).font(.system(size: 11, design: .monospaced))
                .textSelection(.enabled).padding(8).frame(maxWidth: .infinity, alignment: .leading)
                .background(Color.secondary.opacity(0.1), in: RoundedRectangle(cornerRadius: 6))
            HStack {
                Button("Copy command") {
                    NSPasteboard.general.clearContents()
                    NSPasteboard.general.setString(source.installer, forType: .string)
                }
                Link("Install guide", destination: source.installGuide)
                Spacer()
                Button("Check again") {
                    checkTool()
                    error = missingTool ? "Still missing. Check that \(source.tool) --version works in a new Terminal window." : ""
                }
            }
        }.font(.callout)
    }
    @ViewBuilder var connection: some View {
        if account.source.isFile {
            Button("Choose usage JSON…") {
                let panel = NSOpenPanel()
                panel.allowedContentTypes = [.json]
                if panel.runModal() == .OK, let url = panel.url { account.path = url.path }
            }
            Text(account.path.isEmpty ? "Choose a file updated by your provider tool." : account.path)
                .fixedSize(horizontal: false, vertical: true).font(.caption).foregroundStyle(.secondary).textSelection(.enabled)
        } else if missingTool {
            prerequisites
        } else {
                if isNew && !working && !signedIn {
                    Text("Sign in through your browser, then return here to add the account. Your other logins stay separate.").font(.callout)
                }
                if working {
                    HStack {
                        ProgressView().controlSize(.small)
                        Text(browserURL != nil ? "Waiting for browser sign-in…" : selectedStatus)
                        Spacer()
                        Button("Stop") { cancelLogin() }
                    }
                    if let url = browserURL {
                        HStack {
                            Button("Open browser again") { openBrowser(url) }
                            Button("Copy link") {
                                NSPasteboard.general.clearContents()
                                NSPasteboard.general.setString(url.absoluteString, forType: .string)
                            }
                        }
                    }
                } else if signedIn {
                    Label(isNew ? "Signed in. Click Add account to start tracking." : "Signed in. Save your changes.", systemImage: "checkmark.circle.fill").foregroundStyle(.green)
                } else {
                    Button { signIn() } label: {
                        Label("Sign in with \(account.source == .codex ? "ChatGPT" : "Claude")", systemImage: "safari")
                    }.buttonStyle(.borderedProminent)
                }
                if !isNew && account.source == .claude && model.readings[account.id]?.error?.contains("workspace review") == true {
                    Text("Claude needs you to review its workspace once in Terminal before it can report usage.").font(.callout)
                    Button("Review workspace…") { attempt { try Command(account).reviewWorkspace(account) } }
                }
        }
        if legacyStatus {
            DisclosureGroup("Previous Claude status line") {
                VStack(alignment: .leading, spacing: 8) {
                    Text("An earlier version added a usage line to Claude Code. You can remove it without stopping this card’s usage checks.").font(.callout)
                    Button("Remove status line") {
                        attempt { try Claude.configure(originalProfile, enable: false); legacyStatus = false }
                    }
                }.padding(.top, 6)
            }
        }
        if duplicate && (signedIn || account.source.isFile) {
            Text("Already listed. Choose another account.").foregroundStyle(.orange)
        }
    }

    var originalProfile: Account { model.prefs.accounts.first(where: { $0.id == account.id }) ?? account }
    var selectedStatus: String { account.source == .codex ? "Starting ChatGPT sign-in…" : "Waiting for Claude sign-in…" }
    var fields: some View {
        VStack(alignment: .leading, spacing: 14) {
            if isNew {
                Picker("Provider", selection: $account.source) {
                    ForEach(Source.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                }.disabled(working).onChange(of: account.source) { source in
                    account.path = ""
                    account.id = UUID()
                    signedIn = false
                    verified = nil
                    error = ""
                    checkTool()
                }
            } else { Text(account.source.rawValue).foregroundStyle(.secondary) }
            connection
            if !isNew || signedIn || account.source.isFile {
            Divider()
            HStack {
                Avatar(account: account, size: 44)
                VStack(alignment: .leading) {
                    HStack {
                        Button("Choose photo…") { choosePhoto() }
                        Button("Reset icon") { account.photo = nil }.disabled(account.photo == nil)
                    }
                    Text("Photos are center-cropped to a square.").font(.caption).foregroundStyle(.secondary)
                }
            }
            TextField("Display name · defaults to login email", text: $account.name)
            TextField("Subscription tier · automatic", text: $account.tier)
            }
        }.frame(maxWidth: .infinity, alignment: .leading).fixedSize(horizontal: false, vertical: true).padding(4)
    }
    var body: some View {
        VStack(alignment: .leading, spacing: 13) {
            Text(isNew ? "Add account" : "Edit account").font(.title2.bold())
            ScrollView { fields }
            if !error.isEmpty { Text(error).foregroundStyle(.orange).font(.callout).fixedSize(horizontal: false, vertical: true).textSelection(.enabled) }
            Divider()
            HStack {
                if !isNew { Button("Remove…", role: .destructive) { confirmRemove = true }.disabled(working) }
                Spacer()
                Button("Cancel") { cancelLogin(); model.editing = nil }.keyboardShortcut(.cancelAction)
                Button(isNew ? "Add account" : "Save changes") {
                    account.name = account.name.trimmingCharacters(in: .whitespacesAndNewlines)
                    account.tier = account.tier.trimmingCharacters(in: .whitespacesAndNewlines)
                    model.update(account, verified: verified)
                }.disabled(!canSave || working).keyboardShortcut(.defaultAction)
            }
        }.padding(20).frame(minWidth: 420, idealWidth: 440, minHeight: 330, idealHeight: 520)
        .background(Color(nsColor: .windowBackgroundColor)).onDisappear { pending?.cancel() }
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in
            if !working { checkTool(); if !missingTool { error = "" } }
        }
        .alert("Remove this card?", isPresented: $confirmRemove) {
            Button("Remove", role: .destructive) { model.remove(account.id) }
            Button("Cancel", role: .cancel) {}
        } message: { Text(legacyStatus ? "Your login and Claude status line stay in place." : "Your login stays on this Mac.") }
    }
}
