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
        private var offset = NSPoint.zero
        override func mouseDown(with event: NSEvent) {
            guard let window else { return }
            offset = NSPoint(x: NSEvent.mouseLocation.x - window.frame.minX,
                             y: NSEvent.mouseLocation.y - window.frame.maxY)
        }
        override func mouseDragged(with event: NSEvent) {
            guard let window else { return }
            window.setFrameTopLeftPoint(NSPoint(x: NSEvent.mouseLocation.x - offset.x,
                                               y: NSEvent.mouseLocation.y - offset.y))
            NotificationCenter.default.post(name: .monitorDragged, object: window)
        }
    }
    func makeNSView(context: Context) -> Surface { Surface() }
    func updateNSView(_ view: Surface, context: Context) {}
}

extension Notification.Name {
    static let monitorDragged = Notification.Name("TokenMonitorDragged")
}

private struct RefreshSwitch: NSViewRepresentable {
    @ObservedObject var model: Monitor
    private static let gearshift: NSImage = {
        let image = NSImage(size: NSSize(width: 16, height: 16), flipped: false) { _ in
            let path = NSBezierPath()
            path.lineWidth = 1.9
            path.lineCapStyle = .round
            for x: CGFloat in [2, 8, 14] {
                path.move(to: NSPoint(x: x, y: 2))
                path.line(to: NSPoint(x: x, y: 14))
            }
            path.move(to: NSPoint(x: 2, y: 8))
            path.line(to: NSPoint(x: 14, y: 8))
            NSColor.black.setStroke()
            path.stroke()
            return true
        }
        image.isTemplate = true
        return image
    }()

    final class Switch: NSButton {
        var settings: (() -> Void)?
        var toggle: (() -> Void)?
        @objc func clicked() { toggle?() }
        override func rightMouseDown(with event: NSEvent) { if isEnabled { settings?() } }
        override func mouseDown(with event: NSEvent) {
            if event.modifierFlags.contains(.control) { rightMouseDown(with: event) }
            else { super.mouseDown(with: event) }
        }
    }
    func makeNSView(context: Context) -> Switch {
        let button = Switch(frame: .zero)
        button.title = ""
        button.isBordered = false
        button.imagePosition = .imageOnly
        button.target = button
        button.action = #selector(Switch.clicked)
        button.toggle = { [weak model] in model?.prefs.toggleRefresh() }
        button.settings = { [weak model] in model?.utility = .settings }
        return button
    }
    func updateNSView(_ button: Switch, context: Context) {
        let auto = model.prefs.seconds > 0
        let tip = auto ? "Auto · Switch to manual" : "Manual · Switch to auto"
        button.toolTip = tip + ". Right-click for Settings."
        button.setAccessibilityLabel(tip)
        button.image = auto ? NSImage(systemSymbolName: "clock", accessibilityDescription: tip) : Self.gearshift
        button.contentTintColor = NSColor(model.appearance.theme[0])
        button.isEnabled = context.environment.isEnabled
    }
}

private struct NinjaMask: View {
    let theme: Theme
    var body: some View {
        ZStack {
            Circle()
            Capsule().fill(theme[1]).frame(width: 13, height: 5)
            HStack(spacing: 4) {
                Circle().frame(width: 2, height: 2)
                Circle().frame(width: 2, height: 2)
            }
        }.frame(width: 17, height: 17)
    }
}

struct Dashboard: View {
    @ObservedObject var model: Monitor
    var compact: Bool { model.prefs.compact }
    var theme: Theme { model.appearance.theme }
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
    var modeHint: String {
        if model.prefs.ninja == true { return "Ninja · Click to pin" }
        if model.prefs.pinned { return "Pinned · Click for normal mode" }
        return "Normal · Click for Ninja mode (3 seconds)"
    }
    var banner: some View {
        HStack(spacing: narrow ? 1 : 7) {
            Menu {
                Button("Add account") { model.editing = Account() }
                Button("Settings") { model.utility = .settings }
                Divider()
                Button(model.checkingUpdates ? "Checking for updates" : "Check for updates") {
                    model.checkUpdates()
                }.disabled(model.checkingUpdates)
                Button("Send feedback") { model.utility = .feedback }
                Divider()
                Button("Quit Token Monitor") { NSApp.terminate(nil) }
            } label: {
                Image(systemName: "ellipsis").frame(width: 22, height: 24)
            }
            .menuStyle(.borderlessButton).menuIndicator(.hidden).fixedSize()
            .help("More").accessibilityLabel("More")
            HStack(spacing: 4) {
                Text("Last refresh").foregroundColor(theme.secondaryText)
                Text(model.appearance.time(model.lastRefresh)).monospacedDigit().fontWeight(.semibold)
                Spacer(minLength: 0)
            }
            .font(.system(size: narrow ? 11 : 12)).lineLimit(1).minimumScaleFactor(0.85)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .overlay(DragSurface()).help("Drag to move Token Monitor")
            if model.prefs.seconds == 0 {
                Button { model.refresh(force: true) } label: {
                    Image(systemName: "arrow.clockwise").frame(width: 22, height: 24)
                }.help("Refresh now (⌘R)").accessibilityLabel("Refresh now")
            }
            RefreshSwitch(model: model).frame(width: 22, height: 24)
            Button { model.prefs.compact.toggle() } label: {
                Image(systemName: compact ? "list.bullet" : "square.grid.2x2").frame(width: 22, height: 24)
            }.help(compact ? "Detailed view" : "Compact view")
            Button { model.prefs.cycleWindowMode() } label: {
                Group {
                    if model.prefs.ninja == true { NinjaMask(theme: theme) }
                    else { Image(systemName: model.prefs.pinned ? "pin.fill" : "rectangle") }
                }.frame(width: 22, height: 24)
            }.help(modeHint).accessibilityLabel(modeHint)
        }
        .buttonStyle(.plain).foregroundColor(theme[0]).font(.system(size: narrow ? 12 : 14, weight: .medium))
        .padding(.horizontal, narrow ? 9 : 14)
        .padding(.top, 4)
        .frame(height: compact ? 32 : 38)
    }
    var body: some View {
        VStack(spacing: 0) {
            banner
            if model.prefs.accounts.isEmpty {
                VStack(spacing: 10) {
                    if !tiny { Text("Add your first account to see your usage.").font(.callout).foregroundStyle(.secondary) }
                    Button("Add account") { model.editing = Account() }.buttonStyle(.borderedProminent)
                }.frame(height: 96)
            } else {
                ScrollView {
                    LazyVGrid(columns: Array(repeating: GridItem(.fixed(compact ? (tiny ? 222 : 114) : 358), spacing: 8), count: columns), spacing: 8) {
                        ForEach(model.prefs.accounts) { account in Tile(model: model, account: account) }
                    }.padding(.vertical, 12).frame(maxWidth: .infinity)
                }.frame(height: height)
            }
            if let warning = model.warning { Text(warning).font(.caption).foregroundColor(.orange).padding(.horizontal) }
        }
        .frame(width: compact ? max(252, CGFloat(columns * 122 + 22)) : 388).fixedSize(horizontal: true, vertical: true)
        .disabled(model.editing != nil || model.utility != nil)
        .background {
            ZStack {
                Backdrop()
                theme[1].opacity(model.appearance.backgroundOpacity)
                LinearGradient(colors: [.white.opacity(theme.dark ? 0.08 : 0.45), .clear, theme[4].opacity(0.13)],
                               startPoint: .topLeading, endPoint: .bottomTrailing)
            }
        }
        .clipShape(RoundedRectangle(cornerRadius: 26, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 26, style: .continuous).strokeBorder(.white.opacity(theme.dark ? 0.2 : 0.7)))
        .environment(\.colorScheme, theme.dark ? .dark : .light)
    }
}
