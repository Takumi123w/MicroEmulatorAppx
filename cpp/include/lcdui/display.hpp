// Port of uwp-template/Lcdui/Display.cs: javax.microedition.lcdui.Display. Holds the current
// screen, routes key and pointer input, paints frames, runs callSerially and times alerts.
//
// Frame output: the host reads frame() (ARGB, screen_width x screen_height) after the frame-ready
// callback. The host calls tick() from its timer and render() when a repaint was requested.
#pragma once

#include <atomic>
#include <cstdint>
#include <deque>
#include <functional>
#include <vector>

#include "lcdui/displayable.hpp"

namespace microemu::lcdui {

class Alert;

class Display {
public:
    Display();

    void reset();

    const std::vector<std::uint32_t>& frame() const noexcept { return frame_; }

    // Raised on the thread that calls render() when a new frame is ready.
    std::function<void()> on_frame_ready;
    // Raised when a non-Canvas text input (TextField or TextBox) is activated or dismissed.
    std::function<void(void*)> on_text_input_requested;
    std::function<void()> on_text_input_dismissed;

    Displayable* current() const noexcept { return current_; }
    bool is_shown(const Displayable& d) const noexcept { return current_ == &d; }
    bool is_full_screen_mode() const noexcept { return current_ != nullptr && current_->is_full_screen_mode(); }
    bool is_color() const noexcept { return true; }
    int num_colors() const noexcept { return 1 << 24; }
    int num_alpha_levels() const noexcept { return 256; }

    void set_current(Displayable* next);
    // Shows an alert for its timeout, then shows next (MIDP setCurrent(Alert, Displayable)).
    void set_current(Alert& alert, Displayable& next);

    // Runs action on the display's thread during the next tick. Calls run in order.
    void call_serially(std::function<void()> action);

    void request_repaint() noexcept { repaint_pending_.store(true); }

    // Runs queued calls, moves tickers and times out alerts. ms is the time since the last call.
    void tick(long long ms);

    // Paints the current screen into the frame if a repaint was requested.
    void render();

    void key_pressed(int key_code);
    void key_released(int key_code);
    void key_repeated(int key_code);
    void pointer_pressed(int x, int y);
    void pointer_released(int x, int y);
    void pointer_dragged(int x, int y);

    void notify_text_input_requested(void* target);
    void notify_text_input_dismissed();

private:
    static constexpr int TICKER_PIXELS_PER_SECOND = 40;

    void clear_frame_white();

    Displayable* current_ = nullptr;
    std::atomic<bool> repaint_pending_{false};
    bool painted_once_ = false;
    long long ticker_remainder_ = 0;
    std::deque<std::function<void()>> serial_;
    std::vector<std::uint32_t> frame_;
};

}  // namespace microemu::lcdui
