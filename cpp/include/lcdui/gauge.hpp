// Port of uwp-template/Lcdui/Gauge.cs: javax.microedition.lcdui.Gauge, a bar showing a value or an
// indefinite animation. An interactive gauge changes its value with LEFT and RIGHT while focused.
#pragma once

#include "lcdui/item.hpp"

namespace microemu::lcdui {

class Gauge : public Item {
public:
    static constexpr int INDEFINITE = -1;
    static constexpr int CONTINUOUS_IDLE = 0;
    static constexpr int INCREMENTAL_IDLE = 1;
    static constexpr int CONTINUOUS_RUNNING = 2;
    static constexpr int INCREMENTAL_UPDATING = 3;

    Gauge(std::u16string label, bool interactive, int max_value, int initial_value);

    Kind kind() const noexcept override { return Kind::Gauge; }

    int value() const noexcept { return value_; }
    // Throws std::invalid_argument for a value outside 0..max, or an invalid indefinite state.
    void set_value(int value);

    int max_value() const noexcept { return max_value_; }
    void set_max_value(int max_value);

    bool is_interactive() const noexcept { return interactive_; }
    bool interactive() const override { return interactive_; }

    void handle_tap(int local_x, int local_body_y, int width) override;
    bool handle_key(int key_code) override;
    void on_tick(long long ms) override;

    int body_height(int width) const override;
    void paint_body(Graphics& g, int y, int width, bool focused) override;

protected:
    int minimum_width_impl() const override { return 0; }

private:
    void set_max_value_internal(int max_value);

    static constexpr int BAR_HEIGHT = 10;
    static constexpr long long FRAME_MS = 150;

    bool interactive_;
    int max_value_ = 0;
    int value_ = 0;
    int running_state_ = 0;
    long long animation_ = 0;
};

}  // namespace microemu::lcdui
