#ifndef ZEDSNAP_H
#define ZEDSNAP_H
#include <stdint.h>
#include <stddef.h>

#ifdef __cplusplus
extern "C" {
#endif

// Top-down opaque BGRA8, stride in bytes. Both buffers must be disjoint,
// valid for their stated lengths, and have the same geometry. Samples come
// from the original desktop. Only pixels in the clipped rectangle are written.
// Returns 0 on success, 1 for invalid arguments. grayscale is 0 or 1.
int32_t zed_mosaic(const uint8_t *source, size_t source_len,
                   uint8_t *output, size_t output_len,
                   uint32_t width, uint32_t height, size_t stride,
                   int32_t x, int32_t y, uint32_t rect_width, uint32_t rect_height,
                   uint32_t block, uint8_t grayscale);

// Compare two tightly packed BGRA8 frames. Returns new rows, zero for
// unchanged or -1 for invalid input, insufficient overlap or ambiguity.
int32_t zed_scroll_shift(const uint8_t *previous, const uint8_t *next,
                         size_t frame_bytes, uint32_t width, uint32_t height);

#ifdef __cplusplus
}
#endif
#endif
