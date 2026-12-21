#include "microemu_cxx.hpp"

namespace microemu::cxx {

namespace {
constexpr int kAbiVersion = 1;
}

EmulatorEngine::EmulatorEngine(int width, int height)
    : fb_{width > 0 ? width : 240, height > 0 ? height : 320, {}} {
    fb_.argb.assign(static_cast<std::size_t>(fb_.width) * static_cast<std::size_t>(fb_.height), 0xFF000000u);
}

void EmulatorEngine::clear(std::uint32_t argb) {
    std::fill(fb_.argb.begin(), fb_.argb.end(), argb);
}

void EmulatorEngine::fill_rect(int x, int y, int w, int h, std::uint32_t argb) {
    if (w <= 0 || h <= 0) {
        return;
    }
    const int x0 = x < 0 ? 0 : x;
    const int y0 = y < 0 ? 0 : y;
    const int x1 = (x + w) > fb_.width ? fb_.width : (x + w);
    const int y1 = (y + h) > fb_.height ? fb_.height : (y + h);
    for (int py = y0; py < y1; ++py) {
        auto* row = fb_.argb.data() + static_cast<std::size_t>(py) * static_cast<std::size_t>(fb_.width);
        for (int px = x0; px < x1; ++px) {
            row[px] = argb;
        }
    }
}

std::size_t EmulatorEngine::entry_count() const noexcept {
    return entries_.size();
}

BridgeStatus EmulatorEngine::status() const noexcept {
    return BridgeStatus{
        kAbiVersion,
        true,
        steps_,
        entries_.size(),
    };
}

}  // namespace microemu::cxx
