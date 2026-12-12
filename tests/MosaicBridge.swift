// Exercise the C ABI from Swift without screen capture permissions.
let desktop: [UInt8] = [0,0,255,255, 0,255,0,255, 255,0,0,255]
var output = [UInt8](repeating: 42, count: desktop.count)
func draw(_ block: UInt32, length: Int = 12) -> Int32 {
    desktop.withUnsafeBufferPointer { src in
        output.withUnsafeMutableBufferPointer { dst in
            zed_mosaic(src.baseAddress, src.count, dst.baseAddress, length,
                       3, 1, 12, -1, 0, 2, 1, block, 1)
        }
    }
}
precondition(draw(0) == 1)
precondition(draw(2, length: 11) == 1)
precondition(output.allSatisfy { $0 == 42 })
precondition(draw(2) == 0)
// Only the first pixel is covered. The block center samples the green neighbor.
precondition(output.prefix(4).elementsEqual([150,150,150,255]))
precondition(output.dropFirst(4).allSatisfy { $0 == 42 })
print("PASS: Swift mosaic bridge, clipping and invalid arguments")
