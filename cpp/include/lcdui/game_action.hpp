// Port of uwp-template/Lcdui/GameAction.cs: javax.microedition.lcdui.Canvas key constants
// and the default key bindings from org.microemu.device.impl.ButtonDetaultDeviceKeyCodes.
#pragma once

namespace microemu::lcdui {

struct GameAction {
    // Game actions (javax.microedition.lcdui.Canvas constants).
    static constexpr int UP = 1;
    static constexpr int DOWN = 6;
    static constexpr int LEFT = 2;
    static constexpr int RIGHT = 5;
    static constexpr int FIRE = 8;
    static constexpr int GAME_A = 9;
    static constexpr int GAME_B = 10;
    static constexpr int GAME_C = 11;
    static constexpr int GAME_D = 12;

    // Keypad key codes.
    static constexpr int KEY_NUM0 = 48;
    static constexpr int KEY_NUM1 = 49;
    static constexpr int KEY_NUM2 = 50;
    static constexpr int KEY_NUM3 = 51;
    static constexpr int KEY_NUM4 = 52;
    static constexpr int KEY_NUM5 = 53;
    static constexpr int KEY_NUM6 = 54;
    static constexpr int KEY_NUM7 = 55;
    static constexpr int KEY_NUM8 = 56;
    static constexpr int KEY_NUM9 = 57;
    static constexpr int KEY_STAR = 42;
    static constexpr int KEY_POUND = 35;

    // Logical codes the emulator uses for the on-screen / hardware d-pad and soft keys.
    static constexpr int CODE_UP = -1;
    static constexpr int CODE_DOWN = -2;
    static constexpr int CODE_LEFT = -3;
    static constexpr int CODE_RIGHT = -4;
    static constexpr int CODE_SELECT = -5;
    static constexpr int CODE_SOFT1 = -6;
    static constexpr int CODE_SOFT2 = -7;

    // Game action for a key code, as Canvas.getGameAction() reports it.
    // The d-pad wins; number keys 2/4/6/8/5 also report arrows and FIRE (real Nokia behaviour).
    static constexpr int FromKeyCode(int key_code) noexcept {
        switch (key_code) {
            case CODE_SELECT: return FIRE;
            case CODE_UP: return UP;
            case CODE_DOWN: return DOWN;
            case CODE_LEFT: return LEFT;
            case CODE_RIGHT: return RIGHT;
            case KEY_NUM2: return UP;
            case KEY_NUM4: return LEFT;
            case KEY_NUM6: return RIGHT;
            case KEY_NUM8: return DOWN;
            case KEY_NUM5: return FIRE;
            case KEY_NUM1: return GAME_A;
            case KEY_NUM3: return GAME_B;
            case KEY_NUM7: return GAME_C;
            case KEY_NUM9: return GAME_D;
            default: return 0;
        }
    }

    // Key code reported for a game action, as Canvas.getKeyCode() does.
    static constexpr int ToKeyCode(int game_action) noexcept {
        switch (game_action) {
            case FIRE: return CODE_SELECT;
            case UP: return CODE_UP;
            case DOWN: return CODE_DOWN;
            case LEFT: return CODE_LEFT;
            case RIGHT: return CODE_RIGHT;
            case GAME_A: return KEY_NUM1;
            case GAME_B: return KEY_NUM3;
            case GAME_C: return KEY_NUM7;
            case GAME_D: return KEY_NUM9;
            default: return 0;
        }
    }
};

}  // namespace microemu::lcdui
