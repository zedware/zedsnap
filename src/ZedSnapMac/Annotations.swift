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

    var symbol: String {
        switch self {
        case .select: return "cursorarrow"
        case .rectangle: return "rectangle"
        case .round: return "rectangle.roundedtop"
        case .circle: return "circle"
        case .oval: return "oval"
        case .arrow: return "arrow.up.right"
        case .pen: return "pencil.tip"
        case .mosaic: return "square.grid.3x3.fill"
        case .text: return "textformat"
        case .step: return "1.circle"
        case .watermark: return "drop"
        }
    }
}

struct Style {
    var color = NSColor.systemRed
    var width: CGFloat = 3
    var fontSize: CGFloat = 22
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
            let font = NSFont.systemFont(ofSize: style.fontSize, weight: style.bold ? .bold : .regular)
            let attrs: [NSAttributedString.Key: Any] = [
                .font: font, .foregroundColor: tool == .step ? NSColor.white : style.color,
            ]
            let size = text.size(withAttributes: attrs)
            if tool == .step {
                let radius = max(size.width, size.height) * 0.65
                NSBezierPath(
                    ovalIn: CGRect(x: a.x - radius, y: a.y - radius, width: 2 * radius, height: 2 * radius)
                ).fill()
                text.draw(
                    at: CGPoint(x: a.x - size.width / 2, y: a.y - size.height / 2), withAttributes: attrs)
            } else if tool == .watermark {
                NSGraphicsContext.saveGraphicsState()
                let ctx = NSGraphicsContext.current!.cgContext
                ctx.setAlpha(0.32)
                ctx.translateBy(x: rect.midX, y: rect.midY)
                ctx.rotate(by: -.pi / 6)
                let radius = hypot(rect.width, rect.height) / 2
                let dx = size.width + 90
                let dy = size.height + 70
                for y in stride(from: -ceil(radius / dy) * dy, through: radius, by: dy) {
                    for x in stride(from: -ceil(radius / dx) * dx, through: radius, by: dx) {
                        text.draw(
                            at: CGPoint(x: x - size.width / 2, y: y - size.height / 2), withAttributes: attrs)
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
