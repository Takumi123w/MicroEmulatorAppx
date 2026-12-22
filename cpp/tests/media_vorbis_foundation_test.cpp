// Checks for the Vorbis foundation port: utils, ring buffer, Huffman prefix table, MDCT.
#include <cmath>
#include <cstdio>
#include <deque>
#include <stdexcept>
#include <string>
#include <vector>

#include "media/vorbis/huffman.hpp"
#include "media/vorbis/mdct.hpp"
#include "media/vorbis/ring_buffer.hpp"
#include "media/vorbis/utils.hpp"

using namespace microemu::media::vorbis;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

static bool near(float a, float b, float tol) { return std::fabs(a - b) <= tol; }

int main() {
    // ilog and bit_reverse.
    CHECK(ilog(0) == 0);
    CHECK(ilog(1) == 1);
    CHECK(ilog(255) == 8);
    CHECK(ilog(256) == 9);
    CHECK(bit_reverse(1, 3) == 4);
    CHECK(bit_reverse(0x3, 4) == 0xC);
    CHECK(bit_reverse(0x1, 32) == 0x80000000u);

    // Vorbis float32: exponent field 788 is 2^0, field 789 is 2^1, and the sign bit negates.
    CHECK(convert_from_vorbis_float32((788u << 21) | 1u) == 1.0f);
    CHECK(convert_from_vorbis_float32((789u << 21) | 1u) == 2.0f);
    CHECK(convert_from_vorbis_float32(0x80000000u | (788u << 21) | 1u) == -1.0f);

    // Clipping to the +/-0.99999994 full scale.
    {
        bool clipped = false;
        CHECK(clip_value(0.5f, clipped) == 0.5f && !clipped);
        clipped = false;
        CHECK(clip_value(1.5f, clipped) == 0.99999994f && clipped);
        clipped = false;
        CHECK(clip_value(-2.0f, clipped) == -0.99999994f && clipped);
    }

    CHECK(sum_queue(std::deque<int>{1, 2, 3}) == 6);

    // Ring buffer: write one channel, read it back, and check the bounds checks.
    {
        RingBuffer rb(4);
        rb.channels = 1;
        rb.ensure_size(4);  // grows to 5 slots
        const float pcm[4] = {1.0f, 2.0f, 3.0f, 4.0f};
        const float window[4] = {1.0f, 1.0f, 1.0f, 1.0f};
        rb.write(0, 0, 0, 0, 4, pcm, window);
        CHECK(rb.length() == 4);
        std::vector<float> out(4, 0.0f);
        rb.copy_to(out, 0, 4);
        CHECK(out[0] == 1.0f && out[1] == 2.0f && out[2] == 3.0f && out[3] == 4.0f);
        CHECK(rb.length() == 0);

        bool threw = false;
        try {
            std::vector<float> small(2, 0.0f);
            rb.write(0, 0, 0, 0, 4, pcm, window);
            rb.copy_to(small, 0, 4);  // destination too small
        } catch (const std::out_of_range&) {
            threw = true;
        }
        CHECK(threw);
    }

    // Huffman prefix table. Codes are stored LSB-first, as Vorbis does: 0, 10, 110, 111 become 0, 1, 3, 7.
    {
        HuffmanTable t = build_prefixed_linked_list({10, 11, 12, 13}, {1, 2, 3, 3}, {0, 1, 3, 7});
        CHECK(t.table_bits == 3);
        CHECK(t.prefix.size() == 8);
        CHECK(t.first_overflow == -1);
        CHECK(t.nodes[t.prefix[0]].value == 10);
        CHECK(t.nodes[t.prefix[2]].value == 10);  // any value with bit0 == 0 maps to the 1-bit code
        CHECK(t.nodes[t.prefix[1]].value == 11);
        CHECK(t.nodes[t.prefix[5]].value == 11);
        CHECK(t.nodes[t.prefix[3]].value == 12);
        CHECK(t.nodes[t.prefix[7]].value == 13);
    }
    {
        // An entry longer than the 10-bit table is left for the overflow path.
        HuffmanTable t = build_prefixed_linked_list({1, 2}, {1, 12}, {0, 1});
        CHECK(t.table_bits == 10);
        CHECK(t.first_overflow >= 0);
        CHECK(t.nodes[t.first_overflow].value == 2);
    }

    // MDCT: zero in gives zero out, and the transform is linear.
    {
        const int n = 256;
        std::vector<float> zero(n, 0.0f);
        Mdct::reverse(zero.data(), n);
        bool all_zero = true;
        for (float v : zero) all_zero = all_zero && v == 0.0f;
        CHECK(all_zero);

        std::vector<float> a(n), b(n), sum(n);
        for (int i = 0; i < n; ++i) {
            a[i] = std::sin(0.37f * static_cast<float>(i));
            b[i] = std::cos(0.11f * static_cast<float>(i)) * 0.5f;
            sum[i] = a[i] + b[i];
        }
        Mdct::reverse(a.data(), n);
        Mdct::reverse(b.data(), n);
        Mdct::reverse(sum.data(), n);
        bool linear = true;
        for (int i = 0; i < n; ++i) linear = linear && near(sum[i], a[i] + b[i], 1e-4f);
        CHECK(linear);
    }

    if (failures == 0) {
        std::printf("media_vorbis_foundation_test: all checks passed\n");
        return 0;
    }
    std::printf("media_vorbis_foundation_test: %d failure(s)\n", failures);
    return 1;
}
