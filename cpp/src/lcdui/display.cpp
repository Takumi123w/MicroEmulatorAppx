#include "lcdui/display.hpp"

#include <algorithm>
#include <stdexcept>

#include "lcdui/alert.hpp"
#include "lcdui/canvas.hpp"
#include "lcdui/frame_lock.hpp"

namespace microemu::lcdui {

namespace {
constexpr std::uint32_t kWhite = 0xFFFFFFFFu;
}  // namespace

Display::Display()
    : frame_(static_cast<std::size_t>(Displayable::screen_width) * static_cast<std::size_t>(Displayable::screen_height)) {}

void Display::reset() {
    notify_text_input_dismissed();
    if (current_ != nullptr) current_->hide_notify_internal();
    current_ = nullptr;
    repaint_pending_.store(false);
    painted_once_ = false;
    ticker_remainder_ = 0;
    serial_.clear();
    frame_.assign(static_cast<std::size_t>(Displayable::screen_width) * static_cast<std::size_t>(Displayable::screen_height), 0);
}

void Display::set_current(Displayable* next) {
    if (current_ == next) return;
    notify_text_input_dismissed();
    if (current_ != nullptr) current_->hide_notify_internal();
    current_ = next;
    painted_once_ = false;
    if (next != nullptr) next->show_notify_internal(*this);
    request_repaint();
}

void Display::set_current(Alert& alert, Displayable& next) {
    alert.set_next(&next);
    alert.reset_timer();
    set_current(&alert);
}

void Display::call_serially(std::function<void()> action) {
    if (!action) throw std::invalid_argument("action");
    serial_.push_back(std::move(action));
}

void Display::tick(long long ms) {
    while (!serial_.empty()) {
        auto action = std::move(serial_.front());
        serial_.pop_front();
        action();
    }
    if (ms <= 0 || current_ == nullptr) return;

    if (auto* alert = dynamic_cast<Alert*>(current_)) {
        if (alert->next() != nullptr && alert->advance(ms)) {
            set_current(alert->next());
            return;
        }
    }

    if (current_->ticker() != nullptr) {
        ticker_remainder_ += ms * TICKER_PIXELS_PER_SECOND;
        int pixels = static_cast<int>(ticker_remainder_ / 1000);
        ticker_remainder_ %= 1000;
        if (pixels > 0) {
            current_->ticker()->advance(pixels);
            request_repaint();
        }
    }
}

void Display::clear_frame_white() {
    std::fill(frame_.begin(), frame_.end(), kWhite);
}

void Display::render() {
    if (!repaint_pending_.load() || current_ == nullptr) return;
    repaint_pending_.store(false);

    int w = Displayable::screen_width;
    int h = Displayable::screen_height;
    std::size_t want = static_cast<std::size_t>(w) * static_cast<std::size_t>(h);
    if (frame_.size() != want) {
        frame_.assign(want, 0);
        painted_once_ = false;
    }

    int top = current_->content_top();
    bool skip_decorations = false;
    const std::uint32_t* front = current_->front_buffer_pixels();
    if (front != nullptr) {
        // A GameCanvas shows the last frame it flushed.
        int rows = std::min(current_->height(), h - top);
        std::lock_guard<std::mutex> lock(frame_mutex());
        if (top == 0 && rows == h) {
            // The front buffer fills the whole screen, so the white clear would only be overwritten.
            std::copy(front, front + want, frame_.begin());
            skip_decorations = current_->is_full_screen_mode() && current_->ticker() == nullptr;
        } else {
            clear_frame_white();
            for (int r = 0; r < rows; ++r) {
                std::copy(front + static_cast<std::size_t>(r) * w, front + static_cast<std::size_t>(r + 1) * w,
                          frame_.begin() + static_cast<std::size_t>(top + r) * w);
            }
        }
        painted_once_ = true;
    } else {
        if (dynamic_cast<Canvas*>(current_) == nullptr || !painted_once_) clear_frame_white();
        Graphics content(frame_.data(), w, h);
        content.translate(0, top);
        content.set_clip(0, 0, current_->width(), current_->height());
        if (!current_->try_paint(content)) {
            repaint_pending_.store(true);
            return;
        }
        painted_once_ = true;
    }

    if (!skip_decorations) {
        Graphics decorations(frame_.data(), w, h);
        current_->paint_decorations(decorations);
    }

    if (on_frame_ready) on_frame_ready();
}

void Display::key_pressed(int key_code) {
    if (current_ == nullptr) return;
    current_->set_key_state(key_code, true);
    if (current_->handle_command_key(key_code)) {
        request_repaint();
        return;
    }
    if (auto* c = dynamic_cast<Canvas*>(current_)) c->key_pressed(key_code);
    else current_->handle_key(key_code);
}

void Display::key_released(int key_code) {
    if (current_ == nullptr) return;
    current_->set_key_state(key_code, false);
    if (auto* c = dynamic_cast<Canvas*>(current_)) c->key_released(key_code);
}

void Display::key_repeated(int key_code) {
    if (auto* c = dynamic_cast<Canvas*>(current_)) c->key_repeated(key_code);
}

void Display::pointer_pressed(int x, int y) {
    if (current_ == nullptr) return;
    if (auto* c = dynamic_cast<Canvas*>(current_)) c->pointer_pressed(x, y);
    else current_->handle_pointer_pressed(x, y);
}

void Display::pointer_released(int x, int y) {
    if (current_ == nullptr) return;
    if (auto* c = dynamic_cast<Canvas*>(current_)) c->pointer_released(x, y);
    else current_->handle_pointer_released(x, y);
}

void Display::pointer_dragged(int x, int y) {
    if (current_ == nullptr) return;
    if (auto* c = dynamic_cast<Canvas*>(current_)) c->pointer_dragged(x, y);
    else current_->handle_pointer_dragged(x, y);
}

void Display::notify_text_input_requested(void* target) {
    if (on_text_input_requested) on_text_input_requested(target);
}

void Display::notify_text_input_dismissed() {
    if (on_text_input_dismissed) on_text_input_dismissed();
}

}  // namespace microemu::lcdui
