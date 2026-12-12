import AppKit

@main
@MainActor
struct CaptureTests {
    static func main() {
        _ = NSApplication.shared
        let frame = CGRect(x: 0, y: 0, width: 640, height: 480)
        let window = Overlay(contentRect: frame, styleMask: .borderless, backing: .buffered, defer: false)
        let image = CGContext(data: nil, width: 1280, height: 960, bitsPerComponent: 8,
                              bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(),
                              bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!.makeImage()!
        var results: [CGImage?] = []
        let view = SelectionView(size: frame.size, image: image) { results.append($0) }
        window.contentView = view
        func mouse(_ type: NSEvent.EventType, _ x: CGFloat, _ y: CGFloat) -> NSEvent {
            NSEvent.mouseEvent(with: type, location: CGPoint(x: x, y: y), modifierFlags: [],
                timestamp: 0, windowNumber: window.windowNumber, context: nil, eventNumber: 1,
                clickCount: 1, pressure: 0)!
        }
        func key(_ code: UInt16) {
            window.sendEvent(NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: [],
                timestamp: 0, windowNumber: window.windowNumber, context: nil, characters: "",
                charactersIgnoringModifiers: "", isARepeat: false, keyCode: code)!)
        }
        view.mouseDown(with: mouse(.leftMouseDown, 100, 100))
        view.mouseUp(with: mouse(.leftMouseUp, 610, 10))
        precondition(results.isEmpty)
        let bar = view.subviews.compactMap { $0 as? NSStackView }.first!
        precondition(!bar.isHidden && !bar.frame.isEmpty && view.bounds.contains(bar.frame))
        key(53)
        precondition(results.count == 1 && results[0] == nil)
        view.mouseDown(with: mouse(.leftMouseDown, 0, 0))
        key(36)
        precondition(results.count == 1 && bar.isHidden)
        view.mouseUp(with: mouse(.leftMouseUp, 120, 50))
        key(36)
        precondition(results.count == 2 && results[1]?.width == 240 && results[1]?.height == 100)
        print("PASS: release waits, toolbar placement, Escape cancels, Return copies replacement")
    }
}
