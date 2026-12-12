use zedsnap_core::zed_mosaic;

// Match tests/MosaicTests.cs, with extra row padding to detect stride errors.
#[test]
fn windows_mosaic_cases() {
    const STRIDE: usize = 37 * 4 + 8;
    let mut source = vec![0; 29 * STRIDE];
    for y in 0..29 {
        for x in 0..37 {
            let i = y * STRIDE + x * 4;
            source[i..i + 4].copy_from_slice(&[
                ((x + y) * 3) as u8,
                (y * 9) as u8,
                (x * 7) as u8,
                255,
            ]);
        }
    }
    for block in [6usize, 10, 16] {
        for gray in [0, 1] {
            let mut output = [255, 0, 255, 255].repeat(29 * STRIDE / 4);
            let mut expected = output.clone();
            for y in 5..29 {
                for x in 3..37 {
                    let sx = (3 + (x - 3) / block * block + block / 2).min(36);
                    let sy = (5 + (y - 5) / block * block + block / 2).min(28);
                    let offset = sy * STRIDE + sx * 4;
                    let pixel = &source[offset..offset + 4];
                    let i = y * STRIDE + x * 4;
                    expected[i..i + 4].copy_from_slice(pixel);
                    if gray == 1 {
                        let luma = (0.299 * pixel[2] as f64
                            + 0.587 * pixel[1] as f64
                            + 0.114 * pixel[0] as f64)
                            .round();
                        expected[i..i + 3].fill(luma as u8);
                    }
                }
            }
            let status = unsafe {
                zed_mosaic(
                    source.as_ptr(),
                    source.len(),
                    output.as_mut_ptr(),
                    output.len(),
                    37,
                    29,
                    STRIDE,
                    3,
                    5,
                    34,
                    25,
                    block as u32,
                    gray,
                )
            };
            assert_eq!(status, 0);
            assert_eq!(output, expected);
        }
    }
}
