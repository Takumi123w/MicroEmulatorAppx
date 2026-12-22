#include "lcdui/game_canvas.hpp"

#include <algorithm>

#include "lcdui/display.hpp"
#include "lcdui/frame_lock.hpp"
#include "lcdui/graphics.hpp"

namespace microemu::lcdui {

GameCanvas::GameCanvas(bool suppress_key_events)
    : suppress_key_events_(suppress_key_events),
      buffer_(Image::create_mutable(screen_width, screen_height)),
      front_(Image::create_mutable(screen_width, screen_height)) {
    // Both buffers start white, the background the display clears to.
    std::fill(buffer_.mutable_pixels().begin(), buffer_.mutable_pixels().end(), 0xFFFFFFFFu);
    std::fill(front_.mutable_pixels().begin(), front_.mutable_pixels().end(), 0xFFFFFFFFu);
}

Graphics& GameCanvas::get_graphics() { return buffer_.get_graphics(); }

void GameCanvas::flush_graphics(int x, int y, int w, int h) {
    int x0 = std::max(0, x), y0 = std::max(0, y);
    int x1 = std::min(screen_width, x + w), y1 = std::min(screen_height, y + h);
    if (x0 >= x1 || y0 >= y1) return;
    {
        std::lock_guard<std::mutex> lock(frame_mutex());
        const std::uint32_t* src = buffer_.pixels().data();
        std::uint32_t* dst = front_.mutable_pixels().data();
        if (x0 == 0 && x1 == screen_width) {
            std::size_t start = static_cast<std::size_t>(y0) * screen_width;
            std::size_t count = static_cast<std::size_t>(y1 - y0) * screen_width;
            std::copy(src + start, src + start + count, dst + start);
        } else {
            int span = x1 - x0;
            for (int row = y0; row < y1; ++row) {
                std::size_t off = static_cast<std::size_t>(row) * screen_width + x0;
                std::copy(src + off, src + off + span, dst + off);
            }
        }
    }
    repaint();
}

void GameCanvas::flush_graphics() { flush_graphics(0, 0, screen_width, screen_height); }

int GameCanvas::get_key_states() {
    std::lock_guard<std::mutex> lock(keys_mutex_);
    // Keys pressed since the last call (even if already released) plus keys still down.
    int ret = latched_key_state_ | actual_key_state_;
    latched_key_state_ = 0;
    return ret;
}

void GameCanvas::set_key_state(int key_code, bool down) {
    int action = get_game_action(key_code);
    if (action == 0) return;
    int bit = 1 << action;
    std::lock_guard<std::mutex> lock(keys_mutex_);
    if (down) {
        latched_key_state_ |= bit;
        actual_key_state_ |= bit;
    } else {
        actual_key_state_ &= ~bit;
    }
}

const std::uint32_t* GameCanvas::front_buffer_pixels() const {
    return shows_front_buffer() ? front_.pixels().data() : nullptr;
}

}  // namespace microemu::lcdui
