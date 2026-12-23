import AppKit

// Each outfit and scarf is a separate synchronized layer of the same animation.
struct NinjaStyle: Codable, Equatable {
    enum Outfit: String, CaseIterable, Codable {
        case navy = "Navy", jade = "Jade", plum = "Plum", crimson = "Crimson", slate = "Slate"
    }
    enum Scarf: String, CaseIterable, Codable {
        case gold = "Gold", coral = "Coral", mint = "Mint", sky = "Sky", lilac = "Lilac"
    }
    var enabled = true
    var outfit = Outfit.navy
    var scarf = Scarf.gold
}

@MainActor enum NinjaArt {
    static func sheet(_ name: String) -> CGImage? {
        NSImage(named: NSImage.Name("ninja-" + name))?.cgImage(forProposedRect: nil, context: nil, hints: nil)
    }

    // Crop before drawing so adjacent frames don't bleed into a scaled sprite.
    static func frame(_ sheets: [CGImage], columns: Int, index: Int) -> NSImage {
        let first = sheets[0]
        let w = first.width / columns, h = first.height / columns
        let rect = CGRect(x: index % columns * w, y: index / columns * h, width: w, height: h)
        let image = NSImage(size: NSSize(width: w, height: h))
        image.lockFocus()
        for sheet in sheets {
            if let part = sheet.cropping(to: rect) {
                NSGraphicsContext.current?.cgContext.draw(part, in: CGRect(origin: .zero, size: image.size))
            }
        }
        image.unlockFocus()
        return image
    }

    static func preview(_ style: NinjaStyle) -> NSImage {
        guard let outfit = sheet(style.outfit.rawValue), let scarf = sheet(style.scarf.rawValue) else { return NSImage() }
        return frame([outfit, scarf], columns: 6, index: 12)
    }
}

// An independent non-activating surface can finish the smoke after the panel
// has hidden. It never intercepts clicks or changes the dashboard's frame.
@MainActor final class NinjaEffect {
    private let overlay = NSPanel(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel],
                                  backing: .buffered, defer: true)
    private let image = NSImageView()
    private var animation: Task<Void, Never>?
    var visible: Bool { overlay.isVisible }

    init() {
        overlay.isOpaque = false
        overlay.backgroundColor = .clear
        overlay.hasShadow = false
        overlay.hidesOnDeactivate = false
        overlay.level = .floating
        overlay.ignoresMouseEvents = true
        overlay.isExcludedFromWindowsMenu = true
        overlay.collectionBehavior = [.transient, .moveToActiveSpace, .fullScreenAuxiliary, .ignoresCycle]
        overlay.contentView = image
        image.imageScaling = .scaleAxesIndependently
    }

    func stop() {
        animation?.cancel()
        animation = nil
        overlay.orderOut(nil)
        image.image = nil
    }

    func play(panel: NSPanel, style: NinjaStyle, smoke: Bool = false) {
        stop()
        guard style.enabled, !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion else { return }
        let names = smoke ? ["smoke"] : [style.outfit.rawValue, style.scarf.rawValue]
        let sheets = names.compactMap { NinjaArt.sheet($0) }
        guard sheets.count == names.count else { return }
        let target = panel.frame
        let columns = smoke ? 4 : 6
        let start = ProcessInfo.processInfo.systemUptime
        animation = Task { [weak self, weak panel] in
            while !Task.isCancelled {
                guard let self, let panel else { return }
                let elapsed = ProcessInfo.processInfo.systemUptime - start
                let index = Int(elapsed * (smoke ? 25 : 12))
                if index >= columns * columns || (!smoke && !panel.isVisible) {
                    self.stop()
                    return
                }
                let rect: NSRect
                if smoke {
                    let w = min(target.width, 328)
                    rect = NSRect(x: target.midX - w/2, y: target.midY - w*5/12, width: w, height: w*5/6)
                } else {
                    let area = panel.screen?.visibleFrame ?? panel.frame
                    let above = area.maxY - panel.frame.maxY
                    let below = panel.frame.minY - area.minY
                    let jump = 12 * sin(.pi * min(1, elapsed / 0.6))
                    let y = above >= 82 || above >= below
                        ? panel.frame.maxY - 8 + jump
                        : panel.frame.minY - 64 - jump
                    rect = NSRect(x: panel.frame.midX - 50, y: y, width: 90, height: 70)
                }
                self.image.image = NinjaArt.frame(sheets, columns: columns, index: index)
                self.overlay.setFrame(rect, display: true)
                if !self.overlay.isVisible { self.overlay.orderFrontRegardless() }
                self.overlay.alphaValue = smoke ? min(1, max(0, (0.64 - elapsed) * 4)) : 1
                do { try await Task.sleep(nanoseconds: smoke ? 36_000_000 : 75_000_000) }
                catch { return }
            }
        }
    }
}
