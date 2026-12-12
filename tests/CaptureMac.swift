import AppKit

@main
@MainActor
struct CaptureTests {
    static func main() {
        _ = NSApplication.shared
        let frame = CGRect(x: 0, y: 0, width: 640, height: 480)
        let window = Overlay(contentRect: frame, styleMask: .borderless, backing: .buffered, defer: false)
        let image = CGContext(
            data: nil, width: 1280, height: 960, bitsPerComponent: 8,
            bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(),
            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!.makeImage()!
        var results: [CGImage?] = []
        let view = SelectionView(size: frame.size, image: image) { results.append($0) }
        window.contentView = view
        func mouse(_ type: NSEvent.EventType, _ x: CGFloat, _ y: CGFloat) -> NSEvent {
            NSEvent.mouseEvent(
                with: type, location: CGPoint(x: x, y: y), modifierFlags: [],
                timestamp: 0, windowNumber: window.windowNumber, context: nil, eventNumber: 1,
                clickCount: 1, pressure: 0)!
        }
        func key(_ code: UInt16) {
            window.sendEvent(
                NSEvent.keyEvent(
                    with: .keyDown, location: .zero, modifierFlags: [],
                    timestamp: 0, windowNumber: window.windowNumber, context: nil, characters: "",
                    charactersIgnoringModifiers: "", isARepeat: false, keyCode: code)!)
        }
        view.mouseDown(with: mouse(.leftMouseDown, 100, 100))
        view.mouseUp(with: mouse(.leftMouseUp, 610, 10))
        precondition(results.isEmpty)
        let bar = view.subviews.compactMap { $0 as? NSStackView }.first!
        precondition(!bar.isHidden && !bar.frame.isEmpty && view.bounds.contains(bar.frame))
        view.layoutSubtreeIfNeeded()
        precondition(bar.arrangedSubviews.count >= 17)
        for button in bar.arrangedSubviews {
            precondition(!button.isHidden && !button.frame.isEmpty && bar.bounds.contains(button.frame))
        }
        precondition(
            !bar.frame.intersects(CGRect(origin: view.labelOrigin, size: CGSize(width: 120, height: 20))))
        let icons = bar.arrangedSubviews.compactMap { $0 as? IconButton }
        precondition(icons.count >= 16 && icons[0].selected)
        precondition(icons.allSatisfy { $0.image != nil && $0.image?.isTemplate == false })
        precondition(icons.first { $0.action == #selector(SelectionView.ocr) }?.isEnabled == false)
        if CommandLine.arguments.contains("--preview-toolbar") {
            let rep = view.bitmapImageRepForCachingDisplay(in: bar.frame)!
            view.cacheDisplay(in: bar.frame, to: rep)
            try! rep.representation(using: .png, properties: [:])!.write(
                to: URL(fileURLWithPath: "artifacts/macos/Toolbar.png"))
        }
        key(53)
        precondition(results.count == 1 && results[0] == nil)
        view.mouseDown(with: mouse(.leftMouseDown, 0, 0))
        key(36)
        precondition(results.count == 1 && bar.isHidden)
        view.mouseUp(with: mouse(.leftMouseUp, 120, 50))
        key(36)
        precondition(results.count == 2 && results[1]?.width == 240 && results[1]?.height == 100)
        view.region = CGRect(x: 100, y: 100, width: 300, height: 250)
        func drag(_ start: CGPoint, _ end: CGPoint) {
            view.mouseDown(with: mouse(.leftMouseDown, start.x, 480 - start.y))
            view.mouseDragged(with: mouse(.leftMouseDragged, end.x, 480 - end.y))
            view.mouseUp(with: mouse(.leftMouseUp, end.x, 480 - end.y))
        }
        func choose(_ tool: Tool) {
            let b = icons.first { $0.tag == Tool.allCases.firstIndex(of: tool.group)! }!
            view.choose(b)
            view.layoutSubtreeIfNeeded()
            precondition(b.selected && view.optionBar.isHidden == (tool == .select))
            if tool != .select {
                precondition(view.bounds.contains(view.optionBar.frame))
                precondition(!view.optionBar.frame.intersects(bar.frame))
                for child in view.optionBar.arrangedSubviews {
                    precondition(!child.frame.isEmpty && view.optionBar.bounds.contains(child.frame))
                }
                if CommandLine.arguments.contains("--preview-toolbar") {
                    let area = bar.frame.union(view.optionBar.frame)
                    let rep = view.bitmapImageRepForCachingDisplay(in: area)!
                    view.cacheDisplay(in: area, to: rep)
                    try! rep.representation(using: .png, properties: [:])!.write(
                        to: URL(fileURLWithPath: "artifacts/macos/" + tool.rawValue + ".png"))
                }
            }
        }
        func pick(_ choice: ToolChoice) {
            let button = view.optionBar.arrangedSubviews.compactMap { $0 as? IconButton }.first {
                view.optionChoices[$0.tag] == choice
            }!
            view.pickOption(button)
            precondition(button.selected || choice == .bold)
        }
        choose(.rectangle)
        for shape in Tool.shapes {
            pick(.shape(shape))
            precondition(view.tool == shape)
        }
        pick(.stroke(5))
        choose(.arrow)
        precondition(view.style.width == 5)
        choose(.pen)
        pick(.stroke(1))
        choose(.rectangle)
        precondition(view.tool == .oval && view.style.width == 1)
        choose(.text)
        drag(CGPoint(x: 150, y: 160), CGPoint(x: 150, y: 160))
        pick(.font(24))
        pick(.bold)
        pick(.color(Style.palette[1]))
        precondition(
            view.field?.font?.pointSize == 24 && view.field?.textColor == Style.palette[1] && !view.style.bold
        )
        view.commitText(discard: true)
        choose(.step)
        pick(.diameter(38))
        drag(CGPoint(x: 150, y: 170), CGPoint(x: 150, y: 170))
        pick(.diameter(24))
        precondition(view.marks.last?.style.diameter == 38)
        choose(.mosaic)
        pick(.gray(true))
        pick(.block(16))
        drag(CGPoint(x: 180, y: 180), CGPoint(x: 200, y: 200))
        pick(.gray(false))
        pick(.block(6))
        precondition(view.marks.last!.style.gray && view.marks.last!.style.block == 16)
        choose(.watermark)
        view.watermarkEditor.stringValue = "Internal"
        view.controlTextDidChange(
            Notification(name: NSControl.textDidChangeNotification, object: view.watermarkEditor))
        pick(.font(14))
        pick(.color(Style.palette[2]))
        precondition(view.marks.filter { $0.tool == .watermark }.count == 1)
        precondition(view.marks.last!.text == "Internal" && view.marks.last!.style.fontSize == 14)
        precondition(view.style.fontSize == 24 && view.style.color == Style.palette[1])
        view.undoMark()
        precondition(!view.marks.contains { $0.tool == .watermark })
        view.customBarOrigin = CGPoint(x: 165, y: 435)
        view.showBar()
        precondition(view.optionBar.frame.maxY < bar.frame.minY && view.bounds.contains(view.optionBar.frame))
        view.customBarOrigin = nil
        choose(.select)
        view.marks.removeAll()
        print(
            "PASS: contextual controls, shape retention, live styles, independent steps, mosaic and watermark"
        )
        for tool in Tool.allCases where tool != .select {
            view.tool = tool
            drag(CGPoint(x: 130, y: 140), CGPoint(x: 200, y: 180))
            if tool == .text {
                view.field?.stringValue = "ZedSnap"
                view.commitText()
            }
            precondition(view.marks.last?.tool == tool)
            if tool == .mosaic { precondition(view.marks.last?.patch != nil) }
        }
        let rendered = view.render()!
        precondition(rendered.width == 600 && rendered.height == 500)
        let n = view.marks.count
        drag(CGPoint(x: 100, y: 100), CGPoint(x: 80, y: 75))
        precondition(view.region == CGRect(x: 80, y: 75, width: 320, height: 275))
        precondition(view.marks.count == n && view.tool == .watermark)
        view.tool = .select
        drag(CGPoint(x: 200, y: 200), CGPoint(x: 250, y: 270))
        precondition(view.region.origin == CGPoint(x: 130, y: 145))
        precondition(view.marks[0].points.first == CGPoint(x: 180, y: 210))
        view.undoMark()
        precondition(view.marks.count == n - 1)
        view.marks = []
        view.tool = .rectangle
        drag(CGPoint(x: 150, y: 165), CGPoint(x: 300, y: 215))
        let raster = NSBitmapImageRep(cgImage: view.render()!)
        precondition(raster.colorAt(x: 40, y: 40)!.alphaComponent > 0.9)
        precondition(raster.colorAt(x: 40, y: 510)!.alphaComponent == 0)
        print("PASS: annotations, resize, move, undo, Retina export orientation")
        checkScroll()
        checkFloatingControls(image)
        let file = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString + ".png")
        defer { try? FileManager.default.removeItem(at: file) }
        try! rendered.png(to: file, exclusive: true)
        do {
            try image.png(to: file, exclusive: true)
            fatalError("OCR overwrote a file")
        } catch {}
        precondition(NSBitmapImageRep(data: try! Data(contentsOf: file))?.pixelsWide == 600)
        precondition(Options(args: ["--delay=99999"]).delay == 10000)
        precondition(Options(args: ["--ocr-output=relative.png"]).ocr == nil)
        print("PASS: OCR create-new, PNG dimensions and CLI bounds")
        print("PASS: release waits, toolbar placement, Escape cancels, Return copies replacement")
    }

    static func checkFloatingControls(_ image: CGImage) {
        func preview(_ view: NSView, _ name: String) {
            let rep = view.bitmapImageRepForCachingDisplay(in: view.bounds)!
            view.cacheDisplay(in: view.bounds, to: rep)
            if CommandLine.arguments.contains("--preview-toolbar") {
                try! rep.representation(using: .png, properties: [:])!.write(
                    to: URL(fileURLWithPath: "artifacts/macos/" + name + ".png"))
            }
        }
        let pin = PinSurface(image: image)
        let panel = ScrollPanel(frame: CGRect(x: 0, y: 0, width: 180, height: 90), interactive: true)
        panel.contentView = pin
        pin.layoutSubtreeIfNeeded()
        precondition(pin.closeButton.isHidden)
        pin.updateHover(CGPoint(x: 10, y: 10))
        precondition(!pin.closeButton.isHidden)
        precondition(pin.closeButton.frame == CGRect(x: 152, y: 62, width: 24, height: 24))
        preview(pin, "PinHover")
        panel.setContentSize(CGSize(width: 260, height: 140))
        pin.layoutSubtreeIfNeeded()
        precondition(pin.closeButton.frame == CGRect(x: 232, y: 112, width: 24, height: 24))
        pin.updateHover(CGPoint(x: 270, y: 70))
        precondition(pin.closeButton.isHidden)
        print("PASS: hover and top-right close control after pin resizing")

        let display = CGRect(x: -1200, y: 100, width: 1200, height: 800)
        let layout = ScrollLayout(
            area: CGRect(x: 200, y: 100, width: 1400, height: 900), display: display, scale: 2, work: display)
        precondition(layout.region == CGRect(x: -1100, y: 400, width: 700, height: 450))
        precondition(!layout.controls.intersects(layout.region) && display.contains(layout.controls))
        precondition(
            !layout.thumbnail!.intersects(layout.region) && !layout.thumbnail!.intersects(layout.controls))
        let full = ScrollLayout(
            area: CGRect(x: 0, y: 0, width: 2400, height: 1600), display: display, scale: 2, work: display)
        precondition(full.thumbnail == nil && display.contains(full.controls))
        var pace = ScrollPace()
        pace.observe(rows: 10, frameHeight: 900)
        precondition(pace.step == 10)
        pace.observe(rows: 300, frameHeight: 900)
        precondition(pace.step < 10)
        pace.observe(rows: 0, frameHeight: 900)
        precondition(pace.misses == 1)
        let controls = ScrollControls(frame: CGRect(origin: .zero, size: layout.controls.size))
        panel.setContentSize(layout.controls.size)
        panel.contentView = controls
        let buttons = controls.subviews.compactMap { $0 as? IconButton }
        precondition(buttons.count == 4 && buttons.filter { $0.isEnabled }.count == 1)
        controls.enableOutput()
        var outputs = [ScrollControls.Action]()
        controls.onAction = { outputs.append($0) }
        for b in buttons { b.performClick(nil) }
        precondition(outputs == [.save, .preview, .cancel, .done])
        controls.status.stringValue = "Space to start or pause · Enter to finish · Esc to go back"
        controls.start.title = "▶  Start scrolling"
        preview(controls, "ScrollControls")
        let border = ScrollBorder(frame: controls.bounds)
        panel.contentView = border
        border.armed = true
        precondition(!panel.ignoresMouseEvents)
        var clicks = [CGPoint]()
        border.clicked = { point, _ in clicks.append(point) }
        func sendClick(_ point: CGPoint) {
            for type in [NSEvent.EventType.leftMouseDown, .leftMouseUp] {
                let event = NSEvent.mouseEvent(
                    with: type, location: point, modifierFlags: [], timestamp: 0,
                    windowNumber: panel.windowNumber, context: nil, eventNumber: 1, clickCount: 1, pressure: 0
                )!
                if type == .leftMouseDown {
                    border.mouseDown(with: event)
                } else {
                    border.mouseUp(with: event)
                }
            }
        }
        sendClick(CGPoint(x: 1, y: 1))
        sendClick(CGPoint(x: 25, y: 25))
        border.armed = false
        sendClick(CGPoint(x: 25, y: 25))
        precondition(clicks == [panel.convertPoint(toScreen: CGPoint(x: 25, y: 25))])
        precondition(panel.ignoresMouseEvents)
        print("PASS: scrolling controls, gated clicks, Retina layout and adaptive steps")
    }

    static func checkScroll() {
        let page = bitmap(100, 300)!
        let bytes = page.data!.assumingMemoryBound(to: UInt8.self)
        for i in 0..<30000 {
            bytes[4 * i] = UInt8((i / 100 * 31) % 251)
            bytes[4 * i + 3] = 255
        }
        let source = page.makeImage()!
        func piece(_ y: Int) -> CGImage { source.cropping(to: CGRect(x: 0, y: y, width: 100, height: 160))! }
        let stitcher = Stitcher()
        precondition(stitcher.append(piece(0)) == .added)
        precondition(stitcher.append(piece(0)) == .unchanged)
        precondition(stitcher.append(piece(140)) == .mismatch)
        precondition(stitcher.append(piece(70)) == .added)
        precondition(stitcher.append(piece(140)) == .added)
        precondition(stitcher.count == 3 && stitcher.height == 300)
        let result = stitcher.image()!
        precondition((result.dataProvider!.data! as Data) == (source.dataProvider!.data! as Data))
        let reverse = Stitcher()
        precondition(reverse.append(piece(140)) == .added)
        reverse.setUpward(true)
        precondition(reverse.append(piece(0)) == .mismatch)
        precondition(reverse.append(piece(70)) == .added)
        reverse.setUpward(false)
        precondition(reverse.upward)
        precondition(reverse.append(piece(0)) == .added)
        precondition((reverse.image()!.dataProvider!.data! as Data) == (source.dataProvider!.data! as Data))
        print("PASS: exact BGRA assembly in both directions and rejected-frame recovery")
    }
}
