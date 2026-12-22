// Tests for the C++20 PNG decoder (cpp/src/lcdui/png.cpp), a port of uwp-template/Lcdui/Png.cs.
//
// Build and run:
//   g++ -std=c++20 -Wall -Wextra -Wpedantic -Icpp/include cpp/tests/png_test.cpp cpp/src/lcdui/png.cpp -o /tmp/png_test && /tmp/png_test
//
// The C# file only decodes (there is no encoder), so instead of an encode/decode round trip the
// tests build PNG files by hand: stored deflate blocks for the simple cases, and zlib-compressed
// vectors (produced by Python's zlib) for the dynamic-Huffman, fixed-Huffman and Adam7 cases.
#include "lcdui/png.hpp"

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <cstdio>
#include <exception>
#include <stdexcept>
#include <string>
#include <vector>

namespace {

using microemu::lcdui::decode_png;
using microemu::lcdui::decode_png_image;
using microemu::lcdui::is_png;
using Bytes = std::vector<std::uint8_t>;

int g_failures = 0;

void check(bool ok, const std::string& what) {
    if (!ok) {
        std::fprintf(stderr, "FAIL: %s\n", what.c_str());
        ++g_failures;
    }
}

// Runs fn and returns the std::runtime_error message, or a marker if nothing (or another type) was thrown.
template <typename Fn>
std::string error_from(Fn&& fn) {
    try {
        fn();
    } catch (const std::runtime_error& e) {
        return e.what();
    } catch (const std::exception& e) {
        return std::string("non-runtime_error: ") + e.what();
    }
    return "<no exception>";
}

std::uint32_t crc32(const Bytes& data) {
    std::uint32_t c = 0xFFFFFFFFu;
    for (std::uint8_t byte : data) {
        c ^= byte;
        for (int k = 0; k < 8; ++k) c = (c >> 1) ^ ((c & 1u) ? 0xEDB88320u : 0u);
    }
    return ~c;
}

std::uint32_t adler32(const Bytes& data) {
    std::uint32_t a = 1, b = 0;
    for (std::uint8_t byte : data) {
        a = (a + byte) % 65521u;
        b = (b + a) % 65521u;
    }
    return (b << 16) | a;
}

void put_be32(Bytes& out, std::uint32_t v) {
    out.push_back(static_cast<std::uint8_t>(v >> 24));
    out.push_back(static_cast<std::uint8_t>(v >> 16));
    out.push_back(static_cast<std::uint8_t>(v >> 8));
    out.push_back(static_cast<std::uint8_t>(v));
}

void put_chunk(Bytes& out, const std::string& tag, const Bytes& data) {
    Bytes td(tag.begin(), tag.end());
    td.insert(td.end(), data.begin(), data.end());
    put_be32(out, static_cast<std::uint32_t>(data.size()));
    out.insert(out.end(), td.begin(), td.end());
    put_be32(out, crc32(td));
}

Bytes ihdr(std::uint32_t w, std::uint32_t h, std::uint8_t bit_depth, std::uint8_t color_type, std::uint8_t comp,
           std::uint8_t filter, std::uint8_t interlace) {
    Bytes d;
    put_be32(d, w);
    put_be32(d, h);
    d.push_back(bit_depth);
    d.push_back(color_type);
    d.push_back(comp);
    d.push_back(filter);
    d.push_back(interlace);
    return d;
}

// zlib stream made of stored (uncompressed) deflate blocks.
Bytes zlib_stored(const Bytes& raw) {
    Bytes z = {0x78, 0x01};
    std::size_t pos = 0;
    do {
        const std::size_t n = std::min<std::size_t>(65535, raw.size() - pos);
        const bool last = pos + n == raw.size();
        z.push_back(last ? 1 : 0);
        z.push_back(static_cast<std::uint8_t>(n));
        z.push_back(static_cast<std::uint8_t>(n >> 8));
        z.push_back(static_cast<std::uint8_t>(~n));
        z.push_back(static_cast<std::uint8_t>(~n >> 8));
        z.insert(z.end(), raw.begin() + static_cast<std::ptrdiff_t>(pos),
                 raw.begin() + static_cast<std::ptrdiff_t>(pos + n));
        pos += n;
    } while (pos < raw.size());
    put_be32(z, adler32(raw));
    return z;
}

Bytes make_png(const Bytes& ihdr_data, const Bytes* plte, const Bytes& idat, const Bytes* trns) {
    Bytes png = {0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A};
    put_chunk(png, "IHDR", ihdr_data);
    if (plte) put_chunk(png, "PLTE", *plte);
    if (trns) put_chunk(png, "tRNS", *trns);
    put_chunk(png, "IDAT", idat);
    put_chunk(png, "IEND", {});
    return png;
}

std::uint32_t argb(std::uint8_t a, std::uint8_t r, std::uint8_t g, std::uint8_t b) {
    return (std::uint32_t(a) << 24) | (std::uint32_t(r) << 16) | (std::uint32_t(g) << 8) | std::uint32_t(b);
}

std::uint32_t fnv1a_pixels(const std::vector<std::uint32_t>& pixels) {
    std::uint32_t h = 0x811C9DC5u;
    for (std::uint32_t v : pixels) {
        for (int shift = 0; shift < 32; shift += 8) {
            h ^= (v >> shift) & 0xFFu;
            h *= 0x01000193u;
        }
    }
    return h;
}

// ---- vectors produced by Python's zlib (see the commit message for the generator) ----

// 16x12 RGBA, deflate dynamic-Huffman block, Paeth/mixed filters
const std::uint8_t kRgbaDynamic[] = {
    0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D,
    0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x10, 0x00, 0x00, 0x00, 0x0C,
    0x08, 0x06, 0x00, 0x00, 0x00, 0x6B, 0xE7, 0x3D, 0x81, 0x00, 0x00, 0x00,
    0x78, 0x49, 0x44, 0x41, 0x54, 0x78, 0xDA, 0x5D, 0x52, 0x31, 0x6E, 0xC3,
    0x30, 0x0C, 0xA4, 0x9A, 0x64, 0x91, 0x5F, 0x50, 0xA0, 0x0F, 0xC8, 0x92,
    0xC5, 0x1D, 0xAC, 0xD1, 0x35, 0xB2, 0xF4, 0x1F, 0x01, 0x9A, 0xB9, 0x73,
    0x00, 0x4B, 0x4B, 0x97, 0xFC, 0xA0, 0xF1, 0x9C, 0x0F, 0x74, 0x4F, 0x5A,
    0x64, 0x91, 0x87, 0x78, 0xCE, 0x07, 0x8A, 0xBE, 0xC0, 0x1A, 0x92, 0x81,
    0xE5, 0xC9, 0x51, 0x11, 0x94, 0x80, 0x2D, 0x89, 0x47, 0x1E, 0x8F, 0x94,
    0x14, 0x31, 0x59, 0xDF, 0xE6, 0x75, 0x61, 0x3A, 0x52, 0x72, 0x60, 0xF9,
    0x67, 0x5A, 0x2B, 0xBA, 0xB1, 0xD0, 0x07, 0xCB, 0x8A, 0x6A, 0xF8, 0xFB,
    0x10, 0x38, 0xE1, 0xBB, 0xDD, 0x94, 0xC7, 0x03, 0x70, 0x52, 0x81, 0x58,
    0xB2, 0x95, 0x6B, 0x85, 0xAC, 0x37, 0x1D, 0x27, 0xB2, 0x68, 0xB2, 0xB4,
    0x3E, 0x27, 0xF8, 0x91, 0x0C, 0x26, 0x75, 0xBF, 0x2E, 0x00, 0x00, 0x01,
    0x1D, 0x49, 0x44, 0x41, 0x54, 0x42, 0x9D, 0x69, 0x8B, 0xA2, 0x63, 0x00,
    0xA1, 0xE8, 0xC4, 0x91, 0xA1, 0xB4, 0xD0, 0x52, 0xAD, 0x98, 0x9C, 0x24,
    0x0D, 0xAB, 0x18, 0x82, 0x83, 0x39, 0x72, 0x22, 0x8C, 0x8A, 0x43, 0x17,
    0x71, 0xF1, 0x70, 0x04, 0x50, 0xD1, 0xFB, 0x47, 0xAA, 0xAA, 0x93, 0x82,
    0x34, 0x53, 0x74, 0x42, 0xC2, 0x75, 0x4C, 0xB8, 0xF1, 0xA7, 0x15, 0xD5,
    0xA1, 0xE6, 0x0E, 0xB2, 0xB1, 0xD1, 0x3A, 0x53, 0x48, 0x0A, 0xA1, 0xE7,
    0x41, 0x36, 0xD7, 0x20, 0x86, 0x1F, 0x47, 0xF4, 0x0E, 0x3C, 0x91, 0xA0,
    0x20, 0xEC, 0x3A, 0x03, 0xB2, 0x08, 0x50, 0x6A, 0x50, 0x91, 0xAA, 0x66,
    0xD5, 0xD0, 0xAF, 0xA1, 0xCE, 0x79, 0x9F, 0x8B, 0x9A, 0x8E, 0x50, 0x39,
    0xC4, 0xC1, 0x23, 0x6E, 0xCA, 0x23, 0x27, 0x65, 0x26, 0x6F, 0x93, 0xCF,
    0xF9, 0x61, 0x66, 0x9B, 0xE6, 0x85, 0x16, 0x8B, 0x77, 0x32, 0xE6, 0x48,
    0xDB, 0xED, 0xAB, 0x82, 0x1A, 0xFF, 0xFC, 0x51, 0x2E, 0xBE, 0xEF, 0x4B,
    0x24, 0xAE, 0xD7, 0xFA, 0x29, 0xC6, 0x3D, 0xFC, 0x7C, 0xC1, 0x17, 0x15,
    0xA4, 0xAB, 0x42, 0x40, 0x6C, 0xC3, 0x48, 0x92, 0x1F, 0xD8, 0x4D, 0xA1,
    0x1C, 0xC9, 0xC0, 0x20, 0x59, 0x40, 0x02, 0x61, 0x55, 0x49, 0x4B, 0x81,
    0xB9, 0x90, 0xF6, 0x70, 0x01, 0x22, 0x35, 0xE7, 0xF4, 0x61, 0xA0, 0x5A,
    0x02, 0xB1, 0xC7, 0x01, 0x6F, 0x24, 0xBE, 0x93, 0x84, 0xCB, 0x1E, 0xFE,
    0x14, 0x8B, 0xDF, 0x18, 0x95, 0x93, 0x41, 0x41, 0x9C, 0x85, 0xB4, 0x80,
    0xE1, 0xA6, 0x41, 0xB6, 0x9E, 0x28, 0xDD, 0x0A, 0x26, 0xCA, 0x46, 0x45,
    0xFC, 0xFA, 0x4A, 0xF8, 0x8F, 0x1D, 0xFB, 0xA4, 0x22, 0xAD, 0xF8, 0xF8,
    0x0A, 0xFC, 0xC7, 0x90, 0x33, 0x22, 0xB2, 0x76, 0xD3, 0x2C, 0xC9, 0x39,
    0x2E, 0xD1, 0x7B, 0xB3, 0x59, 0xBA, 0xC3, 0x7C, 0xB6, 0xC7, 0x10, 0xA1,
    0x66, 0x75, 0xBE, 0x28, 0xEB, 0xA8, 0xC4, 0x55, 0x5F, 0xCE, 0x2B, 0x75,
    0x5E, 0x5D, 0xF6, 0x8E, 0x9D, 0xC3, 0xE0, 0x11, 0xF7, 0x0B, 0x6B, 0xCD,
    0x1D, 0x0D, 0x41, 0x79, 0x26, 0xFE, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45,
    0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
};

// 3x3 8-bit gray, Adam7 interlaced, fixed-Huffman block
const std::uint8_t kGrayAdam7[] = {
    0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D,
    0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x03, 0x00, 0x00, 0x00, 0x03,
    0x08, 0x00, 0x00, 0x00, 0x01, 0x04, 0x44, 0xDA, 0xF5, 0x00, 0x00, 0x00,
    0x17, 0x49, 0x44, 0x41, 0x54, 0x78, 0x9C, 0x63, 0x61, 0x60, 0x32, 0x63,
    0x8A, 0x9A, 0xC0, 0x22, 0xCD, 0x50, 0xCA, 0xAC, 0x6B, 0x64, 0x0F, 0x00,
    0x0F, 0xF3, 0x02, 0x5E, 0xE3, 0xDA, 0x6E, 0xCD, 0x00, 0x00, 0x00, 0x00,
    0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
};

// 2x2 8-bit RGB, fixed-Huffman block
const std::uint8_t kRgbFixed[] = {
    0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D,
    0x49, 0x48, 0x44, 0x52, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00, 0x02,
    0x08, 0x02, 0x00, 0x00, 0x00, 0xFD, 0xD4, 0x9A, 0x73, 0x00, 0x00, 0x00,
    0x14, 0x49, 0x44, 0x41, 0x54, 0x78, 0xDA, 0x63, 0x64, 0x60, 0x10, 0x3C,
    0xC1, 0xC0, 0xC0, 0xC2, 0x00, 0x24, 0x18, 0x18, 0x00, 0x0C, 0xAB, 0x01,
    0xA7, 0xFC, 0x22, 0x85, 0x25, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E,
    0x44, 0xAE, 0x42, 0x60, 0x82,
};

// ---- tests ----

void test_signature_and_rejects_non_png() {
    const Bytes junk = {1, 2, 3, 4, 5, 6, 7, 8, 9, 10};
    check(!is_png(junk), "is_png is false for junk");
    check(error_from([&] { decode_png(junk); }) == "not a PNG", "junk buffer is rejected with 'not a PNG'");
    const Bytes empty;
    check(error_from([&] { decode_png(empty); }) == "not a PNG", "empty buffer is rejected with 'not a PNG'");
    const Bytes short_sig = {137, 80, 78, 71};
    check(error_from([&] { decode_png(short_sig); }) == "not a PNG", "truncated signature is rejected");
    check(is_png(kGrayAdam7), "is_png accepts a real PNG");
}

void test_stored_rgb_with_sub_filter() {
    // Row 0 uses filter 0 (None); row 1 uses filter 1 (Sub), so its bytes are differences.
    const Bytes raw = {0, 255, 0, 0, 0, 255, 0, 1, 0, 0, 255, 10, 20, 31};
    const Bytes png = make_png(ihdr(2, 2, 8, 2, 0, 0, 0), nullptr, zlib_stored(raw), nullptr);
    const auto out = decode_png(png);
    check(out.width == 2 && out.height == 2, "stored RGB: dimensions");
    const std::vector<std::uint32_t> want = {0xFFFF0000u, 0xFF00FF00u, 0xFF0000FFu, 0xFF0A141Eu};
    check(out.pixels == want, "stored RGB with Sub filter decodes to the expected ARGB values");
}

void test_palette_with_trns() {
    const Bytes plte = {1, 2, 3, 4, 5, 6, 7, 8, 9};
    const Bytes trns = {0x80};  // only palette entry 0 is translucent
    const Bytes raw = {0, 0, 1, 0, 2, 0};
    const auto out = decode_png(make_png(ihdr(2, 2, 8, 3, 0, 0, 0), &plte, zlib_stored(raw), &trns));
    const std::vector<std::uint32_t> want = {0x80010203u, 0xFF040506u, 0xFF070809u, 0x80010203u};
    check(out.pixels == want, "palette PNG with tRNS maps indices and alpha");
}

void test_packed_gray_1_and_2_bit() {
    // 1-bit: samples 1,0,1 packed MSB first -> 0b10100000.
    const auto one = decode_png(make_png(ihdr(3, 1, 1, 0, 0, 0, 0), nullptr, zlib_stored({0, 0xA0}), nullptr));
    const std::vector<std::uint32_t> want1 = {0xFFFFFFFFu, 0xFF000000u, 0xFFFFFFFFu};
    check(one.pixels == want1, "1-bit gray scales samples to 0/255");
    // 2-bit: samples 0,1,2,3 -> 0b00011011; scaled to 0, 85, 170, 255.
    const auto two = decode_png(make_png(ihdr(4, 1, 2, 0, 0, 0, 0), nullptr, zlib_stored({0, 0x1B}), nullptr));
    const std::vector<std::uint32_t> want2 = {0xFF000000u, 0xFF555555u, 0xFFAAAAAAu, 0xFFFFFFFFu};
    check(two.pixels == want2, "2-bit gray scales samples to 0/85/170/255");
}

void test_zlib_dynamic_rgba() {
    const auto out = decode_png(std::vector<std::uint8_t>(kRgbaDynamic, kRgbaDynamic + sizeof(kRgbaDynamic)));
    check(out.width == 16 && out.height == 12, "dynamic RGBA: dimensions");
    check(out.pixels.size() == 16u * 12u, "dynamic RGBA: pixel count");
    check(fnv1a_pixels(out.pixels) == 0xEFAE99EDu, "dynamic-Huffman RGBA matches the expected pixel hash");
}

void test_adam7_interlaced_gray() {
    const auto out = decode_png(std::vector<std::uint8_t>(kGrayAdam7, kGrayAdam7 + sizeof(kGrayAdam7)));
    check(out.width == 3 && out.height == 3, "Adam7 gray: dimensions");
    bool ok = out.pixels.size() == 9;
    for (int y = 0; ok && y < 3; ++y)
        for (int x = 0; x < 3; ++x) {
            const std::uint8_t v = static_cast<std::uint8_t>(((x * 3 + y * 5) * 9) % 256);
            ok = ok && out.pixels[static_cast<std::size_t>(y * 3 + x)] == argb(255, v, v, v);
        }
    check(ok, "Adam7 interlaced gray places every pixel correctly");
}

void test_zlib_fixed_rgb_and_image_wrapper() {
    const std::vector<std::uint8_t> bytes(kRgbFixed, kRgbFixed + sizeof(kRgbFixed));
    const auto out = decode_png(bytes);
    const std::vector<std::uint32_t> want = {argb(255, 0, 0, 17), argb(255, 200, 0, 17), argb(255, 0, 200, 17),
                                             argb(255, 200, 200, 17)};
    check(out.pixels == want, "fixed-Huffman RGB decodes to the expected values");

    const auto img = decode_png_image(bytes);
    check(img.width() == 2 && img.height() == 2, "decode_png_image: dimensions");
    check(img.pixels() == want, "decode_png_image: pixels");
    check(img.is_opaque(), "decode_png_image: every pixel has alpha 255, so the lazy IsOpaque check reports opaque");
}

void test_rejects_unsupported_and_invalid() {
    const Bytes idat = zlib_stored({0, 0, 0, 0, 0});
    const auto expect = [&](const Bytes& png, const std::string& reason, const std::string& what) {
        check(error_from([&] { decode_png(png); }) == reason, what);
    };
    expect(make_png(ihdr(1, 1, 8, 5, 0, 0, 0), nullptr, idat, nullptr), "unsupported PNG color type 5",
           "colour type 5 is rejected");
    expect(make_png(ihdr(1, 1, 3, 0, 0, 0, 0), nullptr, idat, nullptr), "unsupported PNG bit depth 3",
           "bit depth 3 is rejected");
    expect(make_png(ihdr(1, 1, 1, 2, 0, 0, 0), nullptr, idat, nullptr), "unsupported packed PNG color type",
           "1-bit RGB is rejected as packed");
    expect(make_png(ihdr(1, 1, 8, 0, 0, 0, 2), nullptr, idat, nullptr), "unsupported PNG interlace 2",
           "interlace method 2 is rejected");
    expect(make_png(ihdr(1, 1, 8, 0, 1, 0, 0), nullptr, idat, nullptr), "unsupported PNG compression/filter",
           "non-zero compression method is rejected");
    expect(make_png(ihdr(1, 1, 8, 3, 0, 0, 0), nullptr, idat, nullptr), "palette PNG has no PLTE",
           "palette image without PLTE is rejected");
    expect(make_png(ihdr(0, 1, 8, 0, 0, 0, 0), nullptr, idat, nullptr), "bad PNG size", "zero width is rejected");
    expect(make_png(ihdr(1, 1, 8, 0, 0, 0, 0), nullptr, Bytes{}, nullptr), "PNG has no image data",
           "missing IDAT is rejected");
    expect(make_png(ihdr(1, 1, 8, 0, 0, 0, 0), nullptr, zlib_stored({5, 0}), nullptr), "bad PNG filter 5",
           "unknown scanline filter is rejected");

    Bytes cut(kRgbFixed, kRgbFixed + sizeof(kRgbFixed));
    cut.resize(cut.size() - 20);  // ends inside the IDAT chunk
    check(error_from([&] { decode_png(cut); }) == "bad PNG chunk", "truncated IDAT chunk is rejected");

    // Documents current C# behaviour: gray+alpha falls into the RGB branch, reads past the end of
    // the scanline buffer on the last pixel and throws. Update this test if that is ever fixed.
    expect(make_png(ihdr(2, 1, 8, 4, 0, 0, 0), nullptr, zlib_stored({0, 10, 255, 20, 128}), nullptr),
           "short PNG image data", "gray+alpha throws as the C# decoder does");
}

}  // namespace

int main() {
    test_signature_and_rejects_non_png();
    test_stored_rgb_with_sub_filter();
    test_palette_with_trns();
    test_packed_gray_1_and_2_bit();
    test_zlib_dynamic_rgba();
    test_adam7_interlaced_gray();
    test_zlib_fixed_rgb_and_image_wrapper();
    test_rejects_unsupported_and_invalid();
    if (g_failures != 0) {
        std::fprintf(stderr, "png_test: %d check(s) failed\n", g_failures);
        return 1;
    }
    std::printf("png_test: all checks passed\n");
    return 0;
}
