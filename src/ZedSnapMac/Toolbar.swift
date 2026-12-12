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
        actions.orientation = .horizontal
        actions.spacing = 2
        actions.edgeInsets = NSEdgeInsets(top: 6, left: 7, bottom: 6, right: 7)
        actions.wantsLayer = true
        actions.layer?.backgroundColor = NSColor.white.cgColor
        actions.layer?.borderColor = NSColor(white: 0.86, alpha: 1).cgColor
        actions.layer?.borderWidth = 1
        actions.layer?.cornerRadius = 10
        actions.appearance = NSAppearance(named: .aqua)
        actions.isHidden = true
        addSubview(actions)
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
        for (i, item) in Tool.allCases.enumerated() {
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
        tool = Tool.allCases[sender.tag]
        showBar()
    }

    func showBar() {
        for case let b as IconButton in actions.arrangedSubviews {
            let active = b.tag >= 0 && Tool.allCases[b.tag] == tool
            b.selected = active
            if b.action == #selector(settings) {
                b.image = Glyph.settings.image(
                    size: bounds.width < 700 ? 20 : 24,
                    tint: style.color == .white ? Glyph.settings.color : style.color)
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
        let bar = actions.fittingSize
        let margin: CGFloat = 8
        let x = min(region.maxX - bar.width, bounds.width - bar.width - margin)
        let below = region.maxY + margin
        let above = region.minY - bar.height - margin
        let y =
            below + bar.height + margin <= bounds.height
            ? below : (above >= margin ? above : bounds.height - bar.height - margin)
        actions.frame = CGRect(origin: customBarOrigin ?? CGPoint(x: max(margin, x), y: y), size: bar)
        actions.isHidden = false
        window?.invalidateCursorRects(for: self)
        needsDisplay = true
    }

    @objc func settings(_ sender: NSButton) {
        commitText()
        let menu = NSMenu()
        func section(_ key: String) -> NSMenu {
            let item = menu.addItem(withTitle: tr(key), action: nil, keyEquivalent: "")
            let sub = NSMenu()
            item.submenu = sub
            return sub
        }
        let palette = section("Color")
        for color: NSColor in [
            .systemRed, .systemOrange, .systemYellow, .systemGreen, .systemTeal, .systemBlue, .systemPurple,
            .white, .black,
        ] {
            let rgb = color.usingColorSpace(.sRGB) ?? .black
            let hex = String(
                format: "#%02X%02X%02X", Int(rgb.redComponent * 255), Int(rgb.greenComponent * 255),
                Int(rgb.blueComponent * 255))
            let item = ActionItem(hex, checked: style.color == color) {
                self.style.color = color
                self.showBar()
            }
            item.image = NSImage(size: NSSize(width: 32, height: 14), flipped: false) { r in
                color.setFill()
                NSBezierPath(roundedRect: r, xRadius: 3, yRadius: 3).fill()
                return true
            }
            palette.addItem(item)
        }
        let line = section("Thickness")
        let font = section("FontSize")
        let block = section("MosaicSize")
        for n: CGFloat in [1, 2, 3, 5, 8, 12] {
            line.addItem(ActionItem(String(Int(n)), checked: n == style.width) { self.style.width = n })
        }
        for n: CGFloat in [12, 16, 22, 28, 36, 48, 64] {
            font.addItem(ActionItem(String(Int(n)), checked: n == style.fontSize) { self.style.fontSize = n })
        }
        menu.addItem(ActionItem(tr("Bold"), checked: style.bold) { self.style.bold.toggle() })
        for n: UInt32 in [6, 10, 16, 24, 40] {
            block.addItem(ActionItem(String(n), checked: n == style.block) { self.style.block = n })
        }
        for gray in [false, true] {
            menu.addItem(
                ActionItem(tr(gray ? "MosaicBlackWhite" : "MosaicColor"), checked: style.gray == gray) {
                    self.style.gray = gray
                })
        }
        menu.popUp(positioning: nil, at: NSPoint(x: 0, y: sender.bounds.maxY), in: sender)
    }
}
