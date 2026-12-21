#include "microemu_cxx.hpp"

#include <algorithm>
#include <cmath>
#include <cstdlib>

namespace microemu::cxx {

namespace {
constexpr int kAbiVersion = 2;
}

EmulatorEngine::EmulatorEngine(int width, int height)
    : fb_{width > 0 ? width : 240, height > 0 ? height : 320, {}},
      depth_(static_cast<std::size_t>(width > 0 ? width : 240) *
                 static_cast<std::size_t>(height > 0 ? height : 320),
             1.0f) {
    fb_.argb.assign(static_cast<std::size_t>(fb_.width) * static_cast<std::size_t>(fb_.height), 0xFF000000u);
}

void EmulatorEngine::clear(std::uint32_t argb) {
    std::fill(fb_.argb.begin(), fb_.argb.end(), argb);
}

void EmulatorEngine::fill_rect(int x, int y, int w, int h, std::uint32_t argb) {
    if (w <= 0 || h <= 0) {
        return;
    }
    const int x0 = std::max(0, x);
    const int y0 = std::max(0, y);
    const int x1 = std::min(fb_.width, x + w);
    const int y1 = std::min(fb_.height, y + h);
    for (int py = y0; py < y1; ++py) {
        auto* row = fb_.argb.data() + static_cast<std::size_t>(py) * static_cast<std::size_t>(fb_.width);
        for (int px = x0; px < x1; ++px) {
            row[px] = argb;
        }
    }
}

void EmulatorEngine::draw_line(int x0, int y0, int x1, int y1, std::uint32_t argb) {
    int dx = std::abs(x1 - x0);
    int sx = x0 < x1 ? 1 : -1;
    int dy = -std::abs(y1 - y0);
    int sy = y0 < y1 ? 1 : -1;
    int err = dx + dy;

    for (;;) {
        if (x0 >= 0 && x0 < fb_.width && y0 >= 0 && y0 < fb_.height) {
            fb_.argb[static_cast<std::size_t>(y0) * static_cast<std::size_t>(fb_.width) + static_cast<std::size_t>(x0)] = argb;
        }
        if (x0 == x1 && y0 == y1) {
            break;
        }
        const int e2 = 2 * err;
        if (e2 >= dy) {
            err += dy;
            x0 += sx;
        }
        if (e2 <= dx) {
            err += dx;
            y0 += sy;
        }
    }
}

void EmulatorEngine::draw_text_glyph_box(int x, int y, const std::string& text, std::uint32_t argb) {
    const int glyph_w = 6;
    const int glyph_h = 8;
    for (std::size_t i = 0; i < text.size(); ++i) {
        const int gx = x + static_cast<int>(i) * (glyph_w + 1);
        fill_rect(gx, y, glyph_w, glyph_h, argb);
    }
}

std::size_t EmulatorEngine::entry_count() const noexcept {
    return entries_.size();
}

void EmulatorEngine::key_press(int key_code) {
    if (key_code >= 0 && key_code < 32) {
        active_keys_ |= (1u << static_cast<unsigned>(key_code));
    }
}

void EmulatorEngine::key_release(int key_code) {
    if (key_code >= 0 && key_code < 32) {
        active_keys_ &= ~(1u << static_cast<unsigned>(key_code));
    }
}

bool EmulatorEngine::is_key_down(int key_code) const noexcept {
    if (key_code < 0 || key_code >= 32) {
        return false;
    }
    return (active_keys_ & (1u << static_cast<unsigned>(key_code))) != 0;
}

BridgeStatus EmulatorEngine::status() const noexcept {
    return BridgeStatus{
        kAbiVersion,
        true,
        steps_,
        entries_.size(),
        true,
    };
}

}  // namespace microemu::cxx
