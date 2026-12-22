// Port of uwp-template/Lcdui/Image.cs: javax.microedition.lcdui.Image. Pixels are ARGB
// (0xAARRGGBB). Immutable images come from PNG data or RGB arrays; mutable images are offscreen
// buffers with a Graphics object for drawing into them.
#pragma once

#include <cstdint>
#include <functional>
#include <memory>
#include <optional>
#include <string>
#include <utility>
#include <vector>

namespace microemu::lcdui {

class Graphics;

class Image {
public:
    // Immutable image from decoded pixels. opaque_hint == true means every pixel is known to have
    // alpha 255; false means unknown and is computed on first use (as in the C# lazy check).
    Image(int width, int height, std::vector<std::uint32_t> pixels, bool opaque_hint);

    Image(Image&&) noexcept;
    Image& operator=(Image&&) noexcept;
    Image(const Image&) = delete;
    Image& operator=(const Image&) = delete;
    ~Image();

    int width() const noexcept { return width_; }
    int height() const noexcept { return height_; }
    const std::vector<std::uint32_t>& pixels() const noexcept { return pixels_; }
    std::vector<std::uint32_t>& mutable_pixels() noexcept { return pixels_; }

    bool is_mutable() const noexcept { return mutable_; }
    // True when every pixel has alpha 255. Always false for mutable images.
    bool is_opaque() const;

    // Graphics for a mutable image. Throws std::runtime_error for an immutable image.
    Graphics& get_graphics();

    // Mutable image of the given size (MIDP createImage(w, h)). Throws for a non-positive size.
    static Image create_mutable(int width, int height);

    // Mutable copy of src (MIDP createImage(Image)).
    static Image copy_mutable(const Image& src);

    // Region of src with a transform 0..7, as an immutable image (MIDP createImage(Image,x,y,w,h,t)).
    static Image region(const Image& src, int x, int y, int width, int height, int transform);

    // Immutable image from an ARGB array (MIDP createRGBImage).
    static Image from_rgb(const std::vector<std::uint32_t>& rgb, int width, int height, bool process_alpha);

    // Loads a named resource through the resource loader and caches it (MIDP createImage(String)).
    // Throws std::runtime_error when no loader is installed or the resource is missing.
    using ResourceLoader = std::function<std::optional<std::vector<std::uint8_t>>(const std::string&)>;
    static void set_resource_loader(ResourceLoader loader);
    static std::shared_ptr<const Image> from_resource(const std::string& name);

    // Image from encoded bytes (PNG only in this port). Throws std::runtime_error otherwise.
    static Image from_bytes(const std::uint8_t* data, std::size_t length);

private:
    int width_;
    int height_;
    std::vector<std::uint32_t> pixels_;
    bool mutable_ = false;
    mutable int opaque_state_ = 0;  // 0 unknown, 1 opaque, -1 has transparency
    std::shared_ptr<Graphics> graphics_;
};

}  // namespace microemu::lcdui
