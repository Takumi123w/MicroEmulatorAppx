#include "shell/key_map.hpp"

#include "lcdui/game_action.hpp"

namespace microemu::shell {

using lcdui::GameAction;

int KeyMap::lookup(int vk) {
    switch (vk) {
        case VK_UP:
        case VK_W: return GameAction::CODE_UP;
        case VK_DOWN:
        case VK_S: return GameAction::CODE_DOWN;
        case VK_LEFT:
        case VK_A: return GameAction::CODE_LEFT;
        case VK_RIGHT:
        case VK_D: return GameAction::CODE_RIGHT;
        case VK_RETURN: return GameAction::CODE_SELECT;
        case VK_Q:
        case VK_F1: return GameAction::CODE_SOFT1;
        case VK_E:
        case VK_F2:
        case VK_ESCAPE: return GameAction::CODE_SOFT2;
        case VK_MULTIPLY: return GameAction::KEY_STAR;
        case VK_PLUS_KEY: return GameAction::KEY_POUND;
        default: break;
    }
    if (vk >= VK_NUMBER0 && vk <= VK_NUMBER9) return vk;
    if (vk >= VK_NUMPAD0 && vk <= VK_NUMPAD9) return GameAction::KEY_NUM0 + (vk - VK_NUMPAD0);
    return 0;
}

}  // namespace microemu::shell
