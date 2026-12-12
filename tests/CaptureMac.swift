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
        precondition(bar.arrangedSubviews.count >= 18)
        for button in bar.arrangedSubviews {
            precondition(!button.isHidden && !button.frame.isEmpty && bar.bounds.contains(button.frame))
        }
        precondition(
            !bar.frame.intersects(CGRect(origin: view.labelOrigin, size: CGSize(width: 120, height: 20))))
        let icons = bar.arrangedSubviews.compactMap { $0 as? IconButton }
        precondition(icons.count >= 19 && icons[0].selected)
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
        for tool in Tool.allCases where tool != .select {
            view.tool = tool
            drag(CGPoint(x: 130, y: 140), CGPoint(x: 200, y: 180))
            if tool == .text || tool == .watermark {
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
        print("PASS: exact BGRA scroll assembly and rejected-frame recovery")
    }
}
