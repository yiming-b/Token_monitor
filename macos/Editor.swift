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
        DispatchQueue.global(qos: .userInitiated).async {
            let result = Result {
                try fm.createDirectory(at: selected.location, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
                let command = try Command(selected)
                if selected.source == .claude { _ = try command.identity() }
                else { try command.signInCodex() }
            }
            DispatchQueue.main.async {
                working = false
                switch result {
                case .success: signedIn = true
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
                .lineLimit(2).truncationMode(.middle).font(.caption).foregroundStyle(.secondary)
        } else {
            if isNew {
                Picker("Account", selection: $existing) {
                    Text("Use this Mac’s login").tag(true)
                    Text("New login").tag(false)
                }.pickerStyle(.segmented).labelsHidden().onChange(of: existing) { _ in
                    account.path = ""
                    signedIn = false
                    checkingClaude = false
                    error = ""
                }
            }
            if existing && isNew {
                Text("Uses the account already signed in to \(account.source.tool) on this Mac.")
                    .font(.callout).foregroundStyle(.secondary)
            } else {
                if isNew { Text("Your browser will open. Sign in, then return here to save. Your other logins stay separate.").font(.callout) }
                if checkingClaude && !signedIn {
                    Text("Finish signing in through Terminal and your browser, then check the login here.").font(.callout)
                    Button("Restart sign-in") { checkingClaude = false; signIn() }
                }
                Button(working ? "Signing in…" : signedIn ? "Signed in ✓" : checkingClaude ? "Check login" : "Sign in with \(account.source == .codex ? "ChatGPT" : "Claude")") { signIn() }
                    .disabled(signedIn || working)
            }
            if account.source == .claude && canSave {
                Divider()
                Text("Claude usage updates when Claude Code sends a status line. Connect once and run /usage in Claude Code.")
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

    var body: some View {
        VStack(alignment: .leading, spacing: 13) {
            Text(isNew ? "Add account" : "Edit account").font(.title2.bold())
            if isNew {
                Picker("Provider", selection: $account.source) {
                    ForEach(Source.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                }.onChange(of: account.source) { source in
                    account.path = ""
                    account.id = UUID()
                    existing = !duplicate || source.isFile
                    connected = false
                    signedIn = false
                    checkingClaude = false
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
            if !error.isEmpty { Text(error).foregroundStyle(.orange).font(.callout) }
            HStack {
                if !isNew { Button("Remove…", role: .destructive) { confirmRemove = true } }
                Spacer()
                Button("Cancel") { model.editing = nil }.keyboardShortcut(.cancelAction)
                Button(isNew ? "Add account" : "Save changes") {
                    account.name = account.name.trimmingCharacters(in: .whitespacesAndNewlines)
                    account.tier = account.tier.trimmingCharacters(in: .whitespacesAndNewlines)
                    model.update(account)
                }.disabled(!canSave).keyboardShortcut(.defaultAction)
            }
        }.padding(22).frame(width: 390).background(Color(nsColor: .windowBackgroundColor))
        .disabled(working).interactiveDismissDisabled(working)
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
