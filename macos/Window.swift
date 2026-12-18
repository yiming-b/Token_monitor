import SwiftUI

struct WindowSettings: NSViewRepresentable {
    let pinned: Bool
    func makeNSView(context: Context) -> NSView { NSView() }
    func updateNSView(_ view: NSView, context: Context) {
        DispatchQueue.main.async {
            view.window?.level = pinned ? .floating : .normal
            view.window?.isMovableByWindowBackground = true
            view.window?.standardWindowButton(.zoomButton)?.isEnabled = false
        }
    }
}

struct Dashboard: View {
    @ObservedObject var model: Monitor
    @State private var showRate = false
    @State private var manual = false
    @State private var interval = "60"
    var compact: Bool { model.prefs.compact }
    var theme: Theme { model.prefs.theme }
    var height: CGFloat {
        let count = model.prefs.accounts.count
        let n = compact ? (count+2)/3 : count
        return min(520, CGFloat(max(n, 1)) * (compact ? 122 : 166) + 16)
    }
    var banner: some View {
        HStack(spacing: 13) {
            Text("Token Monitor").font(.system(size: 14, weight: .semibold))
            Spacer(minLength: 0)
            Button { model.editing = Account() } label: {
                Label("Add", systemImage: "plus").font(.system(size: 12, weight: .semibold))
                    .padding(.horizontal, 9).padding(.vertical, 4).background(Color.mint, in: RoundedRectangle(cornerRadius: 6))
                    .foregroundColor(theme[0])
            }.help("Add account")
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
        }
        .buttonStyle(.plain).foregroundColor(.white)
        .padding(.leading, 78).padding(.trailing, 15)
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
        return HStack(spacing: 14) {
            if let stamp {
                Text("Snapshot  " + stamp.formatted(date: .omitted, time: .standard))
                    .font(.caption).foregroundStyle(.secondary).help("Oldest Claude snapshot · " + stamp.formatted())
            }
            Spacer()
            Button { model.refresh(force: true) } label: { Image(systemName: "arrow.clockwise") }
                .help("Refresh now").keyboardShortcut("r").disabled(!model.busy.isEmpty)
            Button {
                manual = seconds == 0
                interval = String(manual ? 60 : seconds)
                showRate = true
            } label: {
                Label(seconds == 0 ? "Manual" : "Auto · " + (seconds % 60 == 0 ? "\(seconds/60)m" : "\(seconds)s"), systemImage: "clock")
            }.help("Refresh settings").popover(isPresented: $showRate) { rateEditor }
        }.buttonStyle(.plain).padding(.horizontal, 18).frame(height: 38).padding(.bottom, 4)
    }
    var body: some View {
        VStack(spacing: 0) {
            banner
            if model.prefs.accounts.isEmpty {
                Button("Add your first account") { model.editing = Account() }.frame(height: 112)
            } else {
                ScrollView {
                    LazyVGrid(columns: Array(repeating: GridItem(.fixed(compact ? 114 : 358), spacing: 8), count: compact ? 3 : 1), spacing: 8) {
                        ForEach(model.prefs.accounts) { account in Tile(model: model, account: account) }
                    }.padding(.vertical, 12).frame(maxWidth: .infinity)
                }.frame(height: height).scrollIndicators(.hidden)
            }
            if let warning = model.warning { Text(warning).font(.caption).foregroundColor(.orange).padding(.horizontal) }
            footer
        }
        .frame(width: 388).fixedSize(horizontal: true, vertical: true)
        .background(theme[1]).background(WindowSettings(pinned: model.prefs.pinned))
        .sheet(item: $model.editing) { account in Editor(model: model, original: account) }
        .environment(\.colorScheme, theme.dark ? .dark : .light)
        .ignoresSafeArea(.container, edges: .top)
    }
}

class AppDelegate: NSObject, NSApplicationDelegate {
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { true }
}

struct MonitorApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) var delegate
    @StateObject private var model = Monitor(preview: CommandLine.arguments.contains("--test-window"))
    var body: some Scene {
        Window("Token Monitor", id: "monitor") {
            Dashboard(model: model).onAppear {
                if CommandLine.arguments.contains("--test-window") {
                    model.prefs.accounts = [Account(), Account(source: .claude), Account()]
                    DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
                        guard let window = NSApp.windows.first(where: { $0.isVisible && $0.title == "Token Monitor" })
                        else { exit(2) }
                        let height = window.frame.height
                        model.prefs.compact = true
                        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
                            print("Mac window heights \(height) and \(window.frame.height)")
                            exit(window.frame.height < height && window.frame.height >= 200 ? 0 : 3)
                        }
                    }
                } else { model.refresh(force: true) }
            }
        }.windowStyle(.hiddenTitleBar).windowResizability(.contentSize)
    }
}
