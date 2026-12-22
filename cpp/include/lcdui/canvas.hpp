// Port of uwp-template/Lcdui/Canvas.cs: javax.microedition.lcdui.Canvas. Key and pointer events,
// game actions and paint(). Subclasses override the event hooks.
#pragma once

#include <string>

#include "lcdui/displayable.hpp"
#include "lcdui/game_action.hpp"

namespace microemu::lcdui {

class Canvas : public Displayable {
public:
    static constexpr int UP = GameAction::UP;
    static constexpr int DOWN = GameAction::DOWN;
    static constexpr int LEFT = GameAction::LEFT;
    static constexpr int RIGHT = GameAction::RIGHT;
    static constexpr int FIRE = GameAction::FIRE;
    static constexpr int GAME_A = GameAction::GAME_A;
    static constexpr int GAME_B = GameAction::GAME_B;
    static constexpr int GAME_C = GameAction::GAME_C;
    static constexpr int GAME_D = GameAction::GAME_D;

    Canvas() : Displayable(u"") {}

    using Displayable::repaint;

    int get_game_action(int key_code) const { return GameAction::FromKeyCode(key_code); }
    int get_key_code(int game_action) const { return GameAction::ToKeyCode(game_action); }

    bool is_double_buffered() const { return true; }

    void set_full_screen_mode(bool mode);

    // Name of a key code. Throws std::invalid_argument for codes with no name.
    std::string get_key_name(int key_code) const;

    bool has_pointer_events() const { return true; }
    bool has_pointer_motion_events() const { return true; }
    bool has_repeat_events() const { return true; }

    void repaint(int x, int y, int width, int height) {
        (void)x;
        (void)y;
        (void)width;
        (void)height;
        repaint();
    }

    // Paints any pending repaint now instead of waiting for the host's next frame.
    void service_repaints();

    // Key and pointer callbacks, invoked by Display from the host's input events.
    virtual void key_pressed(int key_code) { (void)key_code; }
    virtual void key_released(int key_code) { (void)key_code; }
    virtual void key_repeated(int key_code) { (void)key_code; }
    virtual void pointer_pressed(int x, int y) { (void)x; (void)y; }
    virtual void pointer_released(int x, int y) { (void)x; (void)y; }
    virtual void pointer_dragged(int x, int y) { (void)x; (void)y; }

};

}  // namespace microemu::lcdui
