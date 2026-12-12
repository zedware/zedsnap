// Keep the same minimum overlap, sample count and rejection thresholds as ScrollCapture.cs.
const ROW: usize = 64 * 3;

fn samples(frame: &[u8], width: usize) -> Vec<[u8; ROW]> {
    frame
        .chunks_exact(width * 4)
        .map(|line| {
            let mut row = [0; ROW];
            for (i, pixel) in row.chunks_exact_mut(3).enumerate() {
                let x = (4 + (width - 8) * (2 * i + 1) / 128) * 4;
                pixel.copy_from_slice(&line[x..x + 3]);
            }
            row
        })
        .collect()
}

fn difference(a: &[[u8; ROW]], b: &[[u8; ROW]], step: usize, limit: f64) -> f64 {
    let count = a.len().div_ceil(step) * ROW;
    let mut sum = 0u64;
    let ceiling = (limit * count as f64) as u64;
    for (x, y) in a.iter().zip(b).step_by(step) {
        sum += x
            .iter()
            .zip(y)
            .map(|(p, q)| p.abs_diff(*q) as u64)
            .sum::<u64>();
        if sum > ceiling {
            return f64::INFINITY;
        }
    }
    sum as f64 / count as f64
}

fn shift(a: &[[u8; ROW]], b: &[[u8; ROW]]) -> i32 {
    let h = a.len();
    let minimum = 64.max(h / 3);
    // KMP suffix-prefix match, including detection of repeated exact joins.
    let mut prefix = vec![0; h];
    let advance = |mut len: usize, row: &[u8; ROW], links: &[usize]| {
        while len > 0 && b[len] != *row {
            len = links[len - 1]
        }
        len + usize::from(b[len] == *row)
    };
    for i in 1..h {
        prefix[i] = advance(prefix[i - 1], &b[i], &prefix)
    }
    let overlap = a.iter().fold(0, |len, row| advance(len, row, &prefix));
    if overlap == h {
        return 0;
    }
    if overlap >= minimum {
        if prefix[overlap - 1] >= minimum || b[..overlap].iter().all(|row| row == &b[0]) {
            return -1;
        }
        return (h - overlap) as i32;
    }
    // A short but distinct exact match indicates a jump beyond the supported
    // distance. A similar-looking earlier row must not win the fuzzy search.
    if overlap >= 8
        && b[..overlap]
            .windows(2)
            .filter(|p| p[0] != p[1])
            .take(4)
            .count()
            == 4
    {
        return -1;
    }
    if difference(a, b, 1, 0.5) < 0.5 {
        return 0;
    }
    let mut best = 0;
    let mut scores = vec![f64::INFINITY; h - minimum + 1];
    for offset in 1..scores.len() {
        let tail = &a[offset..];
        if difference(tail, b, (tail.len() / 32).max(1), 4.5) >= 4.5 {
            continue;
        }
        scores[offset] = difference(tail, b, 1, 2.05);
        if scores[offset] < scores[best] {
            best = offset
        }
    }
    if best == 0
        || scores[best] >= 1.8
        || scores
            .iter()
            .enumerate()
            .any(|(i, s)| i.abs_diff(best) > 2 && *s <= scores[best] + 0.25)
    {
        return -1;
    }
    let detail = b[..h - best]
        .windows(2)
        .flat_map(|pair| pair[0].iter().zip(&pair[1]))
        .filter(|(x, y)| x.abs_diff(**y) > 12)
        .take(128)
        .count();
    if detail < 128 {
        -1
    } else {
        best as i32
    }
}

/// # Safety
/// Both pointers must be readable for frame_bytes initialized bytes.
#[no_mangle]
pub unsafe extern "C" fn zed_scroll_shift(
    previous: *const u8,
    next: *const u8,
    frame_bytes: usize,
    width: u32,
    height: u32,
) -> i32 {
    let pixels = u64::from(width) * u64::from(height);
    if previous.is_null()
        || next.is_null()
        || width < 80
        || !(100..=30000).contains(&height)
        || pixels > 24_000_000
        || frame_bytes != pixels as usize * 4
    {
        return -1;
    }
    let read = |ptr| {
        samples(
            unsafe { std::slice::from_raw_parts(ptr, frame_bytes) },
            width as usize,
        )
    };
    shift(&read(previous), &read(next))
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn joins() {
        let page: Vec<_> = (0..400).map(|i| [(i * 53 % 251) as u8; ROW]).collect();
        let prev = &page[..200];
        assert_eq!(shift(prev, prev), 0);
        assert_eq!(shift(prev, &page[65..265]), 65);
        let mut changed = page[65..265].to_vec();
        changed[20][2] ^= 128;
        assert_eq!(shift(prev, &changed), 65);
        assert_eq!(shift(prev, &page[145..345]), -1);
        let repeated: Vec<_> = (0..240).map(|i| [(i % 10) as u8; ROW]).collect();
        assert_eq!(shift(&repeated[..200], &repeated[3..203]), -1);
    }
}
