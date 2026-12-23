import SwiftUI

// Match the Windows toolbar's 16-unit box and line weight, independent of font metrics.
struct ToolbarGlyph: View {
    enum Symbol { case refresh, manual, auto, grid, list, normal, ninja, pin }
    let symbol: Symbol
    init(_ symbol: Symbol) { self.symbol = symbol }

    // The native borderless Menu needs an image label. A custom SwiftUI
    // shape can collapse to an empty menu when its indicator is hidden.
    static let moreImage: NSImage = {
        let image = NSImage(size: NSSize(width: 16, height: 16), flipped: false) { _ in
            NSColor.black.setFill()
            for x: CGFloat in [2, 8, 14] {
                NSBezierPath(ovalIn: NSRect(x: x - 1.35, y: 6.65, width: 2.7, height: 2.7)).fill()
            }
            return true
        }
        image.isTemplate = true
        return image
    }()

    private var drawing: Path {
        var p = Path()
        func circle(_ x: CGFloat, _ y: CGFloat, _ r: CGFloat) {
            p.addEllipse(in: CGRect(x: x - r, y: y - r, width: 2*r, height: 2*r))
        }
        func box(_ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat, _ r: CGFloat) {
            p.addRoundedRect(in: CGRect(x: x, y: y, width: w, height: h),
                             cornerSize: CGSize(width: r, height: r))
        }
        func line(_ points: (CGFloat, CGFloat)...) {
            p.addLines(points.map { CGPoint(x: $0.0, y: $0.1) })
        }
        switch symbol {
        case .refresh:
            p.move(to: CGPoint(x: 14.5, y: 5.5))
            p.addCurve(to: CGPoint(x: 8, y: 1.5), control1: CGPoint(x: 13.45, y: 3),
                       control2: CGPoint(x: 10.95, y: 1.5))
            p.addArc(center: CGPoint(x: 8, y: 8), radius: 6.5, startAngle: .degrees(-90),
                     endAngle: .degrees(-353), clockwise: true)
            line((14.5, 1.5), (14.5, 5.5), (10.5, 5.5))
        case .manual:
            for x: CGFloat in [1.5, 8, 14.5] { line((x, 1.5), (x, 14.5)) }
            line((1.5, 8), (14.5, 8))
        case .auto:
            circle(8, 8, 6.5)
            line((8, 4), (8, 8), (11, 9.75))
        case .grid:
            for x: CGFloat in [1.5, 9.5] {
                for y: CGFloat in [1.5, 9.5] { box(x, y, 5, 5, 1) }
            }
        case .list:
            for y: CGFloat in [2.5, 8, 13.5] {
                circle(2, y, 0.45)
                line((5.5, y), (14.5, y))
            }
        case .normal:
            box(1.5, 2.5, 13, 11, 1.5)
        case .ninja:
            circle(8, 8, 6.5)
            box(2, 6, 12, 4.5, 2.25)
            circle(6, 8.25, 0.18)
            circle(10, 8.25, 0.18)
        case .pin:
            line((9, 1.5), (14.5, 7), (12.5, 7), (9.5, 10), (9.5, 13), (3, 6.5), (6, 6.5), (9, 3.5))
            p.closeSubpath()
            line((6.25, 9.75), (1.5, 14.5))
        }
        return p
    }

    var body: some View {
        drawing.stroke(style: StrokeStyle(lineWidth: 1.4, lineCap: .round, lineJoin: .round))
            .frame(width: 16, height: 16)
            .frame(width: 24, height: 24, alignment: .center)
            .contentShape(Rectangle())
    }
}
