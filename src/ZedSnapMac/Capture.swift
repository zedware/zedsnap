import AppKit
import ScreenCaptureKit

final class Overlay: NSWindow {
    override var canBecomeKey: Bool { true }
    override func sendEvent(_ event: NSEvent) {
        if event.type == .keyDown, let selection = contentView as? SelectionView {
            if event.keyCode == 53 { selection.cancelCapture(); return }
            if event.keyCode == 36 || event.keyCode == 76 ||
                (event.modifierFlags.contains(.command) && event.charactersIgnoringModifiers == "c") {
                selection.copySelection()
                return
            }
        }
        super.sendEvent(event)
    }
}

final class SelectionView: NSView {
    private let finish: (CGImage?) -> Void
    let frameImage: CGImage
    let preview: NSImage
    private let actions = NSStackView()
    private var selectedPixels: CGRect?
    var start: CGPoint?
    var end = CGPoint.zero
    override var isFlipped: Bool { true }

    init(size: CGSize, image: CGImage, finish: @escaping (CGImage?) -> Void) {
        self.finish = finish
        frameImage = image
        preview = NSImage(cgImage: image, size: size)
        super.init(frame: CGRect(origin: .zero, size: size))
        actions.orientation = .horizontal
        actions.spacing = 6
        actions.edgeInsets = NSEdgeInsets(top: 6, left: 8, bottom: 6, right: 8)
        actions.wantsLayer = true
        actions.layer?.backgroundColor = NSColor(white: 0.12, alpha: 0.96).cgColor
        actions.layer?.cornerRadius = 9
        actions.appearance = NSAppearance(named: .darkAqua)
        actions.addArrangedSubview(NSButton(title: "Cancel  Esc", target: self, action: #selector(cancelCapture)))
        actions.addArrangedSubview(NSButton(title: "Copy  ↵", target: self, action: #selector(copySelection)))
        actions.isHidden = true
        addSubview(actions)
    }
    required init?(coder: NSCoder) { fatalError() }

    override func resetCursorRects() { addCursorRect(bounds, cursor: .crosshair) }

    override func draw(_ dirtyRect: NSRect) {
        preview.draw(in: bounds, from: .zero, operation: .copy, fraction: 1,
                     respectFlipped: true, hints: nil)
        let shade = NSBezierPath(rect: bounds)
        shade.windingRule = .evenOdd
        var region = CGRect.zero
        if let start {
            region = CGRect(x: start.x, y: start.y, width: end.x - start.x,
                            height: end.y - start.y).standardized.intersection(bounds)
            if !region.isEmpty { shade.appendRect(region) }
        }
        NSColor.black.withAlphaComponent(0.38).setFill()
        shade.fill()
        if !region.isEmpty {
            NSColor.white.setStroke()
            NSBezierPath(rect: region).stroke()
        }
    }

    override func mouseDown(with event: NSEvent) {
        selectedPixels = nil
        actions.isHidden = true
        end = convert(event.locationInWindow, from: nil)
        start = end
        needsDisplay = true
    }

    override func mouseDragged(with event: NSEvent) {
        end = convert(event.locationInWindow, from: nil)
        needsDisplay = true
    }

    override func mouseUp(with event: NSEvent) {
        end = convert(event.locationInWindow, from: nil)
        needsDisplay = true
        let size = CGSize(width: frameImage.width, height: frameImage.height)
        guard let start, let rect = pixelRect(from: start, to: end, view: bounds.size, image: size)
            else { self.start = nil; return }
        selectedPixels = rect

        let bar = actions.fittingSize
        let margin: CGFloat = 8
        let x = min(max(start.x, end.x) - bar.width, bounds.width - bar.width - margin)
        let below = max(start.y, end.y) + margin
        let above = min(start.y, end.y) - bar.height - margin
        let y = below + bar.height + margin <= bounds.height ? below :
            (above >= margin ? above : bounds.height - bar.height - margin)
        actions.frame = CGRect(origin: CGPoint(x: max(margin, x), y: y), size: bar)
        actions.isHidden = false
    }

    @objc func cancelCapture() { finish(nil) }

    @objc func copySelection() {
        guard let rect = selectedPixels else { return }
        guard let crop = frameImage.cropping(to: rect) else { exit(2) }
        finish(crop)
    }

    override func rightMouseDown(with event: NSEvent) { cancelCapture() }
}

#if !CAPTURE_TEST
@main
@MainActor
struct Capture {
    private static var window: Overlay?
    static func main() {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        Task {
            do {
                guard CGPreflightScreenCaptureAccess() || CGRequestScreenCaptureAccess() else {
                    throw CaptureError.permission
                }
                let mouse = NSEvent.mouseLocation
                let content = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: true)
                guard let screen = NSScreen.screens.first(where: { $0.frame.contains(mouse) }),
                      let id = screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? CGDirectDisplayID,
                      let display = content.displays.first(where: { $0.displayID == id }) else {
                    throw CaptureError.display
                }
                let config = SCStreamConfiguration()
                config.width = Int(screen.frame.width * screen.backingScaleFactor)
                config.height = Int(screen.frame.height * screen.backingScaleFactor)
                config.showsCursor = false
                let filter = SCContentFilter(display: display, excludingWindows: [])
                let image = try await SCScreenshotManager.captureImage(contentFilter: filter, configuration: config)
                let overlay = Overlay(contentRect: screen.frame, styleMask: .borderless,
                                      backing: .buffered, defer: false)
                window = overlay
                overlay.level = .screenSaver
                overlay.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
                overlay.contentView = SelectionView(size: screen.frame.size, image: image) { crop in
                    guard let crop else { exit(1) }
                    let result = NSImage(cgImage: crop, size: CGSize(width: crop.width, height: crop.height))
                    NSPasteboard.general.clearContents()
                    exit(NSPasteboard.general.writeObjects([result]) ? 0 : 2)
                }
                app.activate(ignoringOtherApps: true)
                overlay.makeKeyAndOrderFront(nil)
            } catch {
                let alert = NSAlert()
                alert.messageText = "ZedSnap couldn’t capture the screen"
                alert.informativeText = error.localizedDescription
                app.activate(ignoringOtherApps: true)
                alert.runModal()
                exit(2)
            }
        }
        app.run()
    }

    enum CaptureError: LocalizedError {
        case permission, display
        var errorDescription: String? {
            switch self {
            case .permission: return "Allow screen recording in System Settings → Privacy & Security, then reopen ZedSnap."
            case .display: return "Move the pointer onto a connected display and reopen ZedSnap."
            }
        }
    }
}
#endif
