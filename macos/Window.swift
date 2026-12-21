import SwiftUI

private struct Backdrop: NSViewRepresentable {
    func makeNSView(context: Context) -> NSVisualEffectView {
        let view = NSVisualEffectView()
        view.blendingMode = .behindWindow
        view.material = .hudWindow
        view.state = .active
        return view
    }
    func updateNSView(_ view: NSVisualEffectView, context: Context) {}
}

private struct DragSurface: NSViewRepresentable {
    final class Surface: NSView {
        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
        override func mouseDown(with event: NSEvent) {
            guard let window else { return }
            let old = window.frame.origin
            window.performDrag(with: event)
            if window.frame.origin != old {
                NotificationCenter.default.post(name: .monitorDragged, object: window)
            }
        }
    }
    func makeNSView(context: Context) -> Surface { Surface() }
    func updateNSView(_ view: Surface, context: Context) {}
}

extension Notification.Name {
    static let monitorDragged = Notification.Name("TokenMonitorDragged")
}

struct Dashboard: View {
    // AppKit's borderless menu uses the native image size when it builds
    // its button, independently of the SwiftUI label's frame.
    private static let menuIcon: NSImage = {
        let icon = NSApp.applicationIconImage.copy() as! NSImage
        icon.size = NSSize(width: 24, height: 24)
        return icon
    }()
    @ObservedObject var model: Monitor
    @State private var showRate = false
    @State private var manual = false
    @State private var interval = "60"
    var compact: Bool { model.prefs.compact }
    var theme: Theme { model.prefs.theme }
    var columns: Int {
        let count = model.prefs.accounts.count
        return compact ? (count == 4 ? 2 : min(3, max(1, count))) : 1
    }
    var narrow: Bool { compact && columns < 3 }
    var tiny: Bool { compact && columns == 1 }
    var height: CGFloat {
        if !compact && model.listHeight > 0 { return min(model.maxListHeight, model.listHeight) }
        let count = model.prefs.accounts.count
        let n = (count + columns - 1) / columns
        return min(520, CGFloat(max(n, 1)) * (compact ? 122 : 166) + 16)
    }
    @State private var checking = false

    private func settings() {
        let seconds = model.prefs.seconds
        manual = seconds == 0
        interval = String(manual ? 60 : seconds)
        showRate = true
    }

    var banner: some View {
        HStack(spacing: tiny ? 5 : 10) {
            Menu {
                Button("Add account…") { model.editing = Account() }
                Menu("Theme") {
                    Picker("Theme", selection: $model.prefs.theme) {
                        ForEach(Theme.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                    }.pickerStyle(.inline)
                }
                Button("Settings…") { settings() }
                Divider()
                Button(checking ? "Checking for updates…" : "Check for updates…") {
                    checking = true
                    Task { await MacRelease.present(); checking = false }
                }.disabled(checking)
                Button("Send feedback…") { MacRelease.open(MacRelease.feedback) }
                Divider()
                Button("Quit Token Monitor") { NSApp.terminate(nil) }
            } label: {
                Image(nsImage: Self.menuIcon).frame(width: 26, height: 26)
            }
            .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
            .help("Token Monitor menu").accessibilityLabel("Token Monitor menu")
            HStack(spacing: 0) {
                if !narrow {
                    Text("Token Monitor").font(.system(size: 14, weight: .semibold))
                }
                Spacer(minLength: 0)
            }
            .frame(minWidth: 12, maxWidth: .infinity, maxHeight: .infinity)
            .overlay(DragSurface()).help("Drag to move Token Monitor")
            Button { model.prefs.compact.toggle() } label: {
                Image(systemName: compact ? "list.bullet" : "square.grid.2x2").frame(width: 22, height: 24)
            }.help(compact ? "Detailed view" : "Compact view")
            Button { model.prefs.pinned.toggle() } label: {
                Image(systemName: model.prefs.pinned ? "pin.fill" : "pin").frame(width: 22, height: 24)
            }.help(model.prefs.pinned ? "Unpin" : "Keep on top")
            Button { NSApp.keyWindow?.orderOut(nil) } label: { Image(systemName: "xmark").frame(width: 22, height: 24) }
                .help("Hide panel")
        }
        .buttonStyle(.plain).foregroundColor(theme[0]).font(.system(size: tiny ? 12 : 14, weight: .medium))
        .padding(.horizontal, tiny ? 6 : 12)
        .frame(height: compact ? 34 : 48)
    }
    var rateEditor: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Refresh settings").font(.headline)
            Picker("Refresh", selection: $manual) {
                Text("Manual").tag(true)
                Text("Automatic").tag(false)
            }.pickerStyle(.segmented).labelsHidden()
            HStack {
                TextField("Seconds", text: $interval).frame(width: 70)
                Text("seconds (1–3,600)")
            }.disabled(manual)
            HStack {
                Spacer()
                Button("Cancel") { showRate = false }
                Button("Save") {
                    model.prefs.seconds = manual ? 0 : Int(interval) ?? 60
                    showRate = false
                }.disabled(!manual && !(1...3600).contains(Int(interval) ?? 0)).keyboardShortcut(.defaultAction)
            }
        }.padding().frame(width: 250)
    }
    var footer: some View {
        let seconds = model.prefs.seconds
        let stamp = model.prefs.accounts.filter { $0.source == .claude }.compactMap { model.readings[$0.id]?.date }.min()
        return HStack(spacing: tiny ? 8 : 14) {
            if let stamp {
                Text((narrow ? "" : "Snapshot  ") + stamp.formatted(date: .omitted, time: tiny ? .shortened : .standard))
                    .font(.caption).foregroundStyle(.secondary).help("Oldest Claude snapshot · " + stamp.formatted())
            }
            Spacer()
            Button { model.refresh(force: true) } label: { Image(systemName: "arrow.clockwise") }
                .help("Refresh now").keyboardShortcut("r").disabled(model.busy.count == model.prefs.accounts.count)
            Button(action: settings) {
                HStack(spacing: 5) {
                    Image(systemName: "clock")
                    if !tiny { Text(seconds == 0 ? "Manual" : "Auto · " + (seconds % 60 == 0 ? "\(seconds/60)m" : "\(seconds)s")) }
                }
            }.help("Refresh settings").popover(isPresented: $showRate) { rateEditor }
        }.buttonStyle(.plain).padding(.horizontal, tiny ? 12 : 16).frame(height: compact ? 32 : 42)
    }
    var body: some View {
        VStack(spacing: 0) {
            if model.bannerVisible { banner }
            if model.prefs.accounts.isEmpty {
                VStack(spacing: 10) {
                    if !tiny { Text("Add your first account to see your usage.").font(.callout).foregroundStyle(.secondary) }
                    Button("Add account") { model.editing = Account() }.buttonStyle(.borderedProminent)
                }.frame(height: 96)
            } else {
                ScrollView {
                    LazyVGrid(columns: Array(repeating: GridItem(.fixed(compact ? 114 : 358), spacing: 8), count: columns), spacing: 8) {
                        ForEach(model.prefs.accounts) { account in Tile(model: model, account: account) }
                    }.padding(.vertical, 12).frame(maxWidth: .infinity)
                }.frame(height: height)
            }
            if let warning = model.warning { Text(warning).font(.caption).foregroundColor(.orange).padding(.horizontal) }
            footer
        }
        .frame(width: compact ? CGFloat(columns * 122 + 22) : 388).fixedSize(horizontal: true, vertical: true)
        .background {
            ZStack {
                Backdrop()
                theme[1].opacity(0.82)
                LinearGradient(colors: [.white.opacity(theme.dark ? 0.08 : 0.45), .clear, theme[4].opacity(0.13)],
                               startPoint: .topLeading, endPoint: .bottomTrailing)
            }
        }
        .clipShape(RoundedRectangle(cornerRadius: 26, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 26, style: .continuous).strokeBorder(.white.opacity(theme.dark ? 0.2 : 0.7)))
        .environment(\.colorScheme, theme.dark ? .dark : .light)
    }
}
