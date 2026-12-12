import AppKit
import UniformTypeIdentifiers

extension CGImage {
    var native: NSImage { NSImage(cgImage: self, size: CGSize(width: width, height: height)) }
    func png(to url: URL, exclusive: Bool) throws {
        guard let bytes = NSBitmapImageRep(cgImage: self).representation(using: .png, properties: [:]) else {
            throw CocoaError(.fileWriteUnknown)
        }
        try bytes.write(to: url, options: exclusive ? .withoutOverwriting : .atomic)
    }
}

@MainActor
func warn(_ text: String) {
    let alert = NSAlert()
    alert.messageText = "ZedSnap"
    alert.informativeText = text
    alert.runModal()
}

@MainActor
func copyImage(_ image: CGImage) -> Bool {
    NSPasteboard.general.clearContents()
    guard NSPasteboard.general.writeObjects([image.native]) else {
        warn(tr("ClipboardUnavailable"))
        return false
    }
    return true
}

@MainActor
func saveImage(_ image: CGImage) -> Bool {
    let panel = NSSavePanel()
    panel.allowedContentTypes = [.png, .jpeg]
    let date = DateFormatter()
    date.dateFormat = "yyyyMMdd_HHmmss"
    panel.nameFieldStringValue = "ZedSnap_" + date.string(from: Date()) + ".png"
    panel.isExtensionHidden = false
    guard panel.runModal() == .OK, let url = panel.url else { return false }
    do {
        if ["jpg", "jpeg"].contains(url.pathExtension.lowercased()) {
            guard
                let data = NSBitmapImageRep(cgImage: image).representation(
                    using: .jpeg, properties: [.compressionFactor: 0.96])
            else { throw CocoaError(.fileWriteUnknown) }
            try data.write(to: url, options: .atomic)
        } else {
            try image.png(to: url, exclusive: false)
        }
        return true
    } catch {
        warn(error.localizedDescription)
        return false
    }
}

final class PinCloseButton: NSButton {
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func draw(_ dirtyRect: NSRect) {
        NSColor.white.setFill()
        NSBezierPath(ovalIn: bounds).fill()
        Glyph.cancel.image(size: bounds.width).draw(in: bounds)
    }
}

final class PinSurface: NSView {
    let closeButton = PinCloseButton()
    let picture = NSImageView()

    init(image: CGImage) {
        super.init(frame: CGRect(x: 0, y: 0, width: 100, height: 100))
        picture.image = image.native
        picture.imageScaling = .scaleProportionallyUpOrDown
        picture.frame = bounds
        picture.autoresizingMask = [.width, .height]
        addSubview(picture)
        closeButton.title = ""
        closeButton.setAccessibilityLabel(tr("ClosePin"))
        closeButton.toolTip = tr("PinClose")
        closeButton.isBordered = false
        closeButton.isHidden = true
        addSubview(closeButton)
        addTrackingArea(
            NSTrackingArea(
                rect: .zero,
                options: [
                    .activeAlways, .inVisibleRect, .mouseEnteredAndExited, .mouseMoved,
                    .enabledDuringMouseDrag,
                ], owner: self, userInfo: nil))
    }
    required init?(coder: NSCoder) { fatalError() }
    override func layout() {
        super.layout()
        let side = min(24, bounds.width, bounds.height)
        closeButton.frame = CGRect(
            x: max(0, bounds.width - side - 4), y: max(0, bounds.height - side - 4), width: side, height: side
        )
    }
    func updateHover(_ location: CGPoint) {
        closeButton.isHidden = !bounds.contains(location)
    }
    override func mouseEntered(with event: NSEvent) {
        updateHover(convert(event.locationInWindow, from: nil))
    }
    override func mouseMoved(with event: NSEvent) { updateHover(convert(event.locationInWindow, from: nil)) }
    override func mouseExited(with event: NSEvent) { closeButton.isHidden = true }
}

final class Pin: NSPanel {
    static var openPins = [Pin]()
    let original: CGImage
    private let surface: PinSurface
    private var zoom: CGFloat = 1
    private var hoverTimer: Timer?
    var onClose: (() -> Void)?

    init(_ image: CGImage, on screen: NSScreen) {
        original = image
        surface = PinSurface(image: image)
        super.init(
            contentRect: CGRect(x: 0, y: 0, width: 100, height: 100),
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered, defer: false)
        isReleasedWhenClosed = false
        level = .floating
        isFloatingPanel = true
        hidesOnDeactivate = false
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        acceptsMouseMovedEvents = true
        contentView = surface
        surface.closeButton.target = self
        surface.closeButton.action = #selector(closePin)
        let area = screen.visibleFrame
        let scale = screen.backingScaleFactor
        let factor = min(
            1, 0.6 * area.width * scale / CGFloat(image.width),
            0.6 * area.height * scale / CGFloat(image.height))
        resize(factor, screen, CGPoint(x: area.midX, y: area.midY))
        Pin.openPins.append(self)
        orderFrontRegardless()
        // A floating pin may move under a stationary pointer, or be shown while
        // another app is active. In those cases AppKit can omit enter/exit events.
        let timer = Timer(
            timeInterval: 0.1, target: self, selector: #selector(updateHover), userInfo: nil, repeats: true)
        hoverTimer = timer
        RunLoop.main.add(timer, forMode: .common)
        updateHover()
    }

    private func resize(_ factor: CGFloat, _ screen: NSScreen, _ center: CGPoint) {
        zoom = factor
        let size = CGSize(
            width: CGFloat(original.width) * zoom / screen.backingScaleFactor,
            height: CGFloat(original.height) * zoom / screen.backingScaleFactor)
        setFrame(
            CGRect(
                x: center.x - size.width / 2, y: center.y - size.height / 2, width: size.width,
                height: size.height), display: true)
    }
    @objc private func updateHover() {
        surface.layoutSubtreeIfNeeded()
        surface.updateHover(surface.convert(mouseLocationOutsideOfEventStream, from: nil))
    }
    @objc func closePin() {
        hoverTimer?.invalidate()
        hoverTimer = nil
        orderOut(nil)
        Pin.openPins.removeAll { $0 === self }
        close()
        onClose?()
    }
    override func sendEvent(_ event: NSEvent) {
        let center = CGPoint(x: frame.midX, y: frame.midY)
        if event.type == .scrollWheel, let screen {
            resize(max(0.01, min(8, zoom * exp(event.scrollingDeltaY * 0.025))), screen, center)
            updateHover()
        } else if event.type == .rightMouseDown, let screen {
            let menu = NSMenu()
            menu.addItem(ActionItem(tr("PinCopy")) { _ = copyImage(self.original) })
            menu.addItem(ActionItem(tr("PinSaveAs")) { _ = saveImage(self.original) })
            menu.addItem(ActionItem(tr("PinOriginalSize")) { self.resize(1, screen, center) })
            menu.addItem(ActionItem(tr("PinClose")) { self.closePin() })
            menu.addItem(ActionItem(tr("PinCloseAll")) { for pin in Pin.openPins { pin.closePin() } })
            NSMenu.popUpContextMenu(menu, with: event, for: contentView!)
        } else if event.type == .leftMouseDown
            && (surface.closeButton.isHidden
                || !surface.closeButton.frame.contains(surface.convert(event.locationInWindow, from: nil)))
        {
            performDrag(with: event)
            updateHover()
        } else {
            super.sendEvent(event)
        }
    }
}
