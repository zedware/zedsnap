import AppKit

final class Overlay: NSWindow {
    override var canBecomeKey: Bool { true }
    override func sendEvent(_ event: NSEvent) {
        if event.type == .keyDown, let view = contentView as? SelectionView {
            if event.keyCode == 53, (firstResponder as? NSTextView)?.hasMarkedText() != true {
                if view.watermarkEditor.currentEditor() != nil {
                    view.finishWatermark()
                } else if view.field != nil {
                    view.commitText(discard: true)
                } else {
                    view.cancelCapture()
                }
                return
            }
            let command = event.modifierFlags.contains(.command)
            let key = event.charactersIgnoringModifiers?.lowercased()
            if let editor = firstResponder as? NSTextView {
                if command {
                    switch key {
                    case "v":
                        editor.paste(nil)
                        return
                    case "x":
                        editor.cut(nil)
                        return
                    case "c":
                        editor.copy(nil)
                        return
                    case "a":
                        editor.selectAll(nil)
                        return
                    default: break
                    }
                }
            } else if event.keyCode == 36 || event.keyCode == 76 || (command && key == "c") {
                view.copySelection()
                return
            } else if command && key == "z" {
                view.undoMark()
                return
            } else if command && key == "s" {
                view.save()
                return
            }
        }
        super.sendEvent(event)
    }
}

enum Output { case copy, save, pin, forward, ocr }

final class SelectionView: NSView {
    let finish: (CGImage?) -> Void
    let frameImage: CGImage
    let preview: NSImage
    let actions = NSStackView()
    let optionBar = NSStackView()
    var optionChoices = [ToolChoice]()
    var optionGroup: Tool?
    var shape = Tool.rectangle
    let watermarkEditor = NSTextField()
    var watermarkStyle = Style(color: Style.palette[5], fontSize: 18, bold: false)
    var customBarOrigin: CGPoint?
    var region = CGRect.zero
    var pixels: CGRect? {
        pixelRect(
            from: region.origin, to: CGPoint(x: region.maxX, y: region.maxY), view: bounds.size,
            image: CGSize(width: frameImage.width, height: frameImage.height))
    }
    var tool = Tool.select
    var style = Style()
    var marks = [Mark]()
    var draft: Mark?
    var field: NSTextField?
    private let inputName = NSTextField(labelWithString: "")
    var result = Output.copy
    var onBegin: () -> Void = {}
    var onScroll: ((CGRect) -> Void)?
    var firstSelection = true
    var anchor = CGPoint.zero
    var original = CGRect.zero
    var dragging = false
    var edges = 0
    var moving = false
    var watermark = options.value("watermark") ?? "watermark"
    override var isFlipped: Bool { true }

    init(size: CGSize, image: CGImage, finish: @escaping (CGImage?) -> Void) {
        self.finish = finish
        frameImage = image
        preview = NSImage(cgImage: image, size: size)
        super.init(frame: CGRect(origin: .zero, size: size))
        configureBar()
    }
    required init?(coder: NSCoder) { fatalError() }

    func resetSelection() {
        commitText(discard: true)
        region = .zero
        marks.removeAll()
        actions.isHidden = true
        optionBar.isHidden = true
        needsDisplay = true
    }

    func hitEdges(_ p: CGPoint) -> Int {
        guard !region.isEmpty, region.insetBy(dx: -8, dy: -8).contains(p) else { return 0 }
        var mask = 0
        if min(abs(p.x - region.minX), abs(p.x - region.maxX)) <= 8 { mask |= p.x < region.midX ? 1 : 2 }
        if min(abs(p.y - region.minY), abs(p.y - region.maxY)) <= 8 { mask |= p.y < region.midY ? 4 : 8 }
        return mask
    }

    override func resetCursorRects() {
        addCursorRect(bounds, cursor: .crosshair)
        guard !region.isEmpty else { return }
        if tool == .select { addCursorRect(region, cursor: .openHand) }
        for x in [region.minX, region.maxX] {
            addCursorRect(
                CGRect(x: x - 8, y: region.minY - 8, width: 16, height: region.height + 16),
                cursor: .resizeLeftRight)
        }
        for y in [region.minY, region.maxY] {
            addCursorRect(
                CGRect(x: region.minX - 8, y: y - 8, width: region.width + 16, height: 16),
                cursor: .resizeUpDown)
        }
        if #available(macOS 15, *) {
            for (x, y, position): (CGFloat, CGFloat, NSCursor.FrameResizePosition) in [
                (region.minX, region.minY, .topLeft), (region.minX, region.maxY, .bottomLeft),
                (region.maxX, region.minY, .topRight), (region.maxX, region.maxY, .bottomRight),
            ] {
                addCursorRect(
                    CGRect(x: x - 8, y: y - 8, width: 16, height: 16),
                    cursor: .frameResize(position: position, directions: .all))
            }
        }
        if !optionBar.isHidden { addCursorRect(optionBar.frame, cursor: .arrow) }
        if !actions.isHidden { addCursorRect(actions.frame, cursor: .arrow) }
    }

    var labelOrigin: CGPoint {
        var y = max(0, region.minY - 22)
        let x = min(region.minX, bounds.width - 120)
        if !actions.isHidden && actions.frame.intersects(CGRect(x: x, y: y, width: 120, height: 20)) {
            y = actions.frame.minY >= 24 ? actions.frame.minY - 22 : actions.frame.maxY + 2
        }
        if !optionBar.isHidden && optionBar.frame.intersects(CGRect(x: x, y: y, width: 120, height: 20)) {
            y = optionBar.frame.minY >= 24 ? optionBar.frame.minY - 22 : region.minY + 5
        }
        return CGPoint(x: x, y: y)
    }

    override func draw(_ dirtyRect: NSRect) {
        preview.draw(in: bounds, from: .zero, operation: .copy, fraction: 1, respectFlipped: true, hints: nil)
        let shade = NSBezierPath(rect: bounds)
        shade.windingRule = .evenOdd
        if !region.isEmpty { shade.appendRect(region) }
        NSColor.black.withAlphaComponent(0.38).setFill()
        shade.fill()
        guard !region.isEmpty else { return }
        NSGraphicsContext.saveGraphicsState()
        region.clip()
        for mark in marks { mark.draw() }
        draft?.draw()
        NSGraphicsContext.restoreGraphicsState()
        NSColor.systemTeal.setStroke()
        NSBezierPath(rect: region).stroke()
        NSColor.white.setFill()
        for x in [region.minX, region.midX, region.maxX] {
            for y in [region.minY, region.midY, region.maxY] where x != region.midX || y != region.midY {
                let dot = NSBezierPath(ovalIn: CGRect(x: x - 3, y: y - 3, width: 6, height: 6))
                dot.fill()
                dot.stroke()
            }
        }
        if let r = pixels {
            let label = " \(Int(r.width)) × \(Int(r.height)) "
            label.draw(
                at: labelOrigin,
                withAttributes: [
                    .foregroundColor: NSColor.white, .backgroundColor: NSColor.black.withAlphaComponent(0.8),
                    .font: NSFont.monospacedDigitSystemFont(ofSize: 12, weight: .medium),
                ])
        }
    }

    func point(_ e: NSEvent) -> CGPoint {
        let p = convert(e.locationInWindow, from: nil)
        return CGPoint(x: min(bounds.width, max(0, p.x)), y: min(bounds.height, max(0, p.y)))
    }

    override func mouseDown(with event: NSEvent) {
        window?.makeKey()
        onBegin()
        commitText()
        anchor = point(event)
        original = region
        edges = hitEdges(anchor)
        moving = edges == 0 && tool == .select && region.contains(anchor)
        if edges == 0 && !moving && tool != .select && region.contains(anchor) {
            if tool == .watermark {
                updateWatermark()
                showBar()
                watermarkEditor.selectText(nil)
                return
            }
            if tool == .text {
                beginText()
                return
            }
            draft = Mark(tool: tool, style: style, points: [anchor])
            if tool == .step { draft?.text = String(1 + marks.filter { $0.tool == .step }.count) }
        } else if edges == 0 && !moving {
            region = .zero
            marks.removeAll()
            tool = .select
            customBarOrigin = nil
        }
        dragging = true
        actions.isHidden = true
        optionBar.isHidden = true
        needsDisplay = true
    }

    override func mouseDragged(with event: NSEvent) {
        guard dragging else { return }
        let p = point(event)
        if draft != nil {
            if tool == .pen { draft?.points.append(p) } else if tool != .step { draft?.points = [anchor, p] }
        } else if moving {
            let old = region.origin
            region.origin.x = min(bounds.width - original.width, max(0, original.minX + p.x - anchor.x))
            region.origin.y = min(bounds.height - original.height, max(0, original.minY + p.y - anchor.y))
            translateMarks(region.minX - old.x, region.minY - old.y)
        } else if edges != 0 {
            let left = edges & 1 != 0 ? min(p.x, original.maxX - 1) : original.minX
            let right = edges & 2 != 0 ? max(p.x, original.minX + 1) : original.maxX
            let top = edges & 4 != 0 ? min(p.y, original.maxY - 1) : original.minY
            let bottom = edges & 8 != 0 ? max(p.y, original.minY + 1) : original.maxY
            region = CGRect(x: left, y: top, width: right - left, height: bottom - top).intersection(bounds)
        } else {
            region =
                CGRect(x: anchor.x, y: anchor.y, width: p.x - anchor.x, height: p.y - anchor.y).standardized
        }
        needsDisplay = true
    }

    func translateMarks(_ dx: CGFloat, _ dy: CGFloat) {
        for i in marks.indices {
            marks[i].points = marks[i].points.map { CGPoint(x: $0.x + dx, y: $0.y + dy) }
        }
    }

    override func mouseUp(with event: NSEvent) {
        guard dragging else { return }
        mouseDragged(with: event)
        dragging = false
        if let mark = draft {
            draft = nil
            if mark.tool != .mosaic || !mark.rect.isEmpty { marks.append(mark) }
        }
        if moving || tool == .mosaic {
            // A moved mosaic must sample the new desktop location.
            for i in marks.indices where marks[i].tool == .mosaic {
                marks[i].patch = mosaicPatch(marks[i])
            }
        }
        guard pixels != nil else { return }
        if let i = marks.firstIndex(where: { $0.tool == .watermark }) {
            marks[i].points = [region.origin, CGPoint(x: region.maxX, y: region.maxY)]
        }
        showBar()
        if firstSelection {
            firstSelection = false
            if options.mode == "ocr", options.ocr != nil { export(.ocr) }
            if options.mode == "scroll" { scrollCapture() }
        }
    }

    private func mosaicPatch(_ mark: Mark) -> NSImage? {
        let r = mark.rect
        let size = CGSize(width: frameImage.width, height: frameImage.height)
        guard
            let area = pixelRect(
                from: r.origin, to: CGPoint(x: r.maxX, y: r.maxY), view: bounds.size, image: size)
        else { return nil }
        // Include enough background for a final partial block's center sample.
        let extra = CGFloat(mark.style.block / 2)
        let sample = CGRect(
            x: area.minX, y: area.minY, width: area.width + extra, height: area.height + extra
        )
        .intersection(CGRect(origin: .zero, size: size))
        guard let part = frameImage.cropping(to: sample),
            let patch = mosaic(part, style: mark.style)?.cropping(to: CGRect(origin: .zero, size: area.size))
        else { return nil }
        return NSImage(cgImage: patch, size: r.size)
    }

    func beginText() {
        let edit = NSTextField(string: "")
        edit.font = .systemFont(ofSize: style.fontSize, weight: style.bold ? .bold : .regular)
        edit.textColor = style.color
        let width = min(320, max(110, region.maxX - anchor.x))
        edit.frame = CGRect(
            x: min(anchor.x, bounds.width - width), y: min(anchor.y, bounds.height - style.fontSize - 14),
            width: width, height: style.fontSize + 14)
        edit.target = self
        edit.action = #selector(acceptText)
        field = edit
        addSubview(edit)
        edit.selectText(nil)
        inputName.font = .systemFont(ofSize: 12, weight: .medium)
        inputName.textColor = .white
        inputName.backgroundColor = .black.withAlphaComponent(0.8)
        inputName.drawsBackground = true
        addSubview(inputName)
        NotificationCenter.default.addObserver(
            self, selector: #selector(updateInputName),
            name: NSTextInputContext.keyboardSelectionDidChangeNotification, object: nil)
        updateInputName()
    }

    @objc private func updateInputName() {
        guard let field, let id = NSTextInputContext.current?.selectedKeyboardInputSource,
            let name = NSTextInputContext.localizedName(forInputSource: id)
        else { return }
        inputName.stringValue = " " + name + " "
        inputName.sizeToFit()
        inputName.setFrameOrigin(
            CGPoint(
                x: min(field.frame.minX, bounds.width - inputName.frame.width),
                y: field.frame.minY >= 22 ? field.frame.minY - 20 : field.frame.maxY + 2))
    }
    @objc func acceptText() { commitText() }
    func commitText(discard: Bool = false) {
        guard let edit = field else { return }
        field = nil
        NotificationCenter.default.removeObserver(
            self, name: NSTextInputContext.keyboardSelectionDidChangeNotification, object: nil)
        inputName.removeFromSuperview()
        let text = edit.currentEditor()?.string ?? edit.stringValue
        edit.removeFromSuperview()
        window?.makeFirstResponder(nil)
        guard !discard, !text.isEmpty else { return }
        marks.append(Mark(tool: .text, style: style, points: [anchor], text: text))
        showBar()
        needsDisplay = true
    }

    func render() -> CGImage? {
        guard let rect = pixels, let base = frameImage.cropping(to: rect) else { return nil }
        if marks.isEmpty { return base }
        guard let ctx = bitmap(base.width, base.height) else { return nil }
        ctx.draw(base, in: CGRect(origin: .zero, size: rect.size))
        ctx.translateBy(x: -rect.minX, y: rect.maxY)
        ctx.scaleBy(
            x: CGFloat(frameImage.width) / bounds.width, y: -CGFloat(frameImage.height) / bounds.height)
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: true)
        for mark in marks { mark.draw() }
        NSGraphicsContext.restoreGraphicsState()
        return ctx.makeImage()
    }

    func export(_ action: Output) {
        guard !dragging else { return }
        commitText()
        guard let image = render() else { return }
        result = action
        finish(image)
    }
    @objc func scrollCapture() {
        commitText()
        guard let pixels else { return }
        onScroll?(pixels)
    }
    @objc func undoMark() {
        commitText()
        _ = marks.popLast()
        if !actions.isHidden { showBar() }
        needsDisplay = true
    }
    @objc func cancelCapture() { finish(nil) }
    @objc func copySelection() { export(.copy) }
    @objc func save() { export(.save) }
    @objc func pin() { export(.pin) }
    @objc func forward() { export(.forward) }
    @objc func ocr() { export(.ocr) }
    override func rightMouseDown(with event: NSEvent) { cancelCapture() }
}
