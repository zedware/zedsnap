import AppKit

extension Tool {
    static let shapes: [Tool] = [.rectangle, .round, .circle, .oval]
    var group: Tool { Self.shapes.contains(self) ? .rectangle : self }

    var choices: [[ToolChoice]] {
        let palette = Style.palette.map(ToolChoice.color)
        let fonts = [14, 18, 24].map(ToolChoice.font)
        let widths = [1, 3, 5].map(ToolChoice.stroke)
        switch self {
        case .select: return []
        case .rectangle, .round, .circle, .oval: return [Self.shapes.map(ToolChoice.shape), palette, widths]
        case .arrow, .pen: return [palette, widths]
        case .text: return [palette, fonts + [.bold]]
        case .mosaic: return [[.gray(false), .gray(true)], [6, 10, 16].map(ToolChoice.block)]
        case .step: return [palette, [24, 30, 38].map(ToolChoice.diameter)]
        case .watermark: return [palette, [.editor], fonts]
        }
    }
}

enum ToolChoice: Equatable {
    case shape(Tool)
    case color(NSColor)
    case stroke(Int)
    case font(Int)
    case bold
    case gray(Bool)
    case block(Int)
    case diameter(Int)
    case editor

    @MainActor var label: String {
        switch self {
        case .shape(let kind): return tr(kind.rawValue)
        case .color(let color):
            let rgb = color.usingColorSpace(.sRGB) ?? .black
            return tr("Color")
                + String(
                    format: " #%02X%02X%02X", Int((rgb.redComponent * 255).rounded()),
                    Int((rgb.greenComponent * 255).rounded()), Int((rgb.blueComponent * 255).rounded()))
        case .stroke(let n): return tr("Thickness") + " \(n)"
        case .font(let n): return tr("FontSize") + " \(n)"
        case .block(let n): return tr("MosaicSize") + " \(n)"
        case .diameter(let n): return tr("StepSize") + " \(n)"
        case .bold: return tr("Bold")
        case .gray(let gray): return tr(gray ? "MosaicBlackWhite" : "MosaicColor")
        case .editor: return tr("WatermarkText")
        }
    }

    func selected(tool: Tool, style: Style) -> Bool {
        switch self {
        case .shape(let kind): return tool == kind
        case .color(let color): return style.color == color
        case .stroke(let n): return style.width == CGFloat(n)
        case .font(let n): return style.fontSize == CGFloat(n)
        case .block(let n): return style.block == UInt32(n)
        case .diameter(let n): return style.diameter == CGFloat(n)
        case .bold: return style.bold
        case .gray(let gray): return style.gray == gray
        case .editor: return false
        }
    }

    func artwork(selected: Bool) -> NSImage? {
        switch self {
        case .shape(let shape): return Glyph.tool(shape).image(size: 22)
        case .color(let color):
            return NSImage(size: NSSize(width: 24, height: 24), flipped: true) { rect in
                color.setFill()
                let dot = NSBezierPath(ovalIn: rect.insetBy(dx: 4, dy: 4))
                dot.fill()
                NSColor.lightGray.setStroke()
                dot.stroke()
                if selected {
                    Glyph.tool(.select).color.setStroke()
                    let ring = NSBezierPath(ovalIn: rect.insetBy(dx: 1, dy: 1))
                    ring.lineWidth = 2
                    ring.stroke()
                }
                return true
            }
        case .gray(let gray):
            return NSImage(size: NSSize(width: 18, height: 18), flipped: true) { _ in
                let tiles = [
                    0xef4444, 0xfbbf24, 0x22c55e, 0x3b82f6, 0xa855f7, 0xf97316, 0x06b6d4, 0xec4899, 0x84cc16,
                ]
                let levels = [32, 224, 96, 160, 64, 248, 208, 128, 16]
                for i in tiles.indices {
                    Style.rgb(gray ? levels[i] * 0x010101 : tiles[i]).setFill()
                    CGRect(x: i % 3 * 6, y: i / 3 * 6, width: 5, height: 5).fill()
                }
                return true
            }
        default: return nil
        }
    }
}

extension SelectionView: NSTextFieldDelegate {
    var currentStyle: Style {
        get { tool == .watermark ? watermarkStyle : style }
        set { if tool == .watermark { watermarkStyle = newValue } else { style = newValue } }
    }

    func apply(_ choice: ToolChoice) {
        switch choice {
        case .shape(let kind):
            shape = kind
            tool = kind
        case .color(let color): currentStyle.color = color
        case .stroke(let n): style.width = CGFloat(n)
        case .font(let n): currentStyle.fontSize = CGFloat(n)
        case .block(let n): style.block = UInt32(n)
        case .diameter(let n): style.diameter = CGFloat(n)
        case .bold: style.bold.toggle()
        case .gray(let gray): style.gray = gray
        case .editor: return
        }
        if tool == .watermark { updateWatermark() }
        if let field {
            field.font = .systemFont(ofSize: style.fontSize, weight: style.bold ? .bold : .regular)
            field.textColor = style.color
            field.frame.size.height = style.fontSize + 14
            field.frame.origin.y = min(anchor.y, bounds.height - field.frame.height)
            if let editor = field.currentEditor() {
                editor.font = field.font
                editor.textColor = field.textColor
            }
        }
        showBar()
    }

    func updateWatermark() {
        let mark = Mark(
            tool: .watermark, style: watermarkStyle,
            points: [region.origin, CGPoint(x: region.maxX, y: region.maxY)], text: watermark)
        if let i = marks.firstIndex(where: { $0.tool == .watermark }) {
            marks[i] = mark
        } else if !watermark.isEmpty {
            marks.append(mark)
        }
        needsDisplay = true
    }

    func controlTextDidChange(_ notification: Notification) {
        guard let editor = notification.object as? NSTextField, editor === watermarkEditor else { return }
        watermark = editor.currentEditor()?.string ?? editor.stringValue
        updateWatermark()
        showBar()
    }

    @objc func finishWatermark() { window?.makeFirstResponder(nil) }
    @objc func pickOption(_ sender: IconButton) { apply(optionChoices[sender.tag]) }

    func refreshOptions() {
        optionBar.isHidden = tool == .select
        if optionGroup != tool.group {
            optionGroup = tool.group
            for item in optionBar.arrangedSubviews { item.removeFromSuperview() }
            optionChoices = []
            for (index, group) in tool.choices.enumerated() {
                if index > 0 {
                    let rule = NSBox()
                    rule.boxType = .separator
                    rule.widthAnchor.constraint(equalToConstant: 1).isActive = true
                    rule.heightAnchor.constraint(equalToConstant: 20).isActive = true
                    optionBar.addArrangedSubview(rule)
                }
                for choice in group {
                    if choice == .editor {
                        watermarkEditor.stringValue = watermark
                        optionBar.addArrangedSubview(watermarkEditor)
                        continue
                    }
                    let b = IconButton(title: "", target: self, action: #selector(pickOption))
                    b.tag = optionChoices.count
                    optionChoices.append(choice)
                    b.toolTip = choice.label
                    b.setAccessibilityLabel(choice.label)
                    b.isBordered = false
                    b.bezelStyle = .regularSquare
                    b.accent = Glyph.tool(.select).color
                    switch choice {
                    case .stroke(let n), .font(let n), .block(let n), .diameter(let n): b.title = String(n)
                    case .bold:
                        b.title = "B"
                        b.font = .boldSystemFont(ofSize: 13)
                    case .color: b.accent = .clear
                    default: break
                    }
                    b.widthAnchor.constraint(equalToConstant: 29).isActive = true
                    b.heightAnchor.constraint(equalToConstant: 28).isActive = true
                    optionBar.addArrangedSubview(b)
                }
            }
        }
        for case let b as IconButton in optionBar.arrangedSubviews {
            let choice = optionChoices[b.tag]
            b.selected = choice.selected(tool: tool, style: currentStyle)
            if let image = choice.artwork(selected: b.selected) {
                b.image = image
                b.imagePosition = .imageOnly
            }
            b.setAccessibilityValue(b.selected ? "1" : "0")
        }
    }
}
