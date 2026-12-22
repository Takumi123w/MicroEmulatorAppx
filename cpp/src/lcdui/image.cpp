#include "lcdui/image.hpp"

#include <algorithm>
#include <list>
#include <map>
#include <mutex>
#include <span>
#include <stdexcept>

#include "lcdui/graphics.hpp"
#include "lcdui/png.hpp"

namespace microemu::lcdui {

namespace {

constexpr std::size_t MAX_CACHED_IMAGE_BYTES = 12u * 1024u * 1024u;

std::mutex& cache_mutex() {
    static std::mutex m;
    return m;
}

Image::ResourceLoader& loader_slot() {
    static Image::ResourceLoader loader;
    return loader;
}

// Decoded named resources, oldest first, with the total pixel bytes they hold.
struct ResourceCache {
    std::map<std::string, std::shared_ptr<const Image>> by_name;
    std::list<std::string> order;
    std::size_t bytes = 0;
};

ResourceCache& resource_cache() {
    static ResourceCache cache;
    return cache;
}

bool is_png(const std::uint8_t* data, std::size_t length) {
    static const std::uint8_t sig[8] = {0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A};
    return length >= 8 && std::equal(sig, sig + 8, data);
}

}  // namespace

Image::Image(int width, int height, std::vector<std::uint32_t> pixels, bool opaque_hint)
    : width_(width), height_(height), pixels_(std::move(pixels)), opaque_state_(opaque_hint ? 1 : 0) {}

Image::Image(Image&& other) noexcept
    : width_(other.width_), height_(other.height_), pixels_(std::move(other.pixels_)),
      mutable_(other.mutable_), opaque_state_(other.opaque_state_), graphics_(std::move(other.graphics_)) {}

Image& Image::operator=(Image&& other) noexcept {
    if (this != &other) {
        width_ = other.width_;
        height_ = other.height_;
        pixels_ = std::move(other.pixels_);
        mutable_ = other.mutable_;
        opaque_state_ = other.opaque_state_;
        graphics_ = std::move(other.graphics_);
    }
    return *this;
}

Image::~Image() = default;

bool Image::is_opaque() const {
    if (mutable_) return false;
    if (opaque_state_ != 0) return opaque_state_ > 0;
    for (std::uint32_t p : pixels_) {
        if ((p & 0xFF000000u) != 0xFF000000u) {
            opaque_state_ = -1;
            return false;
        }
    }
    opaque_state_ = 1;
    return true;
}

Graphics& Image::get_graphics() {
    if (!mutable_) throw std::runtime_error("image is immutable");
    if (!graphics_) {
        graphics_ = std::make_shared<Graphics>(pixels_.data(), width_, height_);
    }
    return *graphics_;
}

Image Image::create_mutable(int width, int height) {
    if (width <= 0 || height <= 0) throw std::invalid_argument("image size must be positive");
    Image img(width, height, std::vector<std::uint32_t>(static_cast<std::size_t>(width) * height, 0u), false);
    img.mutable_ = true;
    return img;
}

Image Image::copy_mutable(const Image& src) {
    Image copy(src.width_, src.height_, src.pixels_, false);
    copy.mutable_ = true;
    return copy;
}

Image Image::region(const Image& src, int x, int y, int width, int height, int transform) {
    if (width <= 0 || height <= 0 || x < 0 || y < 0 || x + width > src.width_ || y + height > src.height_) {
        throw std::out_of_range("region");
    }
    bool swap = (transform & 4) != 0;
    int dw = swap ? height : width;
    int dh = swap ? width : height;
    Image tmp = create_mutable(dw, dh);
    tmp.get_graphics().draw_region(src, x, y, width, height, transform, 0, 0, Graphics::TOP | Graphics::LEFT);
    return Image(dw, dh, std::move(tmp.pixels_), false);
}

Image Image::from_rgb(const std::vector<std::uint32_t>& rgb, int width, int height, bool process_alpha) {
    if (width <= 0 || height <= 0) throw std::invalid_argument("bad createRGBImage arguments");
    std::size_t n = static_cast<std::size_t>(width) * static_cast<std::size_t>(height);
    if (rgb.size() < n) throw std::invalid_argument("rgb array too small");
    std::vector<std::uint32_t> pixels(n);
    for (std::size_t i = 0; i < n; ++i) {
        std::uint32_t p = rgb[i];
        pixels[i] = process_alpha ? p : (0xFF000000u | (p & 0x00FFFFFFu));
    }
    return Image(width, height, std::move(pixels), false);
}

Image Image::from_bytes(const std::uint8_t* data, std::size_t length) {
    if (data == nullptr) throw std::invalid_argument("data");
    if (!is_png(data, length)) throw std::runtime_error("unsupported or invalid image data (only PNG is ported)");
    return decode_png_image(std::span<const std::uint8_t>(data, length));
}

void Image::set_resource_loader(ResourceLoader loader) {
    std::lock_guard<std::mutex> lock(cache_mutex());
    // A new jar means new resources: decoded images from the previous jar must not be reused.
    ResourceCache& cache = resource_cache();
    cache.by_name.clear();
    cache.order.clear();
    cache.bytes = 0;
    loader_slot() = std::move(loader);
}

std::shared_ptr<const Image> Image::from_resource(const std::string& name) {
    {
        std::lock_guard<std::mutex> lock(cache_mutex());
        auto it = resource_cache().by_name.find(name);
        if (it != resource_cache().by_name.end()) return it->second;
    }

    ResourceLoader loader;
    {
        std::lock_guard<std::mutex> lock(cache_mutex());
        loader = loader_slot();
    }
    if (!loader) throw std::runtime_error("no jar resource loader is installed");

    std::optional<std::vector<std::uint8_t>> data = loader(name);
    if (!data) {
        // MIDP: a missing resource is an IOException, and apps rely on it to draw their own fallback.
        throw std::runtime_error("resource not found: " + name);
    }
    auto img = std::make_shared<const Image>(from_bytes(data->data(), data->size()));
    std::size_t img_bytes = img->pixels().size() * 4;

    std::lock_guard<std::mutex> lock(cache_mutex());
    ResourceCache& cache = resource_cache();
    auto existing = cache.by_name.find(name);
    if (existing != cache.by_name.end()) return existing->second;
    if (img_bytes <= MAX_CACHED_IMAGE_BYTES) {
        while (cache.bytes + img_bytes > MAX_CACHED_IMAGE_BYTES && !cache.order.empty()) {
            std::string oldest = cache.order.front();
            cache.order.pop_front();
            auto old = cache.by_name.find(oldest);
            if (old != cache.by_name.end()) {
                cache.bytes -= old->second->pixels().size() * 4;
                cache.by_name.erase(old);
            }
        }
        cache.by_name[name] = img;
        cache.order.push_back(name);
        cache.bytes += img_bytes;
    }
    return img;
}

}  // namespace microemu::lcdui
