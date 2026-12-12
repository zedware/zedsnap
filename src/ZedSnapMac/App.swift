import AppKit
import ScreenCaptureKit

@MainActor
struct Desktop {
    let screen: NSScreen
    let displayID: CGDirectDisplayID
    let filter: SCContentFilter
    func grab() async throws -> CGImage {
        let config = SCStreamConfiguration()
        config.width = Int(screen.frame.width * screen.backingScaleFactor)
        config.height = Int(screen.frame.height * screen.backingScaleFactor)
        config.showsCursor = false
        return try await SCScreenshotManager.captureImage(contentFilter: filter, configuration: config)
    }
}

#if !CAPTURE_TEST
    final class ReopenDelegate: NSObject, NSApplicationDelegate {
        func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
            Capture.start()
            return false
        }
    }

    #if !LIVE_SCROLL_TEST
    @main
    #endif
    @MainActor
    struct Capture {
        static let delegate = ReopenDelegate()
        static var windows = [Overlay]()
        static var busy = false
        static var tray: Tray?
        static var scrolling: ScrollSession?

        static func main() {
            if options.args.contains("--self-test") {
                for (language, expected) in [
                    ("en", "Numbered step"), ("zh-CN", "序号"), ("zh-Hant", "步驟編號"), ("ja", "番号付きマーカー"),
                ] {
                    Strings.load(language)
                    guard tr("Step") == expected else { exit(2) }
                }
                guard let test = bitmap(128, 128)?.makeImage(), mosaic(test, style: Style()) != nil else {
                    exit(2)
                }
                print("PASS: bundled locales and native mosaic library")
                exit(0)
            }
            if options.mode == "ocr" && options.ocr == nil { exit(2) }
            let app = NSApplication.shared
            app.delegate = delegate
            app.setActivationPolicy(.accessory)
            Strings.load(options.value("locale") ?? UserDefaults.standard.string(forKey: "language"))
            if options.resident { tray = Tray() }
            if let file = options.value("pin-image") {
                let origin = CGPoint(
                    x: Int(options.value("pin-x") ?? "") ?? 0,
                    y: Int(options.value("pin-y") ?? "") ?? 0)
                guard
                    let screen = NSScreen.screens.first(where: { $0.frame.contains(origin) })
                        ?? NSScreen.main,
                    let image = NSImage(contentsOfFile: file)?.cgImage(
                        forProposedRect: nil, context: nil, hints: nil)
                else { exit(2) }
                let pin = Pin(image, on: screen)
                if options.value("pin-x") != nil && options.value("pin-y") != nil {
                    pin.setFrameOrigin(origin)
                }
                pin.onClose = { exit(1) }
            } else if !options.resident || !options.args.contains("--tray") {
                start()
            }
            app.run()
        }

        static func start() {
            guard !busy else { return }
            busy = true
            Task {
                do {
                    try await Task.sleep(for: .milliseconds(options.delay))
                    if options.args.contains("--excel-export-only")
                        || options.args.contains("--route-targets")
                    {
                        if excelRange() { exit(0) }
                        if options.args.contains("--excel-export-only") { exit(2) }
                    }
                    guard CGPreflightScreenCaptureAccess() || CGRequestScreenCaptureAccess() else {
                        throw CaptureError(message: tr("Permission"))
                    }
                    let content = try await SCShareableContent.excludingDesktopWindows(
                        false, onScreenWindowsOnly: true)
                    let mouse = NSEvent.mouseLocation
                    for screen in NSScreen.screens {
                        guard
                            let id = screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")]
                                as? CGDirectDisplayID,
                            let display = content.displays.first(where: { $0.displayID == id })
                        else { continue }
                        let desktop = Desktop(
                            screen: screen, displayID: id,
                            filter: SCContentFilter(display: display, excludingWindows: []))
                        let image = try await desktop.grab()
                        let overlay = Overlay(
                            contentRect: screen.frame, styleMask: .borderless, backing: .buffered,
                            defer: false)
                        overlay.level = NSWindow.Level(rawValue: NSWindow.Level.statusBar.rawValue + 1)
                        overlay.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
                        let view = SelectionView(size: screen.frame.size, image: image) {
                            [weak overlay] crop in
                            guard let crop, let view = overlay?.contentView as? SelectionView else {
                                end(1)
                                return
                            }
                            output(crop, view.result, screen)
                        }
                        view.onBegin = { [weak overlay] in
                            for other in windows where other !== overlay {
                                (other.contentView as? SelectionView)?.resetSelection()
                            }
                        }
                        view.onScroll = { [weak view] area in
                            guard let view else { return }
                            beginScroll(desktop, area, view)
                        }
                        overlay.contentView = view
                        windows.append(overlay)
                    }
                    guard !windows.isEmpty else { throw CaptureError(message: tr("NoDisplay")) }
                    showWindows()
                    windows.first(where: { $0.frame.contains(mouse) })?.makeKey()
                } catch {
                    NSApp.activate(ignoringOtherApps: true)
                    warn(error.localizedDescription)
                    end(2)
                }
            }
        }

        static func showWindows() {
            NSApp.activate(ignoringOtherApps: true)
            windows.forEach { $0.orderFront(nil) }
            let selected = windows.first { ($0.contentView as? SelectionView)?.pixels != nil }
            (selected ?? windows.first)?.makeKey()
        }
        static func hideWindows() { windows.forEach { $0.orderOut(nil) } }
        static func end(_ code: Int32) {
            hideWindows()
            windows.removeAll()
            scrolling?.stop()
            scrolling = nil
            busy = false
            if !options.resident && Pin.openPins.isEmpty { exit(code) }
        }

        static func output(_ image: CGImage, _ action: Output, _ screen: NSScreen) {
            hideWindows()
            switch action {
            case .pin:
                let pin = Pin(image, on: screen)
                pin.onClose = { if !options.resident && Pin.openPins.isEmpty { exit(1) } }
                end(1)
            case .copy, .forward:
                if copyImage(image) { end(action == .forward ? 4 : 0) } else { showWindows() }
            case .save:
                if saveImage(image) { end(1) } else { showWindows() }
            case .ocr:
                guard let url = options.ocr else {
                    end(2)
                    return
                }
                do {
                    try image.png(to: url, exclusive: true)
                    end(3)
                } catch {
                    warn(error.localizedDescription)
                    showWindows()
                }
            }
        }

        static func excelRange() -> Bool {
            guard NSWorkspace.shared.frontmostApplication?.bundleIdentifier == "com.microsoft.Excel",
                options.mode != "ocr"
            else { return false }
            let board = NSPasteboard.general
            let before = board.changeCount
            let script = NSAppleScript(
                source: """
                    tell application "Microsoft Excel"
                        set chosenRange to selection
                        if class of chosenRange is not range then return
                        if (count of areas of chosenRange) is not 1 then return
                        if (count of cells of chosenRange) is 1 then set chosenRange to used range of active sheet
                        set pixelWidth to (width of chosenRange) * 2
                        set pixelHeight to (height of chosenRange) * 2
                        if pixelWidth ≤ 0 or pixelHeight ≤ 0 or pixelHeight > 30000 then return
                        if pixelWidth * pixelHeight > 24000000 then return
                        copy picture chosenRange appearance screen format bitmap
                    end tell
                    """)
            var error: NSDictionary?
            script?.executeAndReturnError(&error)
            return error == nil && board.changeCount != before
                && board.canReadObject(forClasses: [NSImage.self], options: nil)
        }

        struct CaptureError: LocalizedError {
            let message: String
            var errorDescription: String? { message }
        }
    }
#endif
