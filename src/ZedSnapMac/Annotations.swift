import AppKit

enum Tool: String, CaseIterable {
    case select = "Select"
    case rectangle = "StraightRectangle"
    case round = "RoundedRectangle"
    case circle = "Circle"
    case oval = "Oval"
    case arrow = "Arrow"
    case pen = "Pen"
    case mosaic = "Mosaic"
    case text = "Text"
    case step = "Step"
    case watermark = "Watermark"

}

struct Style {
    static func rgb(_ value: Int) -> NSColor {
        NSColor(
            srgbRed: CGFloat(value >> 16) / 255, green: CGFloat(value >> 8 & 255) / 255,
            blue: CGFloat(value & 255) / 255, alpha: 1)
    }
    static let palette = [0xff3b30, 0x1681ff, 0x00b42a, 0xf59e0b, 0xa855f7, 0x111827].map(rgb)
    var color = Style.palette[0]
    var diameter: CGFloat = 30
    var width: CGFloat = 3
    var fontSize: CGFloat = 16
    var bold = true
    var block: UInt32 = 10
    var gray = false
}

func bitmap(_ width: Int, _ height: Int) -> CGContext? {
    CGContext(
        data: nil, width: width, height: height, bitsPerComponent: 8,
        bytesPerRow: width * 4, space: CGColorSpace(name: CGColorSpace.sRGB)!,
        bitmapInfo: CGBitmapInfo.byteOrder32Little.rawValue | CGImageAlphaInfo.premultipliedFirst.rawValue)
}

func mosaic(_ source: CGImage, style: Style) -> CGImage? {
    let w = source.width
    let h = source.height
    guard let input = bitmap(w, h), let output = bitmap(w, h) else { return nil }
    input.draw(source, in: CGRect(x: 0, y: 0, width: w, height: h))
    let n = w * h * 4
    guard
        zed_mosaic(
            input.data?.assumingMemoryBound(to: UInt8.self), n,
            output.data?.assumingMemoryBound(to: UInt8.self), n,
            UInt32(w), UInt32(h), w * 4, 0, 0, UInt32(w), UInt32(h), style.block, style.gray ? 1 : 0) == 0
    else { return nil }
    return output.makeImage()
}

struct Mark {
    var tool: Tool
    var style: Style
    var points: [CGPoint]
    var text = ""
    var patch: NSImage?
    var rect: CGRect {
        let a = points[0]
        let b = points.last!
        return CGRect(x: a.x, y: a.y, width: b.x - a.x, height: b.y - a.y).standardized
    }

    func draw() {
        let a = points[0]
        let b = points.last!
        let path: NSBezierPath
        style.color.set()
        switch tool {
        case .rectangle: path = NSBezierPath(rect: rect)
        case .round: path = NSBezierPath(roundedRect: rect, xRadius: 10, yRadius: 10)
        case .oval: path = NSBezierPath(ovalIn: rect)
        case .circle:
            let r = min(rect.width, rect.height)
            path = NSBezierPath(
                ovalIn: CGRect(
                    x: b.x < a.x ? a.x - r : a.x, y: b.y < a.y ? a.y - r : a.y, width: r, height: r))
        case .pen:
            path = NSBezierPath()
            path.move(to: a)
            for p in points.dropFirst() { path.line(to: p) }
        case .arrow:
            path = NSBezierPath()
            path.move(to: a)
            path.line(to: b)
            let angle = atan2(b.y - a.y, b.x - a.x)
            let length = min(8 + style.width * 3, hypot(b.x - a.x, b.y - a.y) * 0.55)
            for theta in [angle - 0.48, angle + 0.48] {
                path.move(to: b)
                path.line(to: CGPoint(x: b.x - length * cos(theta), y: b.y - length * sin(theta)))
            }
        case .mosaic:
            if let patch {
                patch.draw(
                    in: rect, from: .zero, operation: .copy, fraction: 1, respectFlipped: true,
                    hints: [.interpolation: NSImageInterpolation.none.rawValue])
            } else {
                NSColor.darkGray.setFill()
                rect.fill()
            }
            return
        case .step, .text, .watermark:
            let font = NSFont.systemFont(
                ofSize: tool == .step ? style.diameter / 2 : style.fontSize,
                weight: tool == .step || style.bold ? .bold : .regular)
            let attrs: [NSAttributedString.Key: Any] = [
                .font: font, .foregroundColor: tool == .step ? NSColor.white : style.color,
            ]
            let size = text.size(withAttributes: attrs)
            if tool == .step {
                let radius = style.diameter / 2
                let badge = NSBezierPath(
                    ovalIn: CGRect(
                        x: a.x - radius, y: a.y - radius, width: style.diameter, height: style.diameter))
                badge.fill()
                NSColor.white.setStroke()
                badge.lineWidth = 2
                badge.stroke()
                text.draw(
                    at: CGPoint(x: a.x - size.width / 2, y: a.y - size.height / 2), withAttributes: attrs)
            } else if tool == .watermark {
                NSGraphicsContext.saveGraphicsState()
                let ctx = NSGraphicsContext.current!.cgContext
                guard !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
                    NSGraphicsContext.restoreGraphicsState()
                    return
                }
                rect.clip()
                ctx.setAlpha(64.0 / 255)
                let dx = max(140, size.width + 80)
                let dy = max(72, size.height + 48)
                for row in -1...Int(ceil(rect.height / dy)) {
                    let offset = row.isMultiple(of: 2) ? 0 : dx / 2
                    for x in stride(from: rect.minX - dx, through: rect.maxX, by: dx) {
                        ctx.saveGState()
                        ctx.translateBy(x: x + offset, y: rect.minY + CGFloat(row) * dy)
                        ctx.rotate(by: -24 * .pi / 180)
                        text.draw(at: .zero, withAttributes: attrs)
                        ctx.restoreGState()
                    }
                }
                NSGraphicsContext.restoreGraphicsState()
            } else {
                text.draw(at: a, withAttributes: attrs)
            }
            return
        case .select: return
        }
        path.lineWidth = style.width
        path.lineCapStyle = .round
        path.lineJoinStyle = .round
        path.stroke()
    }
}
