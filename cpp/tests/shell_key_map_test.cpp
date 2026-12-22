// Checks for the keymap port (uwp-template/KeyMap.cs).
#include <cstdio>

#include "lcdui/game_action.hpp"
#include "shell/key_map.hpp"

using microemu::lcdui::GameAction;
using microemu::shell::KeyMap;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

int main() {
    // Arrows and WASD map to the game actions.
    CHECK(KeyMap::lookup(KeyMap::VK_UP) == GameAction::CODE_UP);
    CHECK(KeyMap::lookup(KeyMap::VK_W) == GameAction::CODE_UP);
    CHECK(KeyMap::lookup(KeyMap::VK_DOWN) == GameAction::CODE_DOWN);
    CHECK(KeyMap::lookup(KeyMap::VK_S) == GameAction::CODE_DOWN);
    CHECK(KeyMap::lookup(KeyMap::VK_LEFT) == GameAction::CODE_LEFT);
    CHECK(KeyMap::lookup(KeyMap::VK_A) == GameAction::CODE_LEFT);
    CHECK(KeyMap::lookup(KeyMap::VK_RIGHT) == GameAction::CODE_RIGHT);
    CHECK(KeyMap::lookup(KeyMap::VK_D) == GameAction::CODE_RIGHT);

    // Fire and the soft keys.
    CHECK(KeyMap::lookup(KeyMap::VK_RETURN) == GameAction::CODE_SELECT);
    CHECK(KeyMap::lookup(KeyMap::VK_Q) == GameAction::CODE_SOFT1);
    CHECK(KeyMap::lookup(KeyMap::VK_F1) == GameAction::CODE_SOFT1);
    CHECK(KeyMap::lookup(KeyMap::VK_E) == GameAction::CODE_SOFT2);
    CHECK(KeyMap::lookup(KeyMap::VK_F2) == GameAction::CODE_SOFT2);
    CHECK(KeyMap::lookup(KeyMap::VK_ESCAPE) == GameAction::CODE_SOFT2);

    // Digits from the top row and the numpad; * and #.
    CHECK(KeyMap::lookup(0x30) == '0');
    CHECK(KeyMap::lookup(0x35) == '5');
    CHECK(KeyMap::lookup(0x39) == '9');
    CHECK(KeyMap::lookup(KeyMap::VK_NUMPAD0) == GameAction::KEY_NUM0);
    CHECK(KeyMap::lookup(0x65) == GameAction::KEY_NUM0 + 5);  // numpad 5
    CHECK(KeyMap::lookup(KeyMap::VK_NUMPAD9) == GameAction::KEY_NUM0 + 9);
    CHECK(KeyMap::lookup(KeyMap::VK_MULTIPLY) == GameAction::KEY_STAR);
    CHECK(KeyMap::lookup(KeyMap::VK_PLUS_KEY) == GameAction::KEY_POUND);

    // Unmapped keys give 0.
    CHECK(KeyMap::lookup(0x20) == 0);  // space
    CHECK(KeyMap::lookup(0x7B) == 0);  // F12
    CHECK(KeyMap::lookup(0) == 0);

    if (failures == 0) {
        std::printf("shell_key_map_test: all checks passed\n");
        return 0;
    }
    std::printf("shell_key_map_test: %d failure(s)\n", failures);
    return 1;
}
