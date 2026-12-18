import SwiftUI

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

private struct ListHeight: PreferenceKey {
    static var defaultValue: CGFloat = 0
    static func reduce(value: inout CGFloat, nextValue: () -> CGFloat) { value = nextValue() }
}

struct Dashboard: View {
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
    var banner: some View {
        HStack(spacing: tiny ? 4 : 11) {
            HStack(spacing: 8) {
                if !narrow {
                    Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 25, height: 25)
                    Text("Token Monitor").font(.system(size: 14, weight: .semibold))
                } else {
                    Image(systemName: "ellipsis").font(.system(size: 12, weight: .bold)).foregroundColor(.white.opacity(0.78))
                }
                if !tiny { Spacer(minLength: 0) }
            }
            .frame(minWidth: 18, maxWidth: .infinity, maxHeight: .infinity)
            .overlay(DragSurface()).help("Drag to move Token Monitor")
            Button { model.editing = Account() } label: {
                HStack(spacing: 5) {
                    Image(systemName: "plus")
                    if !tiny { Text("Add") }
                }.font(.system(size: 12, weight: .semibold))
                    .padding(.horizontal, tiny ? 6 : 9).padding(.vertical, 4).background(Color.mint, in: RoundedRectangle(cornerRadius: 6))
                    .foregroundColor(theme[0])
            }.help("Add account").accessibilityLabel("Add account")
            Button { model.prefs.compact.toggle() } label: {
                Image(systemName: compact ? "list.bullet" : "square.grid.2x2")
            }.help(compact ? "Detailed view" : "Compact view")
            Menu {
                Picker("Theme", selection: $model.prefs.theme) {
                    ForEach(Theme.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                }.pickerStyle(.inline)
            } label: { Image(systemName: "paintpalette") }
                .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize().help("Window theme")
                .environment(\.colorScheme, .dark)
            Button { model.prefs.pinned.toggle() } label: {
                Image(systemName: model.prefs.pinned ? "pin.fill" : "pin")
            }.help(model.prefs.pinned ? "Unpin" : "Keep on top")
            Button { NSApp.keyWindow?.orderOut(nil) } label: { Image(systemName: "xmark") }
                .help("Hide panel")
        }
        .buttonStyle(.plain).foregroundColor(.white).font(.system(size: tiny ? 12 : 14))
        .padding(.horizontal, tiny ? 6 : 15)
        .frame(height: compact ? 34 : 48).background(theme[0])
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
            Button {
                manual = seconds == 0
                interval = String(manual ? 60 : seconds)
                showRate = true
            } label: {
                HStack(spacing: 5) {
                    Image(systemName: "clock")
                    if !tiny { Text(seconds == 0 ? "Manual" : "Auto · " + (seconds % 60 == 0 ? "\(seconds/60)m" : "\(seconds)s")) }
                }
            }.help("Refresh settings").popover(isPresented: $showRate) { rateEditor }
        }.buttonStyle(.plain).padding(.horizontal, tiny ? 12 : 16).frame(height: compact ? 32 : 42)
    }
    var body: some View {
        VStack(spacing: 0) {
            banner
            if model.prefs.accounts.isEmpty {
                Button("Add account") { model.editing = Account() }.frame(height: 80)
            } else {
                ScrollView {
                    LazyVGrid(columns: Array(repeating: GridItem(.fixed(compact ? 114 : 358), spacing: 8), count: columns), spacing: 8) {
                        ForEach(model.prefs.accounts) { account in Tile(model: model, account: account) }
                    }.padding(.vertical, 12).frame(maxWidth: .infinity)
                    .background(GeometryReader { geo in
                        Color.clear.preference(key: ListHeight.self, value: compact ? 0 : ceil(geo.size.height))
                    })
                }.frame(height: height)
                .onPreferenceChange(ListHeight.self) { value in
                    if model.listHeight != value { model.listHeight = value }
                }
            }
            if let warning = model.warning { Text(warning).font(.caption).foregroundColor(.orange).padding(.horizontal) }
            footer
            if model.feedback {
                VStack(spacing: 2) {
                    Text("If you have any suggestion or advice, please email")
                    Text(verbatim: "yiming.bian1217@gmail.com").lineLimit(1).minimumScaleFactor(0.75)
                }
                .font(.caption).foregroundStyle(.secondary).multilineTextAlignment(.center)
                .padding(.horizontal, 8).padding(.bottom, 10)
            }
        }
        .frame(width: compact ? CGFloat(columns * 122 + 22) : 388).fixedSize(horizontal: true, vertical: true)
        .background(theme[1]).clipShape(RoundedRectangle(cornerRadius: 13))
        .environment(\.colorScheme, theme.dark ? .dark : .light)
    }
}
