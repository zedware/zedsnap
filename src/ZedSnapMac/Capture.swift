import AppKit
import ScreenCaptureKit

private final class Overlay: NSWindow {
    override var canBecomeKey: Bool { true }
    override func keyDown(with event: NSEvent) {
        if event.keyCode == 53 { exit(1) }
    }
}

private final class SelectionView: NSView {
    let frameImage: CGImage
    let preview: NSImage
    var start: CGPoint?
    var end = CGPoint.zero
    override var isFlipped: Bool { true }

    init(size: CGSize, image: CGImage) {
        frameImage = image
        preview = NSImage(cgImage: image, size: size)
        super.init(frame: CGRect(origin: .zero, size: size))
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
        end = convert(event.locationInWindow, from: nil)
        start = end
        needsDisplay = true
    }

    override func mouseDragged(with event: NSEvent) {
        end = convert(event.locationInWindow, from: nil)
        needsDisplay = true
    }

    override func mouseUp(with event: NSEvent) {
        defer { start = nil; needsDisplay = true }
        let size = CGSize(width: frameImage.width, height: frameImage.height)
        guard let start, let rect = pixelRect(from: start, to: convert(event.locationInWindow, from: nil),
                                               view: bounds.size, image: size) else { return }
        guard let crop = frameImage.cropping(to: rect) else { exit(2) }
        let image = NSImage(cgImage: crop, size: rect.size)
        NSPasteboard.general.clearContents()
        exit(NSPasteboard.general.writeObjects([image]) ? 0 : 2)
    }

    override func rightMouseDown(with event: NSEvent) { exit(1) }
}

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
                overlay.contentView = SelectionView(size: screen.frame.size, image: image)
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
