use std::slice;

/// Apply the ZedSnap mosaic to opaque BGRA8 pixels. See include/zedsnap.h.
///
/// # Safety
/// Source and output must be valid, initialized, non-overlapping buffers
/// for their declared lengths. Output must be exclusively writable.
#[no_mangle]
pub unsafe extern "C" fn zed_mosaic(
    source: *const u8,
    source_len: usize,
    output: *mut u8,
    output_len: usize,
    width: u32,
    height: u32,
    stride: usize,
    x: i32,
    y: i32,
    rect_width: u32,
    rect_height: u32,
    block: u32,
    grayscale: u8,
) -> i32 {
    let Some(row_bytes) = (width as usize).checked_mul(4) else {
        return 1;
    };
    let Some(size) = stride.checked_mul(height as usize) else {
        return 1;
    };
    if width == 0
        || height == 0
        || stride < row_bytes
        || size > isize::MAX as usize
        || source.is_null()
        || output.is_null()
        || source_len < size
        || output_len < size
        || block == 0
        || grayscale > 1
    {
        return 1;
    }
    // SAFETY: lengths checked above, allocation and exclusivity guaranteed by caller.
    let src = unsafe { slice::from_raw_parts(source, size) };
    let dst = unsafe { slice::from_raw_parts_mut(output, size) };
    let right = (i64::from(x) + i64::from(rect_width)).clamp(0, width.into()) as usize;
    let bottom = (i64::from(y) + i64::from(rect_height)).clamp(0, height.into()) as usize;
    let block = block as usize;
    for top in (y.max(0) as usize..bottom).step_by(block) {
        let sy = top.saturating_add(block / 2).min(height as usize - 1);
        for left in (x.max(0) as usize..right).step_by(block) {
            // Windows clamps the sample to the desktop, not the annotation.
            let sx = left.saturating_add(block / 2).min(width as usize - 1);
            let i = sy * stride + sx * 4;
            let mut pixel = [src[i], src[i + 1], src[i + 2], src[i + 3]];
            if grayscale == 1 {
                let [b, g, r, _] = pixel.map(u32::from);
                pixel[..3].fill(((299 * r + 587 * g + 114 * b + 500) / 1000) as u8);
            }
            let end = left.saturating_add(block).min(right);
            for row in top..top.saturating_add(block).min(bottom) {
                let start = row * stride;
                for dst_pixel in dst[start + left * 4..start + end * 4].chunks_exact_mut(4) {
                    dst_pixel.copy_from_slice(&pixel);
                }
            }
        }
    }
    0
}

mod scroll;
pub use scroll::zed_scroll_shift;
