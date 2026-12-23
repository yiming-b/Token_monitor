import SwiftUI
import Combine

@MainActor func centerDialog(_ window: NSWindow) {
    guard let screen = NSScreen.screens.first(where: { $0.frame.contains(NSEvent.mouseLocation) }) ?? NSScreen.main else { return }
    let area = screen.visibleFrame
    window.setFrameOrigin(NSPoint(x: floor(area.midX - window.frame.width / 2),
                                  y: floor(area.midY - window.frame.height / 2)))
}

private final class UsagePanel: NSPanel {
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }
    var refresh: (() -> Void)?
    var onHide: (() -> Void)?
    override func orderOut(_ sender: Any?) {
        onHide?()
        super.orderOut(sender)
    }
    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        if event.modifierFlags.intersection(.deviceIndependentFlagsMask) == .command && event.charactersIgnoringModifiers == "r" {
            refresh?()
            return true
        }
        return super.performKeyEquivalent(with: event)
    }
    override var canBecomeKey: Bool { true }
    override func cancelOperation(_ sender: Any?) { orderOut(sender) }
}

@MainActor final class StatusController: NSObject, NSApplicationDelegate, NSWindowDelegate {
    private let testing = CommandLine.arguments.contains("--test-window")
    private lazy var model = Monitor(preview: testing)
    private lazy var host = NSHostingView(rootView: Dashboard(model: model))
    private let panel = UsagePanel(contentRect: .zero, styleMask: [.borderless], backing: .buffered, defer: false)
    private var editor: NSWindow?
    private var item: NSStatusItem!
    private var subscriptions = Set<AnyCancellable>()
    private var dismissPanel: Task<Void, Never>?
    private let ninjaEffect = NinjaEffect()
    private var menusOpen = 0
    private var preferredCorner: NSPoint?
    private let positionKey = "TokenMonitor.panelTopLeft"

    private func trayImage(dark: Bool) -> NSImage {
        let variant = dark ? "dark" : "light"
        let size = NSSize(width: 20, height: 20)
        let image = NSImage(size: size)
        // Template images lose the gold coin. The dark variant outlines the magnifier in white.
        image.isTemplate = false
        for pixels in [20, 40] {
            guard let url = Bundle.main.url(forResource: "tray-\(variant)-\(pixels)", withExtension: "png"),
                  let data = try? Data(contentsOf: url),
                  let rep = NSBitmapImageRep(data: data) else { continue }
            rep.size = size
            image.addRepresentation(rep)
        }
        return image
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        let button = item.button!
        let light = trayImage(dark: false), dark = trayImage(dark: true)
        button.publisher(for: \.effectiveAppearance, options: [.initial, .new])
            .sink { [weak button] appearance in
                button?.image = appearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua ? dark : light
            }.store(in: &subscriptions)
        button.toolTip = "Token Monitor"
        button.target = self
        button.action = #selector(click)
        button.sendAction(on: [.leftMouseUp, .rightMouseUp])
        panel.title = "Token Monitor"
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = true
        panel.isExcludedFromWindowsMenu = true
        panel.hidesOnDeactivate = false
        panel.isMovable = true
        panel.collectionBehavior = [.transient, .moveToActiveSpace, .fullScreenAuxiliary]
        panel.contentView = host
        panel.onHide = { [weak self] in self?.cancelDismissal() }
        panel.refresh = { [weak self] in self?.refresh() }
        if !testing {
            NotificationCenter.default.publisher(for: NSMenu.didBeginTrackingNotification)
                .sink { [weak self] _ in
                    self?.menusOpen += 1
                    self?.cancelDismissal()
                }.store(in: &subscriptions)
            NotificationCenter.default.publisher(for: NSMenu.didEndTrackingNotification)
                .sink { [weak self] _ in
                    guard let self else { return }
                    self.menusOpen = max(0, self.menusOpen - 1)
                    if self.menusOpen == 0 { self.scheduleDismissal() }
                }.store(in: &subscriptions)
        }
        if !testing, let point = UserDefaults.standard.string(forKey: positionKey) {
            preferredCorner = NSPointFromString(point)
        }
        NotificationCenter.default.publisher(for: .monitorDragged, object: panel)
            .sink { [weak self] _ in self?.rememberPosition() }.store(in: &subscriptions)
        model.$listHeight.combineLatest(model.$warning, model.$maxListHeight)
            .map { _ in () }.merge(with: model.$prefs.map { _ in () }, model.$readings.map { _ in () })
            .debounce(for: .milliseconds(30), scheduler: RunLoop.main)
            .sink { [weak self] _ in
                if let self, self.panel.isVisible { self.layout() }
            }.store(in: &subscriptions)
        model.$prefs.map { $0.staysOnTop }.removeDuplicates()
            .sink { [weak self] floating in
                self?.panel.level = floating ? .floating : .normal
                self?.editor?.level = floating ? .floating : .normal
            }.store(in: &subscriptions)
        model.$prefs.map { $0.ninja == true && !$0.pinned }.removeDuplicates().dropFirst()
            .receive(on: RunLoop.main).sink { [weak self] _ in self?.scheduleDismissal() }
            .store(in: &subscriptions)
        model.$editing.receive(on: RunLoop.main).sink { [weak self] account in
            self?.edit(account)
        }.store(in: &subscriptions)
        model.$utility.dropFirst().receive(on: RunLoop.main).sink { [weak self] tool in
            self?.openUtility(tool)
        }.store(in: &subscriptions)
        if testing {
            Task { await testPanel() }
        } else {
            model.refresh(force: true)
            model.checkUpdates(startup: true)
        }
    }

    func applicationDidResignActive(_ notification: Notification) {
        if !model.prefs.staysOnTop && editor == nil { panel.orderOut(nil) }
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        show()
        return true
    }

    @objc private func click() {
        if NSApp.currentEvent?.type == .rightMouseUp || NSApp.currentEvent?.modifierFlags.contains(.control) == true {
            let menu = NSMenu()
            for (text, action) in [("Show Token Monitor", #selector(show)), ("Reset location", #selector(resetPosition)), ("Quit Token Monitor", #selector(quit))] {
                menu.addItem(withTitle: text, action: action, keyEquivalent: "").target = self
            }
            if let button = item.button {
                menu.popUp(positioning: nil, at: NSPoint(x: 0, y: button.isFlipped ? button.bounds.height : 0), in: button)
            }
        } else { primaryClick() }
    }

    private func primaryClick() {
        if panel.isVisible && editor == nil { panel.orderOut(nil) }
        else { show() }
        if model.prefs.ninja == true || model.prefs.seconds > 0 { refresh() }
    }

    @objc private func refresh() { model.refresh(force: true) }
    private func rememberPosition() {
        let corner = NSPoint(x: panel.frame.minX, y: panel.frame.maxY)
        preferredCorner = corner
        if !testing { UserDefaults.standard.set(NSStringFromPoint(corner), forKey: positionKey) }
    }
    @objc private func resetPosition() {
        preferredCorner = nil
        if !testing { UserDefaults.standard.removeObject(forKey: positionKey) }
        show()
    }
    @objc private func quit() { NSApp.terminate(nil) }
    @objc private func show() {
        NSApp.activate(ignoringOtherApps: true)
        layout()
        if let editor { editor.makeKeyAndOrderFront(nil); return }
        panel.makeKeyAndOrderFront(nil)
        scheduleDismissal()
    }

    private func cancelDismissal() {
        dismissPanel?.cancel()
        dismissPanel = nil
        ninjaEffect.stop()
    }

    private func scheduleDismissal() {
        cancelDismissal()
        guard model.prefs.ninja == true, !model.prefs.pinned, panel.isVisible, menusOpen == 0, editor == nil else { return }
        let style = model.prefs.ninjaStyle ?? NinjaStyle()
        ninjaEffect.play(panel: panel, style: style)
        dismissPanel = Task { [weak self] in
            do { try await Task.sleep(nanoseconds: 3_000_000_000) } catch { return }
            guard let self, !Task.isCancelled, self.panel.isVisible, self.model.prefs.ninja == true,
                  !self.model.prefs.pinned, self.editor == nil, self.menusOpen == 0 else { return }
            if !self.testing && self.panel.isKeyWindow && NSEvent.pressedMouseButtons != 0 {
                self.scheduleDismissal()
            } else {
                self.panel.orderOut(nil)
                self.ninjaEffect.play(panel: self.panel, style: style, smoke: true)
            }
        }
    }

    private func layout() {
        guard let button = item.button, let bar = button.window,
              let screen = bar.screen ?? NSScreen.main else { return }
        // A lazy scroll view may not lay out offscreen cards. Size the short
        // detailed list directly. Four minimum-height cards already need scrolling.
        if !model.prefs.compact {
            let accounts = model.prefs.accounts
            var height: CGFloat = 16
            if accounts.count > 3 {
                height = 600
            } else {
                for account in accounts {
                    let tile = Tile(model: model, account: account).fixedSize()
                    height += ceil(NSHostingView(rootView: tile).fittingSize.height) + 8
                }
            }
            if model.listHeight != height { model.listHeight = height }
        }
        let center = bar.convertToScreen(button.convert(button.bounds, to: nil)).midX
        host.invalidateIntrinsicContentSize()
        host.layoutSubtreeIfNeeded()
        let size = host.fittingSize
        // Only the automatic position follows the menu bar. A saved top-left
        // point may intentionally be outside every display's visible frame.
        let area = screen.visibleFrame
        let maxHeight = min(600, max(160, area.height - 66 - (model.warning != nil ? 55 : 0)))
        if model.maxListHeight != maxHeight { model.maxListHeight = maxHeight }
        let x = max(area.minX, min(floor(center - size.width/2), area.maxX - size.width))
        let corner = preferredCorner ?? NSPoint(x: x, y: area.maxY - 5)
        panel.setFrame(NSRect(x: corner.x, y: corner.y - size.height, width: size.width, height: size.height), display: true)
    }

    private func openUtility(_ tool: UtilityPanel?) {
        guard let tool else { edit(nil); return }
        let view = tool == .settings ? AnyView(WidgetSettings(model: model)) : AnyView(FeedbackPanel(model: model))
        let host = NSHostingController(rootView: view)
        let window = NSWindow(contentViewController: host)
        window.styleMask = [.titled, .closable]
        window.setContentSize(host.view.fittingSize)
        window.title = tool.rawValue
        window.isReleasedWhenClosed = false
        window.delegate = self
        centerDialog(window)
        cancelDismissal()
        editor = window
        window.level = panel.level
        panel.ignoresMouseEvents = true
        window.makeKeyAndOrderFront(nil)
    }

    private func edit(_ account: Account?) {
        guard let account else {
            if let editor {
                editor.orderOut(nil)
                self.editor = nil
                panel.ignoresMouseEvents = false
                show()
            }
            return
        }
        let window = NSWindow(contentViewController: NSHostingController(rootView: Editor(model: model, original: account)))
        window.styleMask = [.titled, .closable, .resizable]
        window.contentMinSize = NSSize(width: 420, height: 330)
        window.setContentSize(NSSize(width: 440, height: min(520, (panel.screen?.visibleFrame.height ?? 700) - 64)))
        window.title = "Token Monitor"
        window.isReleasedWhenClosed = false
        window.delegate = self
        centerDialog(window)
        cancelDismissal()
        editor = window
        window.level = panel.level
        panel.ignoresMouseEvents = true
        window.makeKeyAndOrderFront(nil)
    }

    func windowWillClose(_ notification: Notification) {
        guard notification.object as? NSWindow === editor else { return }
        if model.utility != nil { model.utility = nil } else { model.editing = nil }
    }

    private func testClickRefresh() async throws {
        let file = fm.temporaryDirectory.appendingPathComponent(UUID().uuidString + ".json")
        defer { try? fm.removeItem(at: file) }
        let account = Account(source: .file, path: file.path)
        model.prefs.accounts = [account]
        for (ninja, seconds, used, expected) in [(false, 3600, 17, 83), (true, 0, 29, 71),
                                                (true, 3600, 38, 62), (false, 0, 51, 62)] {
            model.prefs.ninja = ninja
            model.prefs.seconds = seconds
            try JSONSerialization.data(withJSONObject: ["five_hour": ["used_percentage": used]]).write(to: file)
            let wasVisible = panel.isVisible
            primaryClick()
            precondition(panel.isVisible != wasVisible)
            precondition(model.busy.contains(account.id) == (ninja || seconds > 0))
            for _ in 0..<100 where !model.busy.isEmpty { try await Task.sleep(nanoseconds: 20_000_000) }
            precondition(model.readings[account.id]?.windows.first?.remaining == Double(expected))
            if panel.isVisible { panel.orderOut(nil) }
        }
        model.prefs.seconds = 3600
        show()
        primaryClick()
        precondition(!panel.isVisible && model.busy.contains(account.id))
        model.forget(account.id)
        model.prefs = Preferences()
        print("PASS menu bar clicks refresh all mode combinations except manual without Ninja")
    }

    private func testPanel() async {
        setbuf(stdout, nil)
        try? await Task.sleep(nanoseconds: 350_000_000)
        precondition(!panel.isVisible && NSApp.activationPolicy() == .accessory && item.button?.image != nil)
        for dark in [true, false] {
            let image = trayImage(dark: dark)
            precondition(!image.isTemplate && image.representations.map(\.pixelsWide).sorted() == [20, 40])
        }
        print("PASS color menu bar icons for both appearances and display scales")
        try! await testClickRefresh()
        show()
        for (count, columns, rows) in [(1,1,1), (2,2,1), (3,3,1), (4,2,2), (5,3,2), (2,2,1)] {
            model.prefs.compact = true
            model.prefs.accounts = (0..<count).map { _ in Account() }
            try? await Task.sleep(nanoseconds: 200_000_000)
            print("Accounts \(count) panel \(panel.frame.size)")
            precondition(panel.isVisible && panel.frame.width == max(252, CGFloat(122 * columns + 22)))
            precondition(panel.frame.height == CGFloat(122 * rows + 48))
        }
        print("PASS persistent toolbar and no footer")
        let area = panel.screen!.visibleFrame
        let corner = NSPoint(x: area.minX - 100, y: area.maxY - 80)
        panel.setFrameTopLeftPoint(corner)
        NotificationCenter.default.post(name: .monitorDragged, object: panel)
        model.prefs.compact = false
        try? await Task.sleep(nanoseconds: 450_000_000)
        precondition(abs(panel.frame.minX - corner.x) < 1 && abs(panel.frame.maxY - corner.y) < 1)
        panel.orderOut(nil)
        show()
        precondition(abs(panel.frame.minX - corner.x) < 1)
        resetPosition()
        precondition(preferredCorner == nil)
        print("PASS moved panel survives reflow and reopening, reset position")
        model.prefs.compact = false
        let id = model.prefs.accounts[0].id
        model.readings[id] = Reading(windows: [Quota(minutes: 300, remaining: 60, reset: nil)],
                                     email: "a-long-email-address-for-a-multi-line-test-account@example.com",
                                     error: String(repeating: "A long message with troubleshooting instructions. ", count: 5))
        try? await Task.sleep(nanoseconds: 450_000_000)
        print("Wrapped list \(model.listHeight), host \(host.fittingSize), frame \(panel.frame.size)")
        precondition(model.listHeight > 348 && panel.frame.height >= min(model.listHeight, model.maxListHeight) + 37)
        print("PASS wrapped messages increase the height of the panel")
        model.editing = Account()
        try? await Task.sleep(nanoseconds: 300_000_000)
        precondition(editor?.isVisible == true && panel.isVisible)
        model.editing = nil
        try? await Task.sleep(nanoseconds: 300_000_000)
        precondition(panel.isVisible)
        for tool in [UtilityPanel.settings, .feedback] {
            model.utility = tool
            try? await Task.sleep(nanoseconds: 300_000_000)
            precondition(editor?.isVisible == true && editor?.title == tool.rawValue && panel.isVisible)
            if let frame = editor?.frame, let area = editor?.screen?.visibleFrame {
                precondition(abs(frame.midX - area.midX) < 2 && abs(frame.midY - area.midY) < 2)
            }
            if tool == .settings {
                var draft = model.prefs
                draft.theme = .midnight
                draft.transparency = 40
                draft.meterColors = .berry
                draft.twelveHour = true
                model.appearancePreview = draft
                precondition(model.appearance.theme == .midnight && model.prefs.theme == .light)
            }
            editor?.close()
            try? await Task.sleep(nanoseconds: 300_000_000)
            precondition(model.utility == nil && panel.isVisible && model.appearancePreview == nil)
        }
        print("PASS settings and feedback windows return to the widget")
        model.prefs.cycleWindowMode()
        precondition(!model.prefs.pinned && model.prefs.ninja == true)
        try? await Task.sleep(nanoseconds: 1_200_000_000)
        if !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion { precondition(ninjaEffect.visible) }
        panel.orderOut(nil)
        precondition(!ninjaEffect.visible)
        model.prefs.ninjaStyle = NinjaStyle(enabled: false)
        show()
        let resigned = Notification(name: NSApplication.didResignActiveNotification)
        applicationDidResignActive(resigned)
        try? await Task.sleep(nanoseconds: 2_400_000_000)
        precondition(!ninjaEffect.visible)
        precondition(panel.isVisible && panel.level == .floating)
        try? await Task.sleep(nanoseconds: 1_000_000_000)
        precondition(!panel.isVisible)
        precondition(!ninjaEffect.visible)
        model.prefs.ninjaStyle = NinjaStyle(outfit: .plum, scarf: .mint)
        show()
        try? await Task.sleep(nanoseconds: 3_250_000_000)
        precondition(!panel.isVisible)
        if !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion { precondition(ninjaEffect.visible) }
        try? await Task.sleep(nanoseconds: 650_000_000)
        precondition(!ninjaEffect.visible)
        print("PASS optional Ninja animation and smoke cleanup")
        show()
        model.prefs.cycleWindowMode()
        precondition(model.prefs.ninja == false && model.prefs.pinned)
        applicationDidResignActive(resigned)
        try? await Task.sleep(nanoseconds: 3_300_000_000)
        precondition(panel.isVisible && panel.level == .floating)
        model.prefs.cycleWindowMode()
        precondition(panel.level == .normal)
        applicationDidResignActive(resigned)
        precondition(!panel.isVisible)
        print("PASS only Normal hides on focus loss, Ninja floats until timeout")
        show()
        print("PASS three-second Ninja mode, reopening and pin override")
        panel.cancelOperation(nil)
        precondition(!panel.isVisible)
        print("PASS menu bar, silent launch, resizing, account editor and dismissal")
        exit(0)
    }
}
