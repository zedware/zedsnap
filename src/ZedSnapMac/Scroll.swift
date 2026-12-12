import AppKit
import ScreenCaptureKit

final class Stitcher {
    enum Status { case added, unchanged, mismatch, limit }
    private var previous: CGContext?
    private var segments = [Data]()
    private(set) var count = 0
    private(set) var height = 0
    private(set) var upward = false

    // Once two frames have joined, the last accepted frame fixes the growing edge.
    func setUpward(_ value: Bool) {
        if count <= 1 { upward = value }
    }

    func append(_ image: CGImage) -> Status {
        let width = image.width
        let h = image.height
        guard width >= 80, h >= 100, h <= 30000, width <= 24_000_000 / h else { return .limit }
        guard let frame = bitmap(width, h), let data = frame.data else { return .limit }
        frame.draw(image, in: CGRect(x: 0, y: 0, width: width, height: h))
        var shift = h
        if let previous {
            guard previous.width == width, previous.height == h else { return .mismatch }
            let old = previous.data?.assumingMemoryBound(to: UInt8.self)
            let new = data.assumingMemoryBound(to: UInt8.self)
            shift = Int(
                zed_scroll_shift(
                    upward ? new : old, upward ? old : new, width * h * 4, UInt32(width), UInt32(h)))
            if shift < 0 { return .mismatch }
            if shift == 0 { return .unchanged }
        }
        guard count < 512, height + shift <= 30000, width * (height + shift) <= 24_000_000 else {
            return .limit
        }
        let offset = upward ? 0 : (h - shift) * width * 4
        segments.append(Data(bytes: data.advanced(by: offset), count: shift * width * 4))
        height += shift
        count += 1
        previous = frame
        return .added
    }

    func image() -> CGImage? {
        guard let width = previous?.width, let context = bitmap(width, height), let ptr = context.data else {
            return nil
        }
        var destination = ptr.assumingMemoryBound(to: UInt8.self)
        for index in segments.indices {
            let segment = segments[upward ? segments.count - 1 - index : index]
            segment.copyBytes(to: destination, count: segment.count)
            destination += segment.count
        }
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
        let layout: ScrollLayout
        let panel: ScrollPanel
        let outline: ScrollPanel
        let border: ScrollBorder
        let controls: ScrollControls
        let thumbnail = ScrollPanel(frame: .zero, interactive: false)
        let dimensions = NSTextField(labelWithString: "")
        let preview = NSImageView()
        var previewPanel: NSPanel?
        var task: Task<Void, Never>?
        var pace = ScrollPace()
        var target: ScrollTarget?
        var running = false
        var sentWheel = false
        var pending: ScrollControls.Action?
        var generation = 0

        init(_ desktop: Desktop, _ area: CGRect) {
            self.desktop = desktop
            self.area = area
            let screen = desktop.screen
            layout = ScrollLayout(
                area: area, display: screen.frame, scale: screen.backingScaleFactor, work: screen.visibleFrame
            )
            panel = ScrollPanel(frame: layout.controls, interactive: true)
            controls = ScrollControls(frame: CGRect(origin: .zero, size: layout.controls.size))
            outline = ScrollPanel(frame: layout.region.insetBy(dx: -3, dy: -3), interactive: false)
            border = ScrollBorder(frame: CGRect(origin: .zero, size: outline.frame.size))
            super.init()
            outline.contentView = border
            panel.contentView = controls
            controls.onAction = { [weak self] action in self?.handle(action) }
            panel.shortcut = { [weak self] code in
                self?.handle(code == 49 ? .toggle : code == 53 ? .cancel : .done)
            }
            outline.shortcut = panel.shortcut
            border.clicked = { [weak self] point, upward in self?.begin(at: point, upward: upward) }
            thumbnail.backgroundColor = .white
            thumbnail.hasShadow = true
            dimensions.alignment = .center
            dimensions.font = .monospacedDigitSystemFont(ofSize: 12, weight: .medium)
            preview.imageScaling = .scaleProportionallyUpOrDown
            thumbnail.contentView?.addSubview(dimensions)
            thumbnail.contentView?.addSubview(preview)
        }

        func showThumbnail() {
            guard let box = layout.thumbnail, !box.intersects(panel.frame), let image = stitcher.image()
            else {
                thumbnail.orderOut(nil)
                return
            }
            let ratio = min((box.width - 8) / area.width, (box.height - 30) / CGFloat(image.height), 1)
            let width = ceil(area.width * ratio)
            let height = ceil(CGFloat(image.height) * ratio)
            let w = max(112, width + 8)
            thumbnail.setFrame(
                CGRect(x: box.minX, y: box.maxY - height - 30, width: w, height: height + 30), display: false)
            dimensions.frame = CGRect(x: 0, y: height + 6, width: w, height: 20)
            dimensions.stringValue = "\(image.width) × \(image.height)"
            preview.frame = CGRect(x: (w - width) / 2, y: 4, width: width, height: height)
            preview.image = image.native
            thumbnail.orderFrontRegardless()
        }

        func start() {
            outline.orderFrontRegardless()
            panel.makeKeyAndOrderFront(nil)
            if stitcher.count > 0 { showThumbnail() }
            generation += 1
            let session = generation
            task = Task { [weak self] in
                do {
                    // Newly ordered floating panels can be absent from the on-screen
                    // list. Include off-screen windows to find our app for exclusion.
                    let content = try await SCShareableContent.excludingDesktopWindows(
                        false, onScreenWindowsOnly: false)
                    guard let self, !Task.isCancelled, session == self.generation else { return }
                    guard
                        let display = content.displays.first(where: { $0.displayID == self.desktop.displayID }
                        )
                    else {
                        self.fail(tr("NoDisplay"))
                        return
                    }
                    let ours = content.applications.filter {
                        $0.processID == ProcessInfo.processInfo.processIdentifier
                    }
                    guard !ours.isEmpty else {
                        self.fail(tr("ScrollTarget"))
                        return
                    }
                    let source = Desktop(
                        screen: self.desktop.screen, displayID: self.desktop.displayID,
                        filter: SCContentFilter(
                            display: display, excludingApplications: ours, exceptingWindows: []))
                    while !Task.isCancelled && session == self.generation {
                        if self.border.armed {
                            try await Task.sleep(for: .milliseconds(80))
                            continue
                        }
                        let shot = try await source.grab()
                        guard !Task.isCancelled, session == self.generation else { return }
                        if self.border.armed { continue }
                        guard let crop = shot.cropping(to: self.area), crop.width == Int(self.area.width),
                            crop.height == Int(self.area.height)
                        else {
                            self.fail(tr("ScrollTarget"))
                            return
                        }
                        if let target = self.target, !target.isVisible {
                            self.sentWheel = false
                            self.pause("ScrollPaused")
                        } else {
                            self.accept(crop)
                        }
                        if let output = self.pending {
                            self.complete(output)
                            return
                        }
                        if self.running, let target = self.target {
                            guard
                                let event = CGEvent(
                                    scrollWheelEvent2Source: nil, units: .pixel, wheelCount: 1,
                                    wheel1: self.stitcher.upward ? self.pace.step : -self.pace.step,
                                    wheel2: 0, wheel3: 0)
                            else {
                                self.fail(tr("ScrollSendFailed"))
                                return
                            }
                            // Shift-click selects direction, not horizontal wheel scrolling.
                            event.flags = []
                            event.location = target.point
                            event.post(tap: .cghidEventTap)
                            self.sentWheel = true
                        }
                        try await Task.sleep(for: .milliseconds(self.running ? 480 : 300))
                    }
                } catch {
                    if !Task.isCancelled { self?.fail(error.localizedDescription) }
                }
            }
        }

        func accept(_ image: CGImage) {
            let oldHeight = stitcher.height
            let requested = sentWheel
            sentWheel = false
            switch stitcher.append(image) {
            case .added:
                if requested { pace.observe(rows: stitcher.height - oldHeight, frameHeight: image.height) }
                controls.enableOutput()
                showThumbnail()
                if running {
                    controls.update(stitcher.upward ? "ScrollUp" : "ScrollRunning", "ScrollPause")
                } else if stitcher.count > 1 {
                    controls.update("ScrollReady", "ScrollContinue")
                }
            case .unchanged:
                if requested {
                    pace.observe(rows: 0, frameHeight: image.height)
                    guard running, pace.misses >= 3 else { return }
                    if stitcher.count > 1 {
                        pause(stitcher.upward ? "ScrollTop" : "ScrollEnd")
                    } else if !stitcher.upward {
                        // Chat panes often open at the latest message. Probe upward once.
                        stitcher.setUpward(true)
                        pace = ScrollPace()
                        controls.update("ScrollUp", "ScrollPause")
                    } else {
                        stitcher.setUpward(false)
                        pause("ScrollNoMovementHint")
                    }
                }
            case .mismatch: pause("ScrollMismatchHint")
            case .limit: fail(tr("ScrollLimitHint"))
            }
        }

        func pause(_ message: String) {
            running = false
            border.armed = false
            controls.update(message, "ScrollContinue")
        }
        func fail(_ message: String) {
            pause(message)
            controls.start.isEnabled = false
            task?.cancel()
            task = nil
            if let output = pending { complete(output) }
        }
        func handle(_ action: ScrollControls.Action) {
            if action == .cancel {
                back()
                return
            }
            guard pending == nil else { return }
            if action == .toggle {
                guard controls.start.isEnabled else { return }
                if running || border.armed {
                    pause("ScrollStopped")
                    return
                }
                guard AXIsProcessTrusted() else {
                    pause(tr("Accessibility") + " " + tr("ScrollReady"))
                    return
                }
                border.armed = true
                controls.update(stitcher.count <= 1 ? "ScrollDirection" : "ScrollArm", "ScrollArmed")
                return
            }
            guard stitcher.count > 0 else { return }
            pause("ScrollWaiting")
            // Include the last manual or automatic scroll before taking a snapshot.
            if task != nil { pending = action } else { complete(action) }
        }
        func begin(at point: CGPoint, upward: Bool) {
            guard border.armed, layout.region.contains(point) else { return }
            border.armed = false
            panel.makeKeyAndOrderFront(nil)
            let screen = desktop.screen.frame
            let origin = CGDisplayBounds(desktop.displayID).origin
            let location = CGPoint(x: origin.x + point.x - screen.minX, y: origin.y + screen.maxY - point.y)
            guard let next = ScrollTarget.at(location),
                  target == nil || (target?.window == next.window && target?.bounds == next.bounds) else {
                pause("ScrollTarget")
                return
            }
            target = next
            stitcher.setUpward(upward)
            pace = ScrollPace()
            running = true
            controls.update("ScrollCalibrating", "ScrollPause")
        }
        func stop() {
            generation += 1
            pending = nil
            sentWheel = false
            border.armed = false
            running = false
            task?.cancel()
            task = nil
            panel.orderOut(nil)
            thumbnail.orderOut(nil)
            outline.orderOut(nil)
            previewPanel?.orderOut(nil)
            previewPanel = nil
        }
        @objc func back() {
            stop()
            Capture.scrolling = nil
            Capture.showWindows()
        }
        @objc func resume() {
            stop()
            controls.update("ScrollStopped", "ScrollContinue")
            if controls.start.isEnabled {
                start()
            } else {
                controls.update("ScrollPartial", "ScrollContinue")
                outline.orderFrontRegardless()
                panel.makeKeyAndOrderFront(nil)
                showThumbnail()
            }
        }
        func complete(_ action: ScrollControls.Action) {
            guard let image = stitcher.image() else {
                pending = nil
                return
            }
            stop()
            switch action {
            case .save: if saveImage(image) { Capture.end(1) } else { resume() }
            case .done: if copyImage(image) { Capture.end(0) } else { resume() }
            case .preview: review(image)
            default: break
            }
        }
        func review(_ image: CGImage) {
            let visible = desktop.screen.visibleFrame
            let size = CGSize(width: min(900, visible.width * 0.8), height: visible.height * 0.8)
            let window = NSPanel(
                contentRect: CGRect(origin: .zero, size: size), styleMask: [.titled], backing: .buffered,
                defer: false)
            previewPanel = window
            window.hidesOnDeactivate = false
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
                ("ScrollBack", #selector(resume), "\u{1b}"), ("Save", #selector(save), "s"),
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
