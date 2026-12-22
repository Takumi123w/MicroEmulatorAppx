#include "lcdui/canvas.hpp"

#include <stdexcept>

#include "lcdui/display.hpp"

namespace microemu::lcdui {

void Canvas::set_full_screen_mode(bool mode) {
    if (full_screen_mode_ == mode) return;
    full_screen_mode_ = mode;
    size_changed(width(), height());
    repaint();
}

std::string Canvas::get_key_name(int key_code) const {
    switch (key_code) {
        case GameAction::CODE_UP: return "UP";
        case GameAction::CODE_DOWN: return "DOWN";
        case GameAction::CODE_LEFT: return "LEFT";
        case GameAction::CODE_RIGHT: return "RIGHT";
        case GameAction::CODE_SELECT: return "SELECT";
        case GameAction::CODE_SOFT1: return "SOFT1";
        case GameAction::CODE_SOFT2: return "SOFT2";
        case GameAction::KEY_STAR: return "*";
        case GameAction::KEY_POUND: return "#";
        default: break;
    }
    if (key_code >= GameAction::KEY_NUM0 && key_code <= GameAction::KEY_NUM9) {
        return std::string(1, static_cast<char>(key_code));
    }
    throw std::invalid_argument("no name for key code " + std::to_string(key_code));
}

void Canvas::service_repaints() {
    if (current_display() != nullptr) current_display()->render();
}

}  // namespace microemu::lcdui
