import CoreGraphics

@main
struct SelectionTests {
    static func main() {
        func rect(_ x: CGFloat, _ y: CGFloat) -> CGRect? {
            pixelRect(from: CGPoint(x: 10, y: 20), to: CGPoint(x: x, y: y),
                      view: CGSize(width: 100, height: 80), image: CGSize(width: 200, height: 160))
        }
        precondition(rect(10, 20) == nil)
        precondition(rect(10, 35) == nil)
        precondition(rect(-1, -1) == CGRect(x: 0, y: 0, width: 20, height: 40))
        precondition(rect(110, 90) == CGRect(x: 20, y: 40, width: 180, height: 120))
        precondition(rect(15.2, 25.2) == CGRect(x: 20, y: 40, width: 11, height: 11))
        print("PASS: Retina crop, reverse drag, clipping and empty selection")
    }
}
