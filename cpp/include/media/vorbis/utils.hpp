// Bit and float helpers for the Vorbis decoder. Port of uwp-template/Media/Vorbis/Utils.cs.
#pragma once

#include <cstdint>
#include <deque>

namespace microemu::media::vorbis {

// Number of bits needed to represent x (0 for x <= 0).
int ilog(int x);

// Reverses the low `bits` bits of n (all 32 bits when bits == 32).
std::uint32_t bit_reverse(std::uint32_t n, int bits = 32);

// Clamps a sample to the full-scale range +/-0.99999994f and sets clipped when it had to.
float clip_value(float value, bool& clipped);

// Decodes Vorbis' 32-bit float format (21-bit mantissa, 10-bit exponent with bias 788, sign bit).
float convert_from_vorbis_float32(std::uint32_t bits);

// Sums the values of an int queue without changing its order.
int sum_queue(const std::deque<int>& queue);

}  // namespace microemu::media::vorbis
