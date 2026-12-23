import SwiftUI
import Combine

enum Theme: String, Codable, CaseIterable {
    case light = "Light", midnight = "Midnight", forest = "Forest", plum = "Plum"
    var dark: Bool { self != .light }
    var secondaryText: Color { dark ? Color.white.opacity(0.80) : Color(red: 0.32, green: 0.38, blue: 0.46) }
    var palette: [Int] {
        switch self {
        case .light: return [0x253044, 0xe3e9f1, 0xffffff, 0x4b907f, 0x7889b7]
        case .midnight: return [0xe6edf7, 0x1b2331, 0x414c60, 0x87bfaf, 0x9baed5]
        case .forest: return [0xe4efea, 0x20312f, 0x465c55, 0x90c1a0, 0x87b1bd]
        case .plum: return [0xf4eaf1, 0x352b39, 0x655269, 0xd0a0b8, 0xb6a8d4]
        }
    }
    subscript(i: Int) -> Color {
        let h = palette[i]
        return Color(red: Double(h >> 16)/255, green: Double(h >> 8 & 255)/255, blue: Double(h & 255)/255)
    }
}
struct Preferences: Codable {
    var accounts: [Account] = []
    var theme = Theme.light
    var compact = false
    var pinned = false
    var ninja: Bool?
    var staysOnTop: Bool { pinned || ninja == true }
    var ninjaStyle: NinjaStyle?
    // Keep the existing flags so saved Ninja and pin choices survive upgrades.
    mutating func cycleWindowMode() {
        if ninja == true { ninja = false; pinned = true }
        else if pinned { pinned = false; ninja = false }
        else { ninja = true }
    }
    var checkOnStartup: Bool?
    var twelveHour: Bool?
    var autoSeconds: Int?
    var interval: Int { seconds > 0 ? seconds : autoSeconds ?? 60 }
    mutating func toggleRefresh() {
        if seconds > 0 { autoSeconds = seconds; seconds = 0 }
        else { seconds = interval }
    }
    func time(_ date: Date?) -> String {
        guard let date else { return "—" }
        let clock = DateFormatter()
        clock.locale = Locale(identifier: "en_US_POSIX")
        clock.dateFormat = twelveHour == true ? "hh:mm a" : "HH:mm"
        return clock.string(from: date)
    }
    var seconds = 0 // manual until the user chooses an automatic interval
    // Optional for preferences written before 0.11.
    var meterColors: MeterColors?
    var transparency: Int?
    var backgroundOpacity: Double { 1 - Double(min(60, max(0, transparency ?? 15))) / 100 }
}

@MainActor final class Monitor: ObservableObject {
    @Published var prefs = Preferences() { didSet { save() } }
    @Published var readings = [UUID: Reading]()
    @Published var now = Date()
    @Published var editing: Account?
    // Appearance drafts affect the dashboard only. Saving or closing the
    // settings window ends the preview without writing intermediate values.
    @Published var appearancePreview: Preferences?
    var appearance: Preferences { appearancePreview ?? prefs }
    @Published var utility: UtilityPanel? {
        didSet { if utility != .settings { appearancePreview = nil } }
    }
    @Published var lastRefresh: Date?
    @Published var checkingUpdates = false
    func checkUpdates(startup: Bool = false) {
        guard !checkingUpdates, !startup || prefs.checkOnStartup != false else { return }
        checkingUpdates = true
        Task {
            await MacRelease.present(startup: startup)
            checkingUpdates = false
        }
    }
    @Published var warning: String?
    @Published var listHeight: CGFloat = 0
    @Published var maxListHeight: CGFloat = 600
    @Published var busy = Set<UUID>()
    private var pendingRefresh = Set<UUID>()
    private var providers = [UUID: Provider]()
    private var last = Date.distantPast
    private var timer: AnyCancellable?
    private let file = storage.appendingPathComponent("settings.json")
    private var writable = false

    init(preview: Bool = false) {
        if preview { return }
        do {
            try fm.createDirectory(at: storage, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
            if fm.fileExists(atPath: file.path) {
                prefs = try JSONDecoder().decode(Preferences.self, from: Data(contentsOf: file))
            }
            writable = true
        } catch { warning = "Unable to read settings. Your original file will be preserved." }
        timer = Timer.publish(every: 1, on: .main, in: .common).autoconnect().sink { [weak self] time in
            guard let self else { return }
            self.now = time
            if self.prefs.seconds > 0 && time.timeIntervalSince(self.last) >= Double(self.prefs.seconds) - 0.05 {
                self.refresh()
            }
        }
    }
    func save() {
        guard writable else { return }
        do { try JSONEncoder().encode(prefs).write(to: file, options: .atomic) }
        catch { warning = "Could not save settings." }
    }
    func refresh(force: Bool = false, only: UUID? = nil) {
        if only == nil { last = Date() }
        for account in prefs.accounts where only == nil || only == account.id {
            let id = account.id
            if busy.contains(id) {
                // Coalesce clicks during an existing read into one fresh check.
                if force { pendingRefresh.insert(id) }
                continue
            }
            let provider = providers[id] ?? Provider()
            providers[id] = provider
            busy.insert(id)
            provider.queue.async {
                if account.source == .claude, let saved = try? Provider.snapshot(account.snapshot), !saved.windows.isEmpty {
                    DispatchQueue.main.async { [weak self] in
                        guard let self, self.providers[id] === provider, self.readings[id] == nil else { return }
                        self.readings[id] = saved
                    }
                }
                let result = Result { try provider.read(account, force: force) }
                DispatchQueue.main.async { [weak self] in
                    guard let self, self.providers[id] === provider else { return }
                    self.busy.remove(id)
                    switch result {
                    case .success(let data):
                        self.readings[id] = data
                        self.lastRefresh = Date()
                    case .failure(let error):
                        var old = self.readings[id] ?? Reading()
                        old.error = error.localizedDescription
                        self.readings[id] = old
                    }
                    if self.pendingRefresh.remove(id) != nil { self.refresh(force: true, only: id) }
                }
            }
        }
    }
    func forget(_ id: UUID) {
        providers[id] = nil
        readings[id] = nil
        busy.remove(id)
        pendingRefresh.remove(id)
    }
    func update(_ a: Account, verified: Object? = nil) {
        forget(a.id)
        if let index = prefs.accounts.firstIndex(where: { $0.id == a.id }) { prefs.accounts[index] = a }
        else { prefs.accounts.append(a) }
        editing = nil
        providers[a.id] = Provider(verified: verified)
        refresh(force: verified == nil, only: a.id)
    }
    func remove(_ id: UUID) {
        forget(id)
        prefs.accounts.removeAll { $0.id == id }
        editing = nil
    }
    func reorder(_ text: String, over id: UUID) -> Bool {
        guard let from = prefs.accounts.firstIndex(where: { $0.id.uuidString == text }),
              let to = prefs.accounts.firstIndex(where: { $0.id == id }), from != to else { return false }
        prefs.accounts.move(fromOffsets: IndexSet(integer: from), toOffset: to > from ? to+1 : to)
        return true
    }
    func name(_ a: Account) -> String {
        if !a.name.isEmpty { return a.name }
        if let email = readings[a.id]?.email, !email.isEmpty { return email }
        let number = prefs.accounts.filter { $0.source == a.source }.firstIndex(of: a) ?? 0
        return a.source.rawValue.components(separatedBy: " · ")[0] + "_\(number+1)"
    }
}

struct Avatar: View {
    let account: Account
    var size: CGFloat = 30
    var picture: NSImage? {
        if let photo = account.photo { return NSImage(data: photo) }
        let file = [Source.codex:"openai", .claude:"claude-color", .gemini:"gemini-color"][account.source]
        guard let file, let url = Bundle.main.url(forResource: file, withExtension: "png") else { return nil }
        return NSImage(contentsOf: url)
    }
    var body: some View {
        Group {
            if let picture { Image(nsImage: picture).resizable().scaledToFit().padding(account.photo == nil ? 3 : 0) }
            else { Image(systemName: "doc.text").foregroundColor(.indigo) }
        }.frame(width: size, height: size).background(.white).clipShape(RoundedRectangle(cornerRadius: size/4))
    }
}

struct Tile: View {
    @ObservedObject var model: Monitor
    let account: Account
    @State private var hover = false
    var compact: Bool { model.prefs.compact }
    var theme: Theme { model.appearance.theme }
    var reading: Reading { model.readings[account.id] ?? Reading() }
    var tier: String {
        account.tier.isEmpty ? reading.tier.replacingOccurrences(of: "_", with: " ").capitalized : account.tier
    }
    var summary: String { account.source.rawValue + (tier.isEmpty ? "" : " · " + tier) }
    var info: String {
        var lines = [model.name(account), summary]
        for q in reading.windows {
            let percent = q.value(model.now).map { "\(Int($0.rounded()))% left" } ?? "Window ended · refresh to check"
            lines.append(q.label(false) + " · " + percent + (q.reset.map { " · " + $0.formatted() } ?? ""))
        }
        if let error = reading.error { lines.append(error) }
        if let date = reading.date { lines.append(date.formatted()) }
        return lines.joined(separator: "\n")
    }
    func meter(_ q: Quota, index: Int) -> some View {
        let value = q.value(model.now)
        let color = (value ?? 100) <= 10 ? Color(red: 0.79, green: 0.44, blue: 0.42) :
            (value ?? 100) <= 25 ? Color(red: 0.76, green: 0.56, blue: 0.32) :
            (model.appearance.meterColors ?? .automatic).color(theme, weekly: q.minutes >= 10080)
        return VStack(spacing: compact ? 3 : 6) {
            HStack(alignment: .firstTextBaseline, spacing: 2) {
                Text(q.label(compact)).font(.system(size: compact ? 11 : 13, weight: .medium)).foregroundStyle(theme.secondaryText)
                Spacer(minLength: 1)
                Text(value.map { "\(Int($0.rounded()))%" } ?? "—").font(.system(size: compact ? 14 : 20, weight: .semibold, design: .rounded)).monospacedDigit()
            }.lineLimit(1).minimumScaleFactor(0.75)
            GeometryReader { geo in
                Capsule().fill(Color.secondary.opacity(0.13)).overlay(alignment: .leading) {
                    Capsule().fill(color.gradient).frame(width: geo.size.width * CGFloat((value ?? 0)/100))
                }
            }.frame(height: compact ? 4 : 7)
            if !compact { Text(q.resetText(model.now)).font(.caption).foregroundStyle(theme.secondaryText).frame(maxWidth: .infinity, alignment: .leading) }
        }
    }
    var body: some View {
        VStack(alignment: .leading, spacing: compact ? 7 : 10) {
            HStack(spacing: 6) {
                Avatar(account: account, size: compact ? 30 : 36)
                if compact {
                    Spacer(minLength: 0)
                    Text(tier).font(.caption).foregroundStyle(theme.secondaryText).lineLimit(2).minimumScaleFactor(0.8)
                        .multilineTextAlignment(.trailing).opacity(hover ? 0 : 1)
                } else {
                    VStack(alignment: .leading, spacing: 2) {
                        Text(model.name(account)).font(.headline).fixedSize(horizontal: false, vertical: true)
                        Text(summary).font(.caption).foregroundStyle(theme.secondaryText).fixedSize(horizontal: false, vertical: true)
                    }.padding(.trailing, 20)
                    Spacer(minLength: 0)
                }
            }.overlay(alignment: .trailing) {
                Button { model.editing = account } label: { Image(systemName: "pencil").frame(width: 22, height: 24) }
                    .buttonStyle(.plain).opacity(hover ? 1 : 0).accessibilityLabel("Edit account")
            }
            if reading.windows.isEmpty {
                Text(model.busy.contains(account.id) ? "Checking…" : "No reading").font(.callout).foregroundStyle(.secondary)
            } else {
                let layout = compact ? AnyLayout(VStackLayout(spacing: 6)) : AnyLayout(HStackLayout(spacing: 18))
                layout {
                    ForEach(Array(reading.windows.prefix(2).indices), id: \.self) { i in meter(reading.windows[i], index: i) }
                }
            }
            if !compact, let error = reading.error {
                Text(error).font(.caption).foregroundColor(.orange).fixedSize(horizontal: false, vertical: true).textSelection(.enabled)
            }
        }
        .padding(compact ? 10 : 14)
        .frame(width: compact ? (model.prefs.accounts.count == 1 ? 222 : 114) : 358, height: compact ? 114 : nil)
        .frame(minHeight: compact ? 114 : 158)
        .foregroundStyle(theme[0])
        .background {
            let shape = RoundedRectangle(cornerRadius: compact ? 19 : 22, style: .continuous)
            let opacity = model.appearance.backgroundOpacity
            shape.fill(LinearGradient(colors: [theme[2].opacity(opacity), theme[2].opacity(opacity * 0.62)],
                                      startPoint: .topLeading, endPoint: .bottomTrailing))
                .overlay(shape.strokeBorder(reading.error == nil ? Color.white.opacity(theme.dark ? 0.18 : 0.85) : .orange.opacity(0.65)))
                .shadow(color: .black.opacity(0.055), radius: 5, y: 2)
        }
        .contentShape(Rectangle()).onHover { hover = $0 }
        .onTapGesture(count: 2) { model.editing = account }
        .help(info).accessibilityLabel(info)
        .draggable(account.id.uuidString)
        .dropDestination(for: String.self) { items, _ in model.reorder(items.first ?? "", over: account.id) }
    }
}
