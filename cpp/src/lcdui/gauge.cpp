#include "lcdui/gauge.hpp"

#include <algorithm>
#include <cmath>
#include <stdexcept>

#include "lcdui/game_action.hpp"

namespace microemu::lcdui {

namespace {
constexpr std::uint32_t kBlack = 0xFF000000u;
constexpr std::uint32_t kBlue = 0xFF3399FFu;
}  // namespace

Gauge::Gauge(std::u16string label, bool interactive, int max_value, int initial_value)
    : Item(std::move(label)), interactive_(interactive) {
    set_max_value_internal(max_value);
    set_value(initial_value);
}

void Gauge::set_value(int value) {
    if (max_value_ == INDEFINITE) {
        if (value != CONTINUOUS_IDLE && value != INCREMENTAL_IDLE && value != CONTINUOUS_RUNNING &&
            value != INCREMENTAL_UPDATING) {
            throw std::invalid_argument("indefinite gauge needs a state value");
        }
        running_state_ = value;
        value_ = value;
    } else {
        if (value < 0 || value > max_value_) throw std::invalid_argument("value outside 0..max");
        value_ = value;
    }
    changed();
}

void Gauge::set_max_value(int max_value) {
    set_max_value_internal(max_value);
    changed();
}

void Gauge::set_max_value_internal(int max_value) {
    if (max_value <= 0 && max_value != INDEFINITE) throw std::invalid_argument("max must be positive or INDEFINITE");
    max_value_ = max_value;
    if (max_value == INDEFINITE) {
        value_ = CONTINUOUS_IDLE;
        running_state_ = CONTINUOUS_IDLE;
    } else if (value_ > max_value) {
        value_ = max_value;
    }
}

void Gauge::handle_tap(int local_x, int local_body_y, int width) {
    (void)local_body_y;
    if (!interactive_ || max_value_ == INDEFINITE) return;
    int bar_w = std::max(1, width - 2);
    int clamped_x = std::max(0, std::min(bar_w, local_x - 1));
    // C# Math.Round(double) rounds half to even; nearbyint uses the same default rounding mode.
    int new_val = static_cast<int>(std::nearbyint(static_cast<double>(clamped_x) * max_value_ / bar_w));
    if (new_val != value_) {
        set_value(new_val);
        notify_state_changed();
    }
}

bool Gauge::handle_key(int key_code) {
    if (!interactive_ || max_value_ == INDEFINITE) return false;
    int ga = GameAction::FromKeyCode(key_code);
    if (ga == GameAction::LEFT && value_ > 0) set_value(value_ - 1);
    else if (ga == GameAction::RIGHT && value_ < max_value_) set_value(value_ + 1);
    else return false;
    notify_state_changed();
    return true;
}

void Gauge::on_tick(long long ms) {
    if (max_value_ != INDEFINITE) return;
    bool running = running_state_ == CONTINUOUS_RUNNING || running_state_ == INCREMENTAL_UPDATING;
    if (!running) return;
    animation_ += ms;
    if (animation_ >= FRAME_MS) {
        animation_ %= FRAME_MS;
        changed();
    }
}

int Gauge::body_height(int width) const {
    (void)width;
    return BAR_HEIGHT + 2;
}

void Gauge::paint_body(Graphics& g, int y, int width, bool focused) {
    int bar_w = std::max(1, width - 2);
    int x = 1;
    g.set_argb_color(kBlack);
    g.draw_rect(x - 1, y, bar_w + 1, BAR_HEIGHT + 1);
    if (max_value_ == INDEFINITE) {
        bool running = running_state_ == CONTINUOUS_RUNNING || running_state_ == INCREMENTAL_UPDATING;
        int seg = std::max(4, bar_w / 4);
        long long range = bar_w + seg;
        int pos = running ? static_cast<int>((animation_ * range / FRAME_MS) % range) - seg : 0;
        g.set_argb_color(kBlue);
        int left = std::max(0, pos);
        int right = std::min(bar_w, pos + seg);
        if (right > left) g.fill_rect(x + left, y + 1, right - left, BAR_HEIGHT - 1);
        return;
    }
    int filled = max_value_ == 0 ? 0 : static_cast<int>(static_cast<long long>(value_) * bar_w / max_value_);
    g.set_argb_color(kBlue);
    if (filled > 0) g.fill_rect(x, y + 1, filled, BAR_HEIGHT - 1);
    if (focused && interactive_) {
        g.set_argb_color(kBlack);
        g.draw_rect(x - 1, y - 1, bar_w + 3, BAR_HEIGHT + 3);
    }
}

}  // namespace microemu::lcdui
