// Port of uwp-template/Lcdui/Png.cs and the PNG path of Image.CreateImage: a minimal PNG
// decoder for J2ME jar resources. Pixels are ARGB (0xAARRGGBB), row major.
//
// Supports non-interlaced and Adam7-interlaced PNGs with bit depths 1/2/4/8/16 in
// grayscale, RGB, palette, gray+alpha and RGBA colour types, as the C# decoder does.
// There is no encoder: the C# file only decodes.
#pragma once

#include <cstdint>
#include <span>
#include <vector>

#include "lcdui/image.hpp"

namespace microemu::lcdui {

struct PngPixels {
    int width = 0;
    int height = 0;
    std::vector<std::uint32_t> pixels;  // ARGB (0xAARRGGBB), row major, width * height entries
};

// True when the buffer starts with the 8-byte PNG signature (Image.IsPng in C#).
bool is_png(std::span<const std::uint8_t> data) noexcept;

// Decodes a PNG held in `data`. Invalid or unsupported input throws std::runtime_error whose
// message is the same reason text the C# decoder uses (for example "not a PNG" or
// "unsupported PNG bit depth 3").
PngPixels decode_png(std::span<const std::uint8_t> data);

// The PNG branch of Image.CreateImage: decodes and wraps the pixels in an Image. As in the
// C# code, the result is built with is_opaque = false.
Image decode_png_image(std::span<const std::uint8_t> data);

}  // namespace microemu::lcdui
