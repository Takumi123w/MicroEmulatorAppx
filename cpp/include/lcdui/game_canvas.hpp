// Port of uwp-template/Lcdui/GameCanvas.cs: javax.microedition.lcdui.game.GameCanvas. Drawing goes
// to an offscreen buffer (get_graphics) and is shown when flush_graphics is called. Key states are
// one bit per game action (1 << game_action), latched between calls to get_key_states.
#pragma once

#include <mutex>

#include "lcdui/canvas.hpp"
#include "lcdui/image.hpp"

namespace microemu::lcdui {

class GameCanvas : public Canvas {
public:
    static constexpr int UP_PRESSED = 1 << Canvas::UP;
    static constexpr int DOWN_PRESSED = 1 << Canvas::DOWN;
    static constexpr int LEFT_PRESSED = 1 << Canvas::LEFT;
    static constexpr int RIGHT_PRESSED = 1 << Canvas::RIGHT;
    static constexpr int FIRE_PRESSED = 1 << Canvas::FIRE;
    static constexpr int GAME_A_PRESSED = 1 << Canvas::GAME_A;
    static constexpr int GAME_B_PRESSED = 1 << Canvas::GAME_B;
    static constexpr int GAME_C_PRESSED = 1 << Canvas::GAME_C;
    static constexpr int GAME_D_PRESSED = 1 << Canvas::GAME_D;

    // True when the screen shows the flushed back buffer; false lets a subclass paint normally.
    virtual bool shows_front_buffer() const { return true; }

    void flush_graphics(int x, int y, int width, int height);
    void flush_graphics();

    int get_key_states();

    // Key state updates from Display. Not part of the MIDP API.
    void set_key_state(int key_code, bool down) override;

    const std::uint32_t* front_buffer_pixels() const override;

protected:
    explicit GameCanvas(bool suppress_key_events);

    Graphics& get_graphics();

private:
    bool suppress_key_events_;
    Image buffer_;
    Image front_;
    std::mutex keys_mutex_;
    int latched_key_state_ = 0;
    int actual_key_state_ = 0;
};

}  // namespace microemu::lcdui
