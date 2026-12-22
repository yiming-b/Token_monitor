import SwiftUI
import Combine

private final class UsagePanel: NSPanel {
    var hover: ((Bool) -> Void)?
    var refresh: (() -> Void)?
    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        if event.modifierFlags.intersection(.deviceIndependentFlagsMask) == .command && event.charactersIgnoringModifiers == "r" {
            refresh?()
            return true
        }
        return super.performKeyEquivalent(with: event)
    }
    override func mouseEntered(with event: NSEvent) { hover?(true) }
    override func mouseExited(with event: NSEvent) { hover?(false) }
    override func orderOut(_ sender: Any?) {
        super.orderOut(sender)
        hover?(false)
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
    private var hideBanner: Task<Void, Never>?
    private var dismissPanel: Task<Void, Never>?
    private var menusOpen = 0
    private var preferredCorner: NSPoint?
    private let positionKey = "TokenMonitor.panelTopLeft"
    private var positioning = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        let button = item.button!
        let icon = NSImage(size: NSSize(width: 20, height: 18), flipped: false) { _ in
            NSColor.black.set()
            let screen = NSBezierPath(roundedRect: NSRect(x: 1, y: 4, width: 18, height: 13), xRadius: 2, yRadius: 2)
            screen.lineWidth = 1.6
            screen.stroke()
            NSBezierPath(rect: NSRect(x: 9, y: 1, width: 2, height: 3)).fill()
            NSBezierPath(rect: NSRect(x: 5, y: 0, width: 10, height: 1.5)).fill()
            let coin = NSBezierPath(ovalIn: NSRect(x: 5.5, y: 6, width: 9, height: 9))
            coin.appendRect(NSRect(x: 7.5, y: 12, width: 5, height: 1.2))
            coin.appendRect(NSRect(x: 9.25, y: 8, width: 1.5, height: 4))
            coin.windingRule = .evenOdd
            coin.fill()
            return true
        }
        icon.isTemplate = true
        button.image = icon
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
        panel.refresh = { [weak self] in self?.refresh() }
        if !testing {
            host.addTrackingArea(NSTrackingArea(rect: .zero, options: [.inVisibleRect, .activeAlways, .mouseEnteredAndExited],
                                               owner: panel, userInfo: nil))
            panel.hover = { [weak self] inside in self?.pointer(inside) }
            NotificationCenter.default.publisher(for: NSMenu.didBeginTrackingNotification)
                .sink { [weak self] _ in
                    self?.menusOpen += 1
                    self?.dismissPanel?.cancel()
                }.store(in: &subscriptions)
            NotificationCenter.default.publisher(for: NSMenu.didEndTrackingNotification)
                .sink { [weak self] _ in
                    guard let self else { return }
                    self.menusOpen = max(0, self.menusOpen - 1)
                    if self.menusOpen == 0 { self.scheduleDismissal() }
                    if !self.panel.frame.contains(NSEvent.mouseLocation) { self.pointer(false) }
                }.store(in: &subscriptions)
        }
        if !testing, let point = UserDefaults.standard.string(forKey: positionKey) {
            preferredCorner = NSPointFromString(point)
        }
        NotificationCenter.default.publisher(for: .monitorDragged, object: panel)
            .sink { [weak self] _ in self?.rememberPosition() }.store(in: &subscriptions)
        NotificationCenter.default.publisher(for: NSWindow.didMoveNotification, object: panel)
            .sink { [weak self] _ in
                guard let self, !self.positioning, NSEvent.pressedMouseButtons & 1 != 0 else { return }
                self.rememberPosition()
            }.store(in: &subscriptions)
        // Measure after SwiftUI has applied the new card heights to the host.
        model.$bannerVisible.combineLatest(model.$listHeight, model.$warning, model.$maxListHeight)
            .map { _ in () }.merge(with: model.$prefs.map { _ in () }, model.$readings.map { _ in () })
            .debounce(for: .milliseconds(30), scheduler: RunLoop.main)
            .sink { [weak self] _ in
                if let self, self.panel.isVisible { self.layout() }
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
        }
    }

    func applicationDidResignActive(_ notification: Notification) {
        if !model.prefs.pinned && editor == nil { panel.orderOut(nil) }
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        show()
        return true
    }

    @objc private func click() {
        if NSApp.currentEvent?.type == .rightMouseUp || NSApp.currentEvent?.modifierFlags.contains(.control) == true {
            let menu = NSMenu()
            for (text, action) in [("Show Token Monitor", #selector(show)), ("Refresh now", #selector(refresh)), ("Reset panel position", #selector(resetPosition)), ("Quit Token Monitor", #selector(quit))] {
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
        let corner = NSPoint(x: panel.frame.minX, y: panel.frame.maxY + (model.controlsVisible ? 0 : (model.prefs.compact ? 34 : 48)))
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
        if let editor { editor.makeKeyAndOrderFront(nil); return }
        layout()
        panel.makeKeyAndOrderFront(nil)
        scheduleDismissal()
    }

    private func scheduleDismissal() {
        dismissPanel?.cancel()
        guard model.prefs.ninja == true, !model.prefs.pinned, panel.isVisible, menusOpen == 0 else { return }
        dismissPanel = Task { [weak self] in
            do { try await Task.sleep(nanoseconds: 3_000_000_000) } catch { return }
            guard let self, !Task.isCancelled, self.panel.isVisible, self.model.prefs.ninja == true,
                  !self.model.prefs.pinned, self.editor == nil, self.menusOpen == 0 else { return }
            if !self.testing && NSEvent.pressedMouseButtons != 0 {
                self.scheduleDismissal()
            } else {
                self.panel.orderOut(nil)
            }
        }
    }

    private func pointer(_ inside: Bool) {
        hideBanner?.cancel()
        if inside {
            if !model.bannerVisible { model.bannerVisible = true }
        } else {
            hideBanner = Task { [weak self] in
                try? await Task.sleep(nanoseconds: 220_000_000)
                guard let self, !Task.isCancelled, self.menusOpen == 0,
                      self.testing || !self.panel.isVisible || !self.panel.frame.contains(NSEvent.mouseLocation) else { return }
                self.model.bannerVisible = false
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
        var area = screen.visibleFrame
        var corner = NSPoint(x: floor(center - size.width/2), y: area.maxY - 5)
        if let saved = preferredCorner, let display = NSScreen.screens.first(where: {
            $0.frame.contains(NSPoint(x: saved.x + 8, y: saved.y - 8))
        }) {
            area = display.visibleFrame
            corner = saved
        }
        let maxHeight = min(600, max(160, area.height - 110 - (model.warning != nil ? 55 : 0)))
        if model.maxListHeight != maxHeight { model.maxListHeight = maxHeight }
        let x = max(area.minX, min(corner.x, area.maxX - size.width))
        // Leave room for the toolbar above the cards so hovering doesn't
        // move a pencil or drag target out from under the pointer.
        let inset: CGFloat = model.controlsVisible ? 0 : (model.prefs.compact ? 34 : 48)
        let footerSpace: CGFloat = model.controlsVisible ? 0 : (model.prefs.compact ? 32 : 42)
        let y = max(area.minY + footerSpace, min(corner.y, area.maxY) - inset - size.height)
        positioning = true
        defer { positioning = false }
        panel.setFrame(NSRect(x: x, y: y,
                              width: size.width, height: size.height), display: true)
        panel.level = model.prefs.pinned ? .floating : .normal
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
        window.center()
        editor = window
        panel.orderOut(nil)
        window.makeKeyAndOrderFront(nil)
    }

    private func edit(_ account: Account?) {
        guard let account else {
            if let editor {
                editor.orderOut(nil)
                self.editor = nil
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
        window.center()
        editor = window
        panel.orderOut(nil)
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
        try! await testClickRefresh()
        show()
        for (count, columns, rows) in [(1,1,1), (2,2,1), (3,3,1), (4,2,2), (5,3,2), (2,2,1)] {
            model.prefs.compact = true
            model.prefs.accounts = (0..<count).map { _ in Account() }
            try? await Task.sleep(nanoseconds: 200_000_000)
            print("Accounts \(count) panel \(panel.frame.size)")
            precondition(panel.isVisible && panel.frame.width == CGFloat(122 * columns + 22))
            precondition(panel.frame.height == CGFloat(122 * rows + 16))
        }
        let idle = panel.frame
        pointer(true)
        try? await Task.sleep(nanoseconds: 250_000_000)
        precondition(panel.frame.height == idle.height + 66 && abs(panel.frame.minY + 32 - idle.minY) < 1)
        print("PASS hover reveals both bars without shifting cards")
        let area = panel.screen!.visibleFrame
        let corner = NSPoint(x: area.minX + 60, y: area.maxY - 80)
        panel.setFrameTopLeftPoint(corner)
        NotificationCenter.default.post(name: .monitorDragged, object: panel)
        pointer(false)
        try? await Task.sleep(nanoseconds: 450_000_000)
        precondition(!model.bannerVisible)
        precondition(abs(panel.frame.minX - corner.x) < 1 && abs(panel.frame.maxY + 34 - corner.y) < 1)
        panel.orderOut(nil)
        show()
        precondition(abs(panel.frame.minX - corner.x) < 1)
        resetPosition()
        precondition(preferredCorner == nil)
        print("PASS moved panel survives reflow and reopening, reset position")
        model.prefs.compact = false
        model.bannerVisible = true
        let id = model.prefs.accounts[0].id
        model.readings[id] = Reading(windows: [Quota(minutes: 300, remaining: 60, reset: nil)],
                                     email: "a-long-email-address-for-a-multi-line-test-account@example.com",
                                     error: String(repeating: "A long message with troubleshooting instructions. ", count: 5))
        try? await Task.sleep(nanoseconds: 450_000_000)
        print("Wrapped list \(model.listHeight), host \(host.fittingSize), frame \(panel.frame.size)")
        precondition(model.listHeight > 348 && panel.frame.height >= min(model.listHeight, model.maxListHeight) + 89)
        print("PASS wrapped messages increase the height of the panel")
        model.editing = Account()
        try? await Task.sleep(nanoseconds: 300_000_000)
        precondition(editor?.isVisible == true && !panel.isVisible)
        model.editing = nil
        try? await Task.sleep(nanoseconds: 300_000_000)
        precondition(panel.isVisible)
        for tool in [UtilityPanel.settings, .feedback] {
            model.utility = tool
            try? await Task.sleep(nanoseconds: 300_000_000)
            precondition(editor?.isVisible == true && editor?.title == tool.rawValue)
            editor?.close()
            try? await Task.sleep(nanoseconds: 300_000_000)
            precondition(model.utility == nil && panel.isVisible)
        }
        print("PASS settings and feedback windows return to the widget")
        model.prefs.togglePin()
        model.prefs.toggleNinja()
        precondition(!model.prefs.pinned && model.prefs.ninja == true)
        try? await Task.sleep(nanoseconds: 1_200_000_000)
        panel.orderOut(nil)
        show()
        try? await Task.sleep(nanoseconds: 2_400_000_000)
        precondition(panel.isVisible)
        try? await Task.sleep(nanoseconds: 1_000_000_000)
        precondition(!panel.isVisible)
        show()
        model.prefs.togglePin()
        precondition(model.prefs.ninja == false && model.prefs.pinned)
        try? await Task.sleep(nanoseconds: 3_300_000_000)
        precondition(panel.isVisible)
        print("PASS three-second Ninja mode, reopening and pin override")
        panel.cancelOperation(nil)
        precondition(!panel.isVisible)
        print("PASS menu bar, silent launch, resizing, account editor and dismissal")
        exit(0)
    }
}
