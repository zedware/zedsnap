import AppKit

private final class Grip: NSImageView {
    var last = CGPoint.zero
    override func mouseDown(with event: NSEvent) { last = event.locationInWindow }
    override func mouseDragged(with event: NSEvent) {
        guard let view = window?.contentView as? SelectionView else { return }
        let p = event.locationInWindow
        let bar = view.actions.frame
        view.customBarOrigin = CGPoint(
            x: min(view.bounds.width - bar.width, max(0, bar.minX + p.x - last.x)),
            y: min(view.bounds.height - bar.height, max(0, bar.minY - p.y + last.y)))
        view.showBar()
        last = p
    }
    override func resetCursorRects() { addCursorRect(bounds, cursor: .openHand) }
}

extension SelectionView {
    func configureBar() {
        for row in [actions, optionBar] {
            row.orientation = .horizontal
            row.spacing = 2
            let padding: CGFloat = row === actions ? 6 : 4
            row.edgeInsets = NSEdgeInsets(top: padding, left: 7, bottom: padding, right: 7)
            row.wantsLayer = true
            row.layer?.backgroundColor = NSColor.white.cgColor
            row.layer?.borderColor = NSColor(white: 0.86, alpha: 1).cgColor
            row.layer?.borderWidth = 1
            row.layer?.cornerRadius = 10
            row.appearance = NSAppearance(named: .aqua)
            row.isHidden = true
            addSubview(row)
        }
        watermarkEditor.delegate = self
        watermarkEditor.target = self
        watermarkEditor.action = #selector(finishWatermark)
        watermarkEditor.placeholderString = tr("WatermarkText")
        watermarkEditor.toolTip = tr("WatermarkText")
        watermarkEditor.setAccessibilityLabel(tr("WatermarkText"))
        watermarkEditor.widthAnchor.constraint(equalToConstant: 150).isActive = true
        watermarkEditor.usesSingleLineMode = true
        let handle = Grip()
        handle.image = Glyph.grip.image(size: 20)
        handle.widthAnchor.constraint(equalToConstant: 20).isActive = true
        handle.heightAnchor.constraint(equalToConstant: 28).isActive = true
        actions.addArrangedSubview(handle)
        func button(_ glyph: Glyph, _ label: String, _ action: Selector, tag: Int = -1) {
            let title = tr(label)
            let b = IconButton(
                image: glyph.image(size: bounds.width < 700 ? 20 : 24), target: self, action: action)
            b.accent = glyph.color
            b.setAccessibilityLabel(title)
            b.toolTip = title
            b.tag = tag
            b.isBordered = false
            b.bezelStyle = .regularSquare
            b.widthAnchor.constraint(equalToConstant: bounds.width < 700 ? 25 : 31).isActive = true
            b.heightAnchor.constraint(equalToConstant: 30).isActive = true
            actions.addArrangedSubview(b)
        }
        for (i, item) in Tool.allCases.enumerated() where item == item.group {
            button(.tool(item), item.rawValue, #selector(choose), tag: i)
        }
        button(.settings, "Color", #selector(settings))
        button(.pin, "Pin", #selector(pin))
        button(.scroll, "Scroll", #selector(scrollCapture))
        button(.undo, "Undo", #selector(undoMark))
        button(.ocr, "Ocr", #selector(ocr))
        button(.save, "Save", #selector(save))
        if options.args.contains("--enable-forward") { button(.forward, "Forward", #selector(forward)) }
        button(.cancel, "Cancel", #selector(cancelCapture))
        button(.done, "Done", #selector(copySelection))
    }

    @objc func choose(_ sender: NSButton) {
        commitText()
        if watermarkEditor.currentEditor() != nil { finishWatermark() }
        let requested = Tool.allCases[sender.tag]
        tool = requested == .rectangle ? shape : requested
        if tool == .watermark { updateWatermark() }
        showBar()
    }

    func showBar() {
        for case let b as IconButton in actions.arrangedSubviews {
            let active = b.tag >= 0 && Tool.allCases[b.tag] == tool.group
            b.selected = active
            if b.tag >= 0 && Tool.allCases[b.tag] == .rectangle {
                b.image = Glyph.tool(shape).image(size: bounds.width < 700 ? 20 : 24)
                b.accent = Glyph.tool(shape).color
                let label = tr("Shape") + " · " + tr(shape.rawValue)
                b.setAccessibilityLabel(label)
                b.toolTip = label
            }
            if b.action == #selector(settings) {
                b.image = Glyph.settings.image(
                    size: bounds.width < 700 ? 20 : 24,
                    tint: currentStyle.color == .white || tool == .mosaic
                        ? Glyph.settings.color : currentStyle.color)
                b.isEnabled = tool != .select
                let label = tool == .mosaic ? tr("MosaicSize") : tr("Color")
                b.toolTip = label
                b.setAccessibilityLabel(label)
            }
            if b.action == #selector(undoMark) || b.action == #selector(ocr) {
                let undo = b.action == #selector(undoMark)
                let enabled = undo ? !marks.isEmpty : options.ocr != nil
                if b.isEnabled != enabled {
                    b.isEnabled = enabled
                    let disabled = NSColor(srgbRed: 211 / 255, green: 216 / 255, blue: 223 / 255, alpha: 1)
                    b.image = (undo ? Glyph.undo : Glyph.ocr).image(
                        size: bounds.width < 700 ? 20 : 24,
                        tint: enabled ? nil : disabled)
                }
            }
            b.setAccessibilityValue(active ? "1" : "0")
        }
        refreshOptions()
        let extra = optionBar.isHidden ? CGSize.zero : optionBar.fittingSize
        let bar = actions.fittingSize
        let margin: CGFloat = 8
        let x = min(region.maxX - bar.width, bounds.width - bar.width - margin)
        let below = region.maxY + margin
        let above = region.minY - bar.height - margin
        let y =
            below + bar.height + extra.height + 4 + margin <= bounds.height
            ? below : (above >= margin + extra.height + 4 ? above : bounds.height - bar.height - margin)
        actions.frame = CGRect(origin: customBarOrigin ?? CGPoint(x: max(margin, x), y: y), size: bar)
        actions.isHidden = false
        if !optionBar.isHidden {
            let under = actions.frame.maxY + 4
            let over = actions.frame.minY - extra.height - 4
            let useTop =
                over >= 0 && (under + extra.height > bounds.height || actions.frame.maxY <= region.minY)
            let left = max(0, min(actions.frame.minX, bounds.width - extra.width))
            optionBar.frame = CGRect(origin: CGPoint(x: left, y: useTop ? over : under), size: extra)
        }
        window?.invalidateCursorRects(for: self)
        needsDisplay = true
    }

    @objc func settings(_ sender: NSButton) {
        let menu = NSMenu()
        func section(_ key: String, _ choices: [ToolChoice]) {
            let sub = NSMenu()
            menu.addItem(withTitle: tr(key), action: nil, keyEquivalent: "").submenu = sub
            for choice in choices {
                let item = ActionItem(choice.label, checked: choice.selected(tool: tool, style: currentStyle))
                {
                    self.apply(choice)
                }
                item.image = choice.artwork(selected: false)
                sub.addItem(item)
            }
        }
        func toggle(_ choice: ToolChoice) {
            menu.addItem(
                ActionItem(choice.label, checked: choice.selected(tool: tool, style: currentStyle)) {
                    self.apply(choice)
                })
        }
        if tool != .mosaic {
            let colors =
                Style.palette + [
                    NSColor.systemOrange, .systemYellow, .systemGreen, .systemTeal, .systemBlue,
                    .systemPurple, .white, .black,
                ]
            section("Color", colors.map(ToolChoice.color))
        }
        switch tool {
        case .text, .watermark:
            section("FontSize", [12, 14, 16, 18, 22, 24, 28, 36, 48, 64].map(ToolChoice.font))
            if tool == .text { toggle(.bold) }
        case .step: section("StepSize", [24, 30, 38].map(ToolChoice.diameter))
        case .mosaic:
            toggle(.gray(false))
            toggle(.gray(true))
            section("MosaicSize", [6, 10, 16, 24, 40].map(ToolChoice.block))
        case .select: return
        default: section("Thickness", [1, 2, 3, 5, 8, 12].map(ToolChoice.stroke))
        }
        menu.popUp(positioning: nil, at: NSPoint(x: 0, y: sender.bounds.maxY), in: sender)
    }
}
