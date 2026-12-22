#include "shell/keypad_model.hpp"

#include <utility>

#include "lcdui/game_action.hpp"

namespace microemu::shell {

using lcdui::GameAction;

KeyTile::KeyTile(std::vector<int> codes, Send send) : codes_(std::move(codes)), send_(std::move(send)) {}

void KeyTile::press() {
    if (down_) return;
    down_ = true;
    for (int c : codes_) send_(c, true);
}

void KeyTile::release() {
    if (!down_) return;
    down_ = false;
    for (int c : codes_) send_(c, false);
}

std::vector<KeySpec> soft_keys() {
    return {
        {"Soft 1", {GameAction::CODE_SOFT1}, 32, KeyRole::Soft1},
        {"Soft 2", {GameAction::CODE_SOFT2}, 32, KeyRole::Soft2},
    };
}

std::vector<KeySpec> dpad_keys() {
    // Row-major: diagonals send two codes (one vertical, one horizontal).
    return {
        {"\xE2\x86\x96", {GameAction::CODE_UP, GameAction::CODE_LEFT}, 42, KeyRole::Pad},    // ↖
        {"\xE2\x96\xB2", {GameAction::CODE_UP}, 42, KeyRole::Pad},                           // ▲
        {"\xE2\x86\x97", {GameAction::CODE_UP, GameAction::CODE_RIGHT}, 42, KeyRole::Pad},   // ↗
        {"\xE2\x97\x80", {GameAction::CODE_LEFT}, 42, KeyRole::Pad},                         // ◀
        {"OK", {GameAction::CODE_SELECT}, 42, KeyRole::Ok},
        {"\xE2\x96\xB6", {GameAction::CODE_RIGHT}, 42, KeyRole::Pad},                        // ▶
        {"\xE2\x86\x99", {GameAction::CODE_DOWN, GameAction::CODE_LEFT}, 42, KeyRole::Pad},  // ↙
        {"\xE2\x96\xBC", {GameAction::CODE_DOWN}, 42, KeyRole::Pad},                         // ▼
        {"\xE2\x86\x98", {GameAction::CODE_DOWN, GameAction::CODE_RIGHT}, 42, KeyRole::Pad}, // ↘
    };
}

std::vector<KeySpec> phone_keys() {
    const char* labels[] = {"1", "2", "3", "4", "5", "6", "7", "8", "9", "*", "0", "#"};
    std::vector<KeySpec> keys;
    for (const char* l : labels) {
        const std::string label = l;
        keys.push_back({label, {phone_code(label)}, 31, KeyRole::Pad});
    }
    return keys;
}

int phone_code(const std::string& label) {
    if (label == "*") return GameAction::KEY_STAR;
    if (label == "#") return GameAction::KEY_POUND;
    return GameAction::KEY_NUM0 + (label[0] - '0');
}

}  // namespace microemu::shell
