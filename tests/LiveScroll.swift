import AppKit
import ScreenCaptureKit

@main @MainActor
struct LiveScroll {
    static func main() {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        Strings.load("en")
        Task {
            do { try await run() } catch { print(error) }
            exit(1)
        }
        app.run()
    }
    static func run() async throws {
        print(
            "Accessibility", AXIsProcessTrusted(), "post", CGPreflightPostEventAccess(), "record",
            CGPreflightScreenCaptureAccess())
        guard CGPreflightScreenCaptureAccess(), CommandLine.arguments.count >= 4,
            let id = UInt32(CommandLine.arguments[2])
        else { return }
        let content = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: true)
        guard let display = content.displays.first(where: { $0.displayID == CGMainDisplayID() }),
            let screen = NSScreen.screens.first,
            let fixture = content.windows.first(where: { $0.windowID == id }),
            fixture.owningApplication?.processID == Int32(CommandLine.arguments[1])
        else {
            print("Missing fixture")
            return
        }
        // Exclude both fixed 40-point bars and 10 points at each end of the messages.
        let rect = fixture.frame.insetBy(dx: 16, dy: 50)
        let point = CGPoint(x: rect.midX, y: rect.midY)
        guard ScrollTarget.at(point)?.window == id else {
            print("Fixture obscured")
            return
        }
        let scale = screen.backingScaleFactor
        let desktop = Desktop(
            screen: screen, displayID: display.displayID,
            filter: SCContentFilter(display: display, excludingWindows: []))
        let session = ScrollSession(desktop, rect.applying(CGAffineTransform(scaleX: scale, y: scale)))
        defer { session.stop() }
        NSApp.activate(ignoringOtherApps: true)
        session.start()
        for _ in 0..<50 {
            if session.stitcher.count > 0 || !session.controls.start.isEnabled { break }
            try await Task.sleep(for: .milliseconds(100))
        }
        print("Initial", session.stitcher.height, session.controls.status.stringValue)
        session.controls.start.performClick(nil)
        try await Task.sleep(for: .milliseconds(200))
        print("Armed", session.border.armed, session.controls.status.stringValue)
        let start = CommandLine.arguments[3]
        let outline = session.outline
        for type in [NSEvent.EventType.leftMouseDown, .leftMouseUp] {
            outline.sendEvent(
                NSEvent.mouseEvent(
                    with: type, location: CGPoint(x: outline.frame.width / 2, y: outline.frame.height / 2),
                    modifierFlags: start == "near" ? [.shift] : [], timestamp: ProcessInfo.processInfo.systemUptime,
                    windowNumber: outline.windowNumber, context: nil, eventNumber: 1, clickCount: 1,
                    pressure: 1)!)
        }
        guard session.target?.window == id else {
            print("Target failed", session.controls.status.stringValue)
            return
        }
        for _ in 0..<50 {
            try await Task.sleep(for: .milliseconds(500))
            print(
                session.stitcher.count, session.stitcher.height, session.pace.step,
                session.controls.status.stringValue)
            fflush(stdout)
            if !session.running { break }
        }
        if session.stitcher.image()?.height == Int((rect.height + (start == "near" ? 560 : 640)) * scale),
            session.controls.status.stringValue == tr(start == "top" ? "ScrollEnd" : "ScrollTop")
        {
            session.stop()
            print("PASS: live scrolling and stitched height")
            exit(0)
        }
    }
}
