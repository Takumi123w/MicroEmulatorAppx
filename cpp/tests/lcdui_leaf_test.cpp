// Checks for the Lcdui leaf ports (GameAction, AlertType).
#include "lcdui/alert_type.hpp"
#include "lcdui/game_action.hpp"

#include <cstdio>
#include <stdexcept>

using microemu::lcdui::AlertType;
using microemu::lcdui::GameAction;

static_assert(GameAction::FromKeyCode(GameAction::KEY_NUM2) == GameAction::UP);
static_assert(GameAction::FromKeyCode(GameAction::CODE_SELECT) == GameAction::FIRE);
static_assert(GameAction::FromKeyCode(999) == 0);
static_assert(GameAction::ToKeyCode(GameAction::GAME_D) == GameAction::KEY_NUM9);
static_assert(GameAction::ToKeyCode(GameAction::FIRE) == GameAction::CODE_SELECT);

static int failures = 0;
#define CHECK(cond)                                                    \
    do {                                                               \
        if (!(cond)) {                                                 \
            std::fprintf(stderr, "FAILED %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                \
        }                                                              \
    } while (0)

int main() {
    CHECK(AlertType::INFO.name() == "INFO");
    CHECK(AlertType::CONFIRMATION.to_string() == "CONFIRMATION");

    bool threw = false;
    try {
        AlertType::WARNING.play_sound(nullptr);
    } catch (const std::invalid_argument&) {
        threw = true;
    }
    CHECK(threw);

    // Without a host hook, no sound is started.
    CHECK(!AlertType::ERROR.play_sound(reinterpret_cast<microemu::lcdui::Display*>(1)));

    if (failures == 0) {
        std::puts("lcdui leaf checks passed");
    }
    return failures == 0 ? 0 : 1;
}
