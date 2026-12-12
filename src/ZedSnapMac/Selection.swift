import CoreGraphics

// Input uses flipped AppKit coordinates, matching the top-left image origin.
func pixelRect(from start: CGPoint, to end: CGPoint, view: CGSize, image: CGSize) -> CGRect? {
    guard view.width > 0, view.height > 0, image.width > 0, image.height > 0 else { return nil }
    let drag = CGRect(x: start.x, y: start.y, width: end.x - start.x, height: end.y - start.y)
    let clipped = drag.standardized.intersection(CGRect(origin: .zero, size: view))
    guard !clipped.isEmpty else { return nil }
    let scale = CGAffineTransform(scaleX: image.width / view.width, y: image.height / view.height)
    return clipped.applying(scale).integral.intersection(CGRect(origin: .zero, size: image))
}
