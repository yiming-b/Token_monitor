import SwiftUI
import Combine

private final class UsagePanel: NSPanel {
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

    func applicationDidFinishLaunching(_ notification: Notification) {
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        let button = item.button!
        let icon = NSImage(systemSymbolName: "chart.bar.fill", accessibilityDescription: "Token Monitor")
        icon?.isTemplate = true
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
        panel.collectionBehavior = [.transient, .moveToActiveSpace, .fullScreenAuxiliary]
        panel.contentView = host
        model.$prefs.receive(on: RunLoop.main).sink { [weak self] _ in
            if let self, self.panel.isVisible { self.layout() }
        }.store(in: &subscriptions)
        model.$editing.receive(on: RunLoop.main).sink { [weak self] account in
            self?.edit(account)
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
            for (text, action) in [("Show Token Monitor", #selector(show)), ("Refresh now", #selector(refresh)), ("Quit Token Monitor", #selector(quit))] {
                menu.addItem(withTitle: text, action: action, keyEquivalent: "").target = self
            }
            if let button = item.button {
                menu.popUp(positioning: nil, at: NSPoint(x: 0, y: button.isFlipped ? button.bounds.height : 0), in: button)
            }
        } else if panel.isVisible && editor == nil {
            panel.orderOut(nil)
        } else { show() }
    }

    @objc private func refresh() { model.refresh(force: true) }
    @objc private func quit() { NSApp.terminate(nil) }
    @objc private func show() {
        NSApp.activate(ignoringOtherApps: true)
        if let editor { editor.makeKeyAndOrderFront(nil); return }
        layout()
        panel.makeKeyAndOrderFront(nil)
    }

    private func layout() {
        guard let button = item.button, let bar = button.window,
              let screen = bar.screen ?? NSScreen.main else { return }
        let area = screen.visibleFrame
        let center = bar.convertToScreen(button.convert(button.bounds, to: nil)).midX
        let size = host.fittingSize
        let x = max(area.minX + 6, min(center - size.width/2, area.maxX - size.width - 6))
        panel.setFrame(NSRect(x: floor(x), y: area.maxY - size.height - 5,
                              width: size.width, height: size.height), display: true)
        panel.level = model.prefs.pinned ? .floating : .normal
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
        window.styleMask = [.titled, .closable]
        window.title = "Token Monitor"
        window.isReleasedWhenClosed = false
        window.delegate = self
        window.center()
        editor = window
        panel.orderOut(nil)
        window.makeKeyAndOrderFront(nil)
    }

    func windowWillClose(_ notification: Notification) {
        if notification.object as? NSWindow === editor { model.editing = nil }
    }

    private func testPanel() async {
        try? await Task.sleep(nanoseconds: 350_000_000)
        precondition(!panel.isVisible && NSApp.activationPolicy() == .accessory && item.button?.image != nil)
        show()
        for (count, columns, rows) in [(1,1,1), (2,2,1), (3,3,1), (4,2,2), (5,3,2), (2,2,1)] {
            model.prefs.compact = true
            model.prefs.accounts = (0..<count).map { _ in Account() }
            try? await Task.sleep(nanoseconds: 200_000_000)
            print("Accounts \(count) panel \(panel.frame.size)")
            precondition(panel.isVisible && panel.frame.width == CGFloat(122 * columns + 22))
            precondition(panel.frame.height == CGFloat(122 * rows + 82))
        }
        model.editing = Account()
        try? await Task.sleep(nanoseconds: 300_000_000)
        precondition(editor?.isVisible == true && !panel.isVisible)
        model.editing = nil
        try? await Task.sleep(nanoseconds: 300_000_000)
        precondition(panel.isVisible)
        panel.cancelOperation(nil)
        precondition(!panel.isVisible)
        print("PASS menu bar, silent launch, resizing, account editor and dismissal")
        exit(0)
    }
}
