import AppKit

// Mirrors ToolbarButton.DrawIcon and GetIconColor in ZedSnap.cs.
// The 24-unit outlines are adapted from Tabler Icons (see THIRD_PARTY_NOTICES.md).
enum Glyph {
    case tool(Tool)
    case pin, scroll, preview, undo, ocr, save, forward, cancel, done, settings, grip

    var color: NSColor {
        let rgb: Int
        switch self {
        case .tool(.select): rgb = 0x1681FF
        case .tool(.rectangle), .preview: rgb = 0x2F80ED
        case .tool(.round), .tool(.circle), .tool(.oval): rgb = 0x00A6A6
        case .tool(.arrow): rgb = 0xF59E0B
        case .tool(.pen): rgb = 0xE94B77
        case .tool(.mosaic): rgb = 0x7C5CFC
        case .tool(.text): rgb = 0x2563EB
        case .tool(.step): rgb = 0xD946EF
        case .tool(.watermark): rgb = 0x0891B2
        case .scroll: rgb = 0x10A07D
        case .undo, .grip, .settings: rgb = 0x64748B
        case .save: rgb = 0x0EA5E9
        case .cancel: rgb = 0xFF4D2D
        case .done: rgb = 0x00B42A
        case .pin, .ocr, .forward: rgb = 0x111827
        }
        return NSColor(
            srgbRed: CGFloat(rgb >> 16) / 255, green: CGFloat(rgb >> 8 & 255) / 255,
            blue: CGFloat(rgb & 255) / 255, alpha: 1)
    }

    // AppKit draws the same geometry at the display's backing scale.
    func image(size: CGFloat = 24, tint: NSColor? = nil) -> NSImage {
        NSImage(size: NSSize(width: size, height: size), flipped: true) { bounds in
            guard let c = NSGraphicsContext.current?.cgContext else { return false }
            c.saveGState()
            defer { c.restoreGState() }
            c.scaleBy(x: bounds.width / 24, y: bounds.height / 24)
            c.setLineWidth(2)
            c.setLineCap(.round)
            c.setLineJoin(.round)
            let ink = (tint ?? color).cgColor
            c.setStrokeColor(ink)
            c.setFillColor(ink)
            func line(_ xy: CGFloat...) {
                c.move(to: CGPoint(x: xy[0], y: xy[1]))
                for i in stride(from: 2, to: xy.count, by: 2) {
                    c.addLine(to: CGPoint(x: xy[i], y: xy[i + 1]))
                }
            }
            switch self {
            case .grip:
                for x in [8, 13] {
                    for y in [4, 11, 18] { c.fillEllipse(in: CGRect(x: x, y: y, width: 3, height: 3)) }
                }
            case .tool(.select):
                line(3, 8, 15, 8, 16, 9, 16, 21)
                line(8, 3, 8, 15, 9, 16, 21, 16)
            case .tool(.rectangle):
                c.addPath(
                    CGPath(
                        roundedRect: CGRect(x: 4, y: 4, width: 16, height: 16), cornerWidth: 2,
                        cornerHeight: 2, transform: nil))
            case .tool(.round):
                c.addPath(
                    CGPath(
                        roundedRect: CGRect(x: 3, y: 5, width: 18, height: 14), cornerWidth: 5,
                        cornerHeight: 5, transform: nil))
            case .tool(.circle): c.addEllipse(in: CGRect(x: 3, y: 3, width: 18, height: 18))
            case .tool(.oval): c.addEllipse(in: CGRect(x: 2, y: 5, width: 20, height: 14))
            case .tool(.arrow):
                line(7, 17, 17, 7)
                line(8, 7, 17, 7, 17, 16)
            case .tool(.pen):
                line(4, 20, 8, 19, 19, 8, 16, 5, 5, 16, 4, 20)
                line(14, 7, 17, 10)
            case .tool(.text):
                line(5, 5, 19, 5)
                line(12, 5, 12, 19)
                line(9, 19, 15, 19)
            case .tool(.mosaic):
                line(5, 9, 9, 5)
                line(5, 15, 15, 5)
                line(9, 19, 19, 9)
                line(15, 19, 19, 15)
            case .tool(.step):
                c.addEllipse(in: CGRect(x: 3, y: 3, width: 18, height: 18))
                line(10, 10, 12, 8, 12, 16)
                line(10, 16, 14, 16)
            case .tool(.watermark):
                c.rotate(by: -12 * .pi / 180)
                line(4, 7, 7, 18, 12, 11, 17, 18, 20, 7)
                line(5, 21, 19, 21)
            case .settings:
                line(4, 7, 8, 7)
                line(14, 7, 20, 7)
                line(4, 17, 11, 17)
                line(17, 17, 20, 17)
                for (x, y) in [(8, 4), (11, 14)] { c.addEllipse(in: CGRect(x: x, y: y, width: 6, height: 6)) }
            case .undo:
                line(9, 14, 5, 10, 9, 6)
                line(5, 10, 16, 10)
                c.addArc(
                    center: CGPoint(x: 16, y: 14), radius: 4, startAngle: -.pi / 2, endAngle: .pi / 2,
                    clockwise: false)
            case .preview:
                line(10, 5, 4, 5, 4, 20, 19, 20, 19, 14)
                line(14, 3, 21, 3, 21, 10)
                line(21, 3, 10, 14)
            case .scroll:
                c.addRect(CGRect(x: 5, y: 3, width: 14, height: 18))
                line(12, 6, 12, 18)
                line(9, 9, 12, 6, 15, 9)
                line(9, 15, 12, 18, 15, 15)
            case .pin:
                line(8, 3, 16, 3, 15, 11, 19, 16, 5, 16, 9, 11, 8, 3)
                line(12, 16, 12, 23)
            case .ocr:
                line(3, 8, 3, 4, 4, 3, 8, 3)
                line(16, 3, 20, 3, 21, 4, 21, 8)
                line(21, 16, 21, 20, 20, 21, 16, 21)
                line(8, 21, 4, 21, 3, 20, 3, 16)
                line(8, 9, 8, 8, 16, 8, 16, 9)
                line(12, 8, 12, 17)
                line(10, 17, 14, 17)
            case .save:
                line(12, 4, 12, 16)
                line(7, 11, 12, 16, 17, 11)
                line(5, 17, 5, 20, 19, 20, 19, 17)
            case .forward:
                line(13, 4, 20, 4, 20, 11)
                line(20, 4, 10, 14)
                line(18, 15, 18, 20, 4, 20, 4, 6, 9, 6)
            case .done: line(5, 12, 10, 17, 20, 7)
            case .cancel:
                line(6, 6, 18, 18)
                line(18, 6, 6, 18)
            }
            c.strokePath()
            return true
        }
    }
}

final class IconButton: NSButton {
    var accent = NSColor.clear
    var selected = false { didSet { needsDisplay = true } }
    private var hover = false { didSet { needsDisplay = true } }
    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        for area in trackingAreas where area.owner === self { removeTrackingArea(area) }
        addTrackingArea(
            NSTrackingArea(
                rect: .zero, options: [.activeInKeyWindow, .mouseEnteredAndExited, .inVisibleRect],
                owner: self, userInfo: nil))
    }
    override func mouseEntered(with event: NSEvent) { hover = true }
    override func mouseExited(with event: NSEvent) { hover = false }
    override func draw(_ dirtyRect: NSRect) {
        if isEnabled && accent.alphaComponent > 0 && (selected || hover) {
            accent.withAlphaComponent(selected ? 0.14 : 0.06).setFill()
            NSBezierPath(roundedRect: bounds.insetBy(dx: 1, dy: 1), xRadius: 6, yRadius: 6).fill()
        }
        super.draw(dirtyRect)
    }
}
