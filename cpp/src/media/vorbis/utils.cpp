#include "media/vorbis/utils.hpp"

#include <cmath>
#include <cstring>

namespace microemu::media::vorbis {

int ilog(int x) {
    int cnt = 0;
    while (x > 0) {
        ++cnt;
        x >>= 1;  // safe: x is never negative here
    }
    return cnt;
}

std::uint32_t bit_reverse(std::uint32_t n, int bits) {
    n = ((n & 0xAAAAAAAAu) >> 1) | ((n & 0x55555555u) << 1);
    n = ((n & 0xCCCCCCCCu) >> 2) | ((n & 0x33333333u) << 2);
    n = ((n & 0xF0F0F0F0u) >> 4) | ((n & 0x0F0F0F0Fu) << 4);
    n = ((n & 0xFF00FF00u) >> 8) | ((n & 0x00FF00FFu) << 8);
    return ((n >> 16) | (n << 16)) >> (32 - bits);
}

float clip_value(float value, bool& clipped) {
    // IEEE 754: for equal sign, a larger magnitude has a larger bit pattern, so compare the bits.
    std::uint32_t bits;
    std::memcpy(&bits, &value, sizeof bits);
    if ((bits & 0x7FFFFFFFu) > 0x3f7fffffu) {  // 0x3f7fffff == 0.99999994f
        clipped = true;
        bits = 0x3f7fffffu | (bits & 0x80000000u);
        std::memcpy(&value, &bits, sizeof value);
    }
    return value;
}

float convert_from_vorbis_float32(std::uint32_t bits) {
    const std::int32_t sign = static_cast<std::int32_t>(bits) >> 31;  // 0 or -1
    const double exponent = static_cast<double>(static_cast<std::int32_t>((bits & 0x7fe00000u) >> 21) - 788);
    // Mantissa with the sign applied (one's complement, then +1 for negatives), as in the C# code.
    const std::int64_t mant = static_cast<std::int64_t>(bits & 0x1fffffu) ^ static_cast<std::int64_t>(sign);
    const float mantissa = static_cast<float>(mant + (sign & 1));
    return mantissa * static_cast<float>(std::pow(2.0, exponent));
}

int sum_queue(const std::deque<int>& queue) {
    int value = 0;
    for (int v : queue) value += v;
    return value;
}

}  // namespace microemu::media::vorbis
