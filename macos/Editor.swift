import SwiftUI
import UniformTypeIdentifiers

struct Editor: View {
    @ObservedObject var model: Monitor
    @State var account: Account
    @State private var working = false
    @State private var error = ""
    @State private var connected = false
    @State private var confirmRemove = false
    @State private var confirmConnect = false
    @State private var signedIn = false
    @State private var checkingClaude = false
    @State private var browserURL: URL?
    @State private var pending: Progress?
    @State private var verified: Object?
    @State private var existing = true
    let isNew: Bool
    init(model: Monitor, original: Account) {
        self.model = model
        self.isNew = !model.prefs.accounts.contains(where: { $0.id == original.id })
        self._account = State(initialValue: original)
        self._existing = State(initialValue: !isNew || !model.prefs.accounts.contains { $0.matches(original) })
    }

    var duplicate: Bool { model.prefs.accounts.contains { $0.id != account.id && $0.matches(account) } }
    var canSave: Bool { !duplicate && (account.source.isFile ? !account.path.isEmpty : existing || signedIn) }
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
        if isNew && !existing {
            account.path = storage.appendingPathComponent("Profiles/\(account.id.uuidString)").path
        }
        let selected = account
        error = ""
        if selected.source == .claude && !checkingClaude {
            attempt {
                try fm.createDirectory(at: selected.location, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
                try Command(selected).openClaude(selected, login: true)
                checkingClaude = true
            }
            return
        }
        working = true
        let progress = Progress(totalUnitCount: 1)
        pending = progress
        DispatchQueue.global(qos: .userInitiated).async {
            let result = Result<Object?, Error> {
                try fm.createDirectory(at: selected.location, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
                let command = try Command(selected)
                if selected.source == .claude { return try command.identity() }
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
                case .success(let identity): verified = identity; signedIn = true; error = ""
                case .failure(let failure): error = failure.localizedDescription
                }
            }
        }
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
        } else {
            if isNew {
                Picker("Account", selection: $existing) {
                    Text("Use this Mac’s login").tag(true)
                    Text("New login").tag(false)
                }.pickerStyle(.segmented).labelsHidden().disabled(working).onChange(of: existing) { _ in
                    account.path = ""
                    signedIn = false
                    checkingClaude = false
                    verified = nil
                    error = ""
                }
            }
            if existing && isNew {
                Text("Uses the account already signed in to \(account.source.tool) on this Mac.")
                    .font(.callout).foregroundStyle(.secondary)
            } else {
                if isNew && !working && !signedIn { Text("Sign in through your browser, then return here to save. Your other logins stay separate.").font(.callout) }
                if checkingClaude && !signedIn {
                    Text("Finish signing in through Terminal and your browser, then check the login here.").font(.callout)
                    Button("Restart sign-in") { checkingClaude = false; signIn() }.disabled(working)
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
                    Label("Signed in. Save to start tracking.", systemImage: "checkmark.circle.fill").foregroundStyle(.green)
                } else {
                    Button(checkingClaude ? "Check login" : "Sign in with \(account.source == .codex ? "ChatGPT" : "Claude")") { signIn() }
                }
            }
            if account.source == .claude && canSave {
                Divider()
                Text("Saving starts a usage check. You can also connect Claude’s status line for updates while you work.")
                    .font(.callout)
                HStack {
                    Button(connected ? "Connected ✓" : "Connect tracking…") { confirmConnect = true }
                        .disabled(connected)
                    Button("Open Claude Code") { attempt { try Command(account).openClaude(account) } }
                }
                if !isNew {
                    Button("Disconnect tracking") {
                        attempt { try Claude.configure(account, enable: false); connected = false; error = "Tracking disconnected." }
                    }
                }
            }
        }
        if duplicate && (existing || signedIn || account.source.isFile) {
            Text("Already listed. Choose another account.").foregroundStyle(.orange)
        }
    }

    var selectedStatus: String { account.source == .codex ? "Starting ChatGPT sign-in…" : "Checking Claude login…" }
    var fields: some View {
        VStack(alignment: .leading, spacing: 14) {
            if isNew {
                Picker("Provider", selection: $account.source) {
                    ForEach(Source.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                }.disabled(working).onChange(of: account.source) { source in
                    account.path = ""
                    account.id = UUID()
                    existing = !duplicate || source.isFile
                    connected = false
                    signedIn = false
                    checkingClaude = false
                    verified = nil
                    error = ""
                }
            } else { Text(account.source.rawValue).foregroundStyle(.secondary) }
            connection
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
        .alert("Connect Claude usage tracking?", isPresented: $confirmConnect) {
            Button("Connect") { attempt { try Claude.configure(account, enable: true); connected = true } }
            Button("Cancel", role: .cancel) {}
        } message: {
            Text("Adds a status line in \(account.location.path)/settings.json. Backs up existing settings and keeps custom status lines. This change takes effect immediately.")
        }
        .alert("Remove this card?", isPresented: $confirmRemove) {
            Button("Remove", role: .destructive) { model.remove(account.id) }
            Button("Cancel", role: .cancel) {}
        } message: { Text("Your login and any Claude status line stay in place.") }
    }
}
