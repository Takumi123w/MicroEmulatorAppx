// Port of the pixel-holding part of uwp-template/Lcdui/Image.cs. Pixels are ARGB (0xAARRGGBB).
// The PNG decoder and the Windows bitmap bridge are added with their own ports.
#pragma once

#include <cstdint>
#include <utility>
#include <vector>

namespace microemu::lcdui {

class Image {
public:
    Image(int width, int height, std::vector<std::uint32_t> pixels, bool is_opaque)
        : width_(width), height_(height), pixels_(std::move(pixels)), is_opaque_(is_opaque) {}

    int width() const noexcept { return width_; }
    int height() const noexcept { return height_; }
    const std::vector<std::uint32_t>& pixels() const noexcept { return pixels_; }
    bool is_opaque() const noexcept { return is_opaque_; }

private:
    int width_;
    int height_;
    std::vector<std::uint32_t> pixels_;
    bool is_opaque_;
};

}  // namespace microemu::lcdui
