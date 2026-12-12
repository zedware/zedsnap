import AppKit
import ScreenCaptureKit

final class Stitcher {
    enum Status { case added, unchanged, mismatch, limit }
    private var previous: CGContext?
    private var rows = Data()
    private(set) var count = 0
    private(set) var height = 0

    func append(_ image: CGImage) -> Status {
        let width = image.width
        let h = image.height
        guard width >= 80, h >= 100, h <= 30000, width <= 24_000_000 / h else { return .limit }
        guard let frame = bitmap(width, h), let data = frame.data else { return .limit }
        frame.draw(image, in: CGRect(x: 0, y: 0, width: width, height: h))
        var shift = h
        if let previous {
            guard previous.width == width, previous.height == h else { return .mismatch }
            shift = Int(
                zed_scroll_shift(
                    previous.data?.assumingMemoryBound(to: UInt8.self),
                    data.assumingMemoryBound(to: UInt8.self), width * h * 4, UInt32(width), UInt32(h)))
            if shift < 0 { return .mismatch }
            if shift == 0 { return .unchanged }
        }
        guard count < 512, height + shift <= 30000, width * (height + shift) <= 24_000_000 else {
            return .limit
        }
        rows.append(
            data.advanced(by: (h - shift) * width * 4).assumingMemoryBound(to: UInt8.self),
            count: shift * width * 4)
        height += shift
        count += 1
        previous = frame
        return .added
    }

    func image() -> CGImage? {
        guard let width = previous?.width, let context = bitmap(width, height), let ptr = context.data else {
            return nil
        }
        rows.copyBytes(to: ptr.assumingMemoryBound(to: UInt8.self), count: rows.count)
        return context.makeImage()
    }
}

#if !CAPTURE_TEST
    extension Capture {
        static func beginScroll(_ desktop: Desktop, _ area: CGRect, _ view: SelectionView) {
            guard area.width >= 80, area.height >= 100 else {
                hideWindows()
                warn(tr("ScrollSmall"))
                showWindows()
                return
            }
            guard area.width * area.height <= 24_000_000 else {
                hideWindows()
                warn(tr("ScrollLimit"))
                showWindows()
                return
            }
            if !view.marks.isEmpty {
                let alert = NSAlert()
                alert.messageText = tr("ScrollAnnotations")
                alert.addButton(withTitle: tr("Scroll"))
                alert.addButton(withTitle: tr("Cancel"))
                alert.window.level = .screenSaver
                guard alert.runModal() == .alertFirstButtonReturn else { return }
            }
            hideWindows()
            let session = ScrollSession(desktop, area)
            scrolling = session
            session.start()
        }
    }

    @MainActor
    final class ScrollSession: NSObject {
        let desktop: Desktop
        let area: CGRect
        let stitcher = Stitcher()
        let panel = NSPanel(
            contentRect: CGRect(x: 0, y: 0, width: 440, height: 178),
            styleMask: [.titled, .utilityWindow], backing: .buffered, defer: false)
        let status = NSTextField(wrappingLabelWithString: "")
        let preview = NSImageView()
        let auto = NSButton()
        var task: Task<Void, Never>?
        var running = false
        var unchanged = 0
        var step: Int32
        var target: CGPoint
        var previewPanel: NSPanel?

        init(_ desktop: Desktop, _ area: CGRect) {
            self.desktop = desktop
            self.area = area
            let scale = desktop.screen.backingScaleFactor
            step = Int32(area.height / scale / 4)
            let origin = CGDisplayBounds(desktop.displayID).origin
            target = CGPoint(x: origin.x + area.midX / scale, y: origin.y + area.midY / scale)
            super.init()
            panel.title = tr("Scroll")
            panel.level = .floating
            panel.hidesOnDeactivate = false
            panel.isReleasedWhenClosed = false
            panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
            let screen = desktop.screen.visibleFrame
            panel.setFrameOrigin(
                CGPoint(
                    x: area.midX / scale > screen.width / 2 ? screen.minX + 10 : screen.maxX - 450,
                    y: screen.maxY - 225))
            let stack = NSStackView()
            stack.orientation = .vertical
            stack.frame = CGRect(x: 12, y: 10, width: 416, height: 158)
            stack.spacing = 6
            status.preferredMaxLayoutWidth = 410
            status.stringValue = tr("ScrollReady")
            stack.addArrangedSubview(status)
            preview.imageScaling = .scaleProportionallyUpOrDown
            preview.heightAnchor.constraint(equalToConstant: 62).isActive = true
            preview.widthAnchor.constraint(equalToConstant: 400).isActive = true
            stack.addArrangedSubview(preview)
            let buttons = NSStackView()
            auto.title = tr("ScrollStart")
            auto.target = self
            auto.action = #selector(toggle)
            auto.bezelStyle = .rounded
            auto.keyEquivalent = " "
            buttons.addArrangedSubview(auto)
            for (key, action, shortcut) in [
                ("ScrollBack", #selector(back), "\u{1b}"), ("ScrollFinish", #selector(review), "\r"),
            ] {
                let button = NSButton(title: tr(key), target: self, action: action)
                button.keyEquivalent = shortcut
                buttons.addArrangedSubview(button)
            }
            stack.addArrangedSubview(buttons)
            panel.contentView?.addSubview(stack)
        }

        func start() {
            panel.makeKeyAndOrderFront(nil)
            task = Task { [weak self] in
                do {
                    let content = try await SCShareableContent.excludingDesktopWindows(
                        false, onScreenWindowsOnly: true)
                    guard let self else { return }
                    guard
                        let display = content.displays.first(where: { $0.displayID == self.desktop.displayID }
                        )
                    else {
                        self.pause(tr("NoDisplay"))
                        return
                    }
                    let ours = content.applications.filter {
                        $0.processID == ProcessInfo.processInfo.processIdentifier
                    }
                    let source = Desktop(
                        screen: self.desktop.screen, displayID: self.desktop.displayID,
                        filter: SCContentFilter(
                            display: display, excludingApplications: ours, exceptingWindows: []))
                    while !Task.isCancelled {
                        let shot = try await source.grab()
                        guard !Task.isCancelled else { return }
                        guard let crop = shot.cropping(to: self.area), crop.width == Int(self.area.width),
                            crop.height == Int(self.area.height)
                        else {
                            self.pause(tr("ScrollTarget"))
                            return
                        }
                        self.accept(crop)
                        if self.running {
                            guard NSScreen.screens.contains(self.desktop.screen) else {
                                self.pause(tr("NoDisplay"))
                                return
                            }
                            let event = CGEvent(
                                scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 1,
                                wheel1: -self.step, wheel2: 0, wheel3: 0)
                            event?.location = self.target
                            event?.post(tap: .cghidEventTap)
                        }
                        try await Task.sleep(for: .milliseconds(self.running ? 530 : 350))
                    }
                } catch {
                    if !Task.isCancelled { self?.pause(error.localizedDescription) }
                }
            }
        }
        func accept(_ image: CGImage) {
            switch stitcher.append(image) {
            case .added:
                unchanged = 0
                preview.image = stitcher.image()?.native
                status.stringValue =
                    "\(image.width) × \(stitcher.height)   " + tr(running ? "ScrollRunning" : "ScrollReady")
            case .unchanged:
                unchanged += 1
                if running && unchanged >= 3 { pause(tr("ScrollEnd")) }
            case .mismatch:
                if running {
                    running = false
                    step = max(8, step / 2)
                }
                pause(tr("ScrollMismatch"))
            case .limit:
                pause(tr("ScrollLimit"))
                task?.cancel()
            }
        }
        func pause(_ reason: String) {
            running = false
            auto.title = tr("ScrollContinue")
            status.stringValue = reason
        }
        @objc func toggle() {
            if running {
                pause(tr("ScrollStopped"))
                return
            }
            guard AXIsProcessTrusted() else {
                pause(tr("Accessibility") + " " + tr("ScrollReady"))
                return
            }
            unchanged = 0
            running = true
            auto.title = tr("ScrollPause")
        }
        func stop() {
            running = false
            task?.cancel()
            panel.orderOut(nil)
            previewPanel?.orderOut(nil)
        }
        @objc func back() {
            stop()
            Capture.scrolling = nil
            Capture.showWindows()
        }
        @objc func review() {
            guard let image = stitcher.image() else { return }
            stop()
            let visible = desktop.screen.visibleFrame
            let size = CGSize(width: min(900, visible.width * 0.8), height: visible.height * 0.8)
            let window = NSPanel(
                contentRect: CGRect(origin: .zero, size: size), styleMask: [.titled], backing: .buffered,
                defer: false)
            previewPanel = window
            window.title = tr("ScrollPreview") + " — \(image.width) × \(image.height)"
            window.isReleasedWhenClosed = false
            let scroll = NSScrollView(frame: CGRect(x: 0, y: 48, width: size.width, height: size.height - 48))
            scroll.hasVerticalScroller = true
            scroll.hasHorizontalScroller = true
            scroll.allowsMagnification = true
            scroll.minMagnification = 1
            scroll.maxMagnification = 8
            let ratio = min(1, (size.width - 20) / CGFloat(image.width))
            let full = NSImageView(
                frame: CGRect(
                    x: 0, y: 0, width: CGFloat(image.width) * ratio, height: CGFloat(image.height) * ratio))
            full.image = image.native
            full.imageScaling = .scaleProportionallyUpOrDown
            scroll.documentView = full
            full.scroll(NSPoint(x: 0, y: full.frame.height))
            window.contentView?.addSubview(scroll)
            let buttons = NSStackView()
            buttons.frame = CGRect(x: 0, y: 6, width: size.width, height: 36)
            for (key, action, shortcut) in [
                ("ScrollBack", #selector(back), "\u{1b}"), ("Save", #selector(save), "s"),
                ("PinCopy", #selector(copyResult), "\r"),
            ] {
                let button = NSButton(title: tr(key), target: self, action: action)
                button.keyEquivalent = shortcut
                buttons.addArrangedSubview(button)
            }
            window.contentView?.addSubview(buttons)
            window.setFrameOrigin(
                CGPoint(x: visible.midX - size.width / 2, y: visible.midY - size.height / 2))
            NSApp.activate(ignoringOtherApps: true)
            window.makeKeyAndOrderFront(nil)
        }
        @objc func save() { if let image = stitcher.image(), saveImage(image) { Capture.end(1) } }
        @objc func copyResult() { if let image = stitcher.image(), copyImage(image) { Capture.end(0) } }
    }
#endif
