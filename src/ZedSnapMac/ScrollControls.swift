import AppKit

// Selection coordinates are top-down image pixels. The outline and controller
// live in AppKit's bottom-up desktop space, including screens with negative origins.
struct ScrollLayout {
    let region: CGRect
    let controls: CGRect
    let thumbnail: CGRect?

    init(area: CGRect, display: CGRect, scale: CGFloat, work: CGRect) {
        let r = CGRect(
            x: display.minX + area.minX / scale, y: display.maxY - area.maxY / scale,
            width: area.width / scale, height: area.height / scale)
        region = r
        let w = min(420, work.width)
        let h: CGFloat = 76
        let x = min(work.maxX - w, max(work.minX, r.maxX - w))
        let candidates = [
            CGPoint(x: x, y: r.minY - h - 10), CGPoint(x: x, y: r.maxY + 10),
            CGPoint(x: r.maxX + 10, y: work.minY + 8), CGPoint(x: r.minX - w - 10, y: work.minY + 8),
            CGPoint(x: work.minX, y: work.maxY - h),
        ]
        let panel =
            candidates.map { CGRect(origin: $0, size: CGSize(width: w, height: h)) }.first {
                work.contains($0) && !r.insetBy(dx: -6, dy: -6).intersects($0)
            } ?? CGRect(x: work.midX - w / 2, y: work.minY + 8, width: w, height: h)
        controls = panel
        var slot: CGRect?
        for right in [true, false] {
            let available = right ? work.maxX - r.maxX : r.minX - work.minX
            let width = min(240, available - 20)
            guard width >= 112 else { continue }
            let left = right ? r.maxX + 12 : r.minX - width - 12
            var box = CGRect(x: left, y: work.minY + 8, width: width, height: work.height - 16)
            if box.intersects(panel) {
                let bottom = panel.maxY + 8
                box = CGRect(x: left, y: bottom, width: width, height: max(0, box.maxY - bottom))
            }
            if box.height >= 100 && work.contains(box) {
                slot = box
                break
            }
        }
        thumbnail = slot
    }
}

struct ScrollPace {
    private var rates = [CGFloat]()
    private(set) var step: Int32 = 8
    private(set) var misses = 0
    mutating func observe(rows: Int, frameHeight: Int) {
        guard rows > 0 else {
            misses += 1
            return
        }
        misses = 0
        rates.append(CGFloat(rows + 1) / CGFloat(step))
        if rates.count > 4 { rates.removeFirst() }
        let target = min(frameHeight / 4, (frameHeight - max(64, frameHeight / 3)) / 2)
        let estimate = Int32(CGFloat(target) / rates.max()!)
        step = max(1, min(120, step + max(1, step / 4), estimate))
    }
}

final class ScrollPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    var shortcut: ((UInt16) -> Void)?
    override func sendEvent(_ event: NSEvent) {
        if event.type == .keyDown, let shortcut, [49, 53, 36, 76].contains(event.keyCode),
            event.modifierFlags.intersection([.command, .control, .option, .shift]).isEmpty
        {
            if !event.isARepeat { shortcut(event.keyCode) }
            return
        }
        super.sendEvent(event)
    }
    init(frame: CGRect, interactive: Bool) {
        super.init(contentRect: frame, styleMask: .borderless, backing: .buffered, defer: false)
        isReleasedWhenClosed = false
        level = .floating
        hidesOnDeactivate = false
        isOpaque = false
        backgroundColor = .clear
        hasShadow = interactive
        ignoresMouseEvents = !interactive
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        appearance = NSAppearance(named: .aqua)
    }
}

final class ScrollBorder: NSView {
    var clicked: ((CGPoint, Bool) -> Void)?
    private var pressed = false
    var armed = false {
        didSet {
            pressed = false
            window?.ignoresMouseEvents = !armed
            window?.invalidateCursorRects(for: self)
            needsDisplay = true
        }
    }
    override func draw(_ dirtyRect: NSRect) {
        NSGraphicsContext.current?.cgContext.clear(bounds)
        if armed {
            NSColor.black.withAlphaComponent(0.015).setFill()
            bounds.fill()
        }
        Glyph.tool(.select).color.setStroke()
        let path = NSBezierPath(rect: bounds.insetBy(dx: 1.5, dy: 1.5))
        path.lineWidth = 3
        path.stroke()
    }
    override func resetCursorRects() {
        if armed { addCursorRect(bounds, cursor: .pointingHand) }
    }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func mouseDown(with event: NSEvent) {
        pressed = armed && bounds.insetBy(dx: 3, dy: 3).contains(convert(event.locationInWindow, from: nil))
    }
    override func mouseUp(with event: NSEvent) {
        defer { pressed = false }
        guard pressed, armed, let window,
            bounds.insetBy(dx: 3, dy: 3).contains(convert(event.locationInWindow, from: nil))
        else { return }
        clicked?(window.convertPoint(toScreen: event.locationInWindow), event.modifierFlags.contains(.shift))
    }
}

final class ScrollControls: NSView {
    enum Action: Int { case toggle, save, preview, cancel, done }
    let status = NSTextField(wrappingLabelWithString: "")
    let start = NSButton()
    private var outputs = [IconButton]()
    var onAction: ((Action) -> Void)?
    func enableOutput() {
        for button in outputs {
            button.isEnabled = true
            button.alphaValue = 1
        }
    }

    override init(frame: CGRect) {
        super.init(frame: frame)
        appearance = NSAppearance(named: .aqua)
        status.frame = CGRect(x: 12, y: 40, width: frame.width - 24, height: 32)
        status.font = .systemFont(ofSize: 12)
        status.maximumNumberOfLines = 2
        status.lineBreakMode = .byTruncatingTail
        status.textColor = Style.rgb(0x334155)
        addSubview(status)
        let grip = NSImageView(frame: CGRect(x: 4, y: 10, width: 20, height: 24))
        grip.image = Glyph.grip.image(size: 20)
        addSubview(grip)
        start.frame = CGRect(x: 28, y: 7, width: frame.width - 205, height: 32)
        start.isBordered = false
        start.wantsLayer = true
        start.layer?.backgroundColor = Style.rgb(0xe8f2fa).cgColor
        start.layer?.cornerRadius = 6
        start.contentTintColor = Style.rgb(0x107863)
        start.font = .systemFont(ofSize: 13, weight: .semibold)
        start.target = self
        start.action = #selector(pressed)
        start.tag = Action.toggle.rawValue
        addSubview(start)
        let buttons: [(Action, Glyph, String)] = [
            (.save, .save, "Save"), (.preview, .preview, "ScrollPreviewAction"),
            (.cancel, .cancel, "Cancel"), (.done, .done, "Done"),
        ]
        for (index, spec) in buttons.enumerated() {
            let (action, glyph, key) = spec
            let b = IconButton(image: glyph.image(), target: self, action: #selector(pressed))
            b.frame = CGRect(x: frame.width - 165 + CGFloat(index * 40), y: 7, width: 34, height: 32)
            b.isBordered = false
            b.accent = glyph.color
            b.setAccessibilityLabel(tr(key))
            b.toolTip = tr(key)
            b.tag = action.rawValue
            addSubview(b)
            if action != .cancel { outputs.append(b) }
        }
        update("ScrollSelectedHint", "ScrollStart")
        for button in outputs {
            button.isEnabled = false
            button.alphaValue = 0.3
        }
    }
    required init?(coder: NSCoder) { fatalError() }
    func update(_ message: String, _ title: String) {
        status.stringValue = tr(message)
        status.toolTip = status.stringValue
        start.title = (title == "ScrollPause" ? "Ⅱ  " : "▶  ") + tr(title)
    }
    @objc private func pressed(_ sender: NSButton) {
        if let action = Action(rawValue: sender.tag) { onAction?(action) }
    }
    override func draw(_ dirtyRect: NSRect) {
        NSColor.white.setFill()
        NSBezierPath(roundedRect: bounds, xRadius: 10, yRadius: 10).fill()
    }
    override func mouseDown(with event: NSEvent) { window?.performDrag(with: event) }
}

// Quartz window bounds and wheel locations share a top-left display coordinate system.
struct ScrollTarget: Equatable {
    let point: CGPoint
    let window: CGWindowID
    let bounds: CGRect
    var isVisible: Bool { Self.at(point) == self }
    static func at(_ point: CGPoint) -> ScrollTarget? {
        guard
            let list = CGWindowListCopyWindowInfo(
                [.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
                as? [[String: Any]]
        else { return nil }
        for info in list {
            guard info[kCGWindowLayer as String] as? Int == 0,
                let raw = info[kCGWindowBounds as String] as? NSDictionary,
                let rect = CGRect(dictionaryRepresentation: raw), rect.contains(point),
                let id = info[kCGWindowNumber as String] as? CGWindowID
            else { continue }
            return ScrollTarget(point: point, window: id, bounds: rect)
        }
        return nil
    }
}
