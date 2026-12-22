// Checks for the keypad and soft keyboard models (uwp-template/VirtualKeypad.cs, SoftKeyboard.cs).
#include <cstdio>
#include <string>
#include <vector>

#include "lcdui/game_action.hpp"
#include "lcdui/text_field.hpp"
#include "shell/keypad_model.hpp"
#include "shell/soft_keyboard_model.hpp"

using microemu::lcdui::GameAction;
using microemu::lcdui::TextField;
using microemu::shell::KeyRole;
using microemu::shell::KeyTile;
using microemu::shell::SoftKeyboardModel;
using microemu::shell::phone_code;
using microemu::shell::phone_keys;
using microemu::shell::dpad_keys;
using microemu::shell::soft_keys;
using Mode = SoftKeyboardModel::Mode;
using Kind = SoftKeyboardModel::Kind;
using Effect = SoftKeyboardModel::Effect;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

// Labels of one row, for comparing layouts.
static std::vector<std::string> labels(const std::vector<SoftKeyboardModel::Cell>& row) {
    std::vector<std::string> out;
    for (const auto& c : row) out.push_back(c.label);
    return out;
}

int main() {
    // KeyTile: each transition is sent once, and presses send press and release codes.
    {
        std::vector<std::pair<int, bool>> sent;
        KeyTile tile({GameAction::CODE_UP, GameAction::CODE_LEFT},
                     [&](int code, bool down) { sent.push_back({code, down}); });
        tile.press();
        tile.press();  // ignored while down
        CHECK(tile.is_down());
        tile.release();
        tile.release();  // ignored while up
        CHECK(!tile.is_down());
        CHECK(sent.size() == 4);
        CHECK(sent[0] == std::make_pair(GameAction::CODE_UP, true));
        CHECK(sent[1] == std::make_pair(GameAction::CODE_LEFT, true));
        CHECK(sent[2] == std::make_pair(GameAction::CODE_UP, false));
        CHECK(sent[3] == std::make_pair(GameAction::CODE_LEFT, false));
    }

    // Layouts.
    {
        auto soft = soft_keys();
        CHECK(soft.size() == 2);
        CHECK(soft[0].codes[0] == GameAction::CODE_SOFT1 && soft[0].role == KeyRole::Soft1);
        CHECK(soft[1].codes[0] == GameAction::CODE_SOFT2 && soft[1].role == KeyRole::Soft2);

        auto dpad = dpad_keys();
        CHECK(dpad.size() == 9);
        CHECK(dpad[4].label == "OK" && dpad[4].codes[0] == GameAction::CODE_SELECT && dpad[4].role == KeyRole::Ok);
        CHECK(dpad[0].codes.size() == 2);  // up-left sends two codes
        CHECK(dpad[8].codes.size() == 2);  // down-right

        auto phone = phone_keys();
        CHECK(phone.size() == 12);
        CHECK(phone[0].codes[0] == GameAction::KEY_NUM0 + 1);
        CHECK(phone[9].codes[0] == GameAction::KEY_STAR);
        CHECK(phone[10].codes[0] == GameAction::KEY_NUM0);
        CHECK(phone[11].codes[0] == GameAction::KEY_POUND);
        CHECK(phone_code("9") == GameAction::KEY_NUM0 + 9);
    }

    // Keyboard: default letters layout and row lengths.
    {
        SoftKeyboardModel kb;
        kb.set_constraints(0, false);
        auto rows = kb.rows();
        CHECK(rows.size() == 5);
        CHECK(labels(rows[0]).size() == 10 && rows[0][0].label == "1");
        CHECK(rows[1][0].label == "q" && rows[1][9].label == "p");
        CHECK(rows[2][0].label == "a" && rows[2].size() == 9);
        CHECK(rows[3].size() == 9);                    // shift, 7 letters, backspace
        CHECK(rows[3][0].role == SoftKeyboardModel::Role::Special);
        CHECK(rows[4].size() == 6);                    // ?123 < Space . > Done
        CHECK(rows[4].back().label == "Done");
    }
    {
        SoftKeyboardModel kb;
        kb.set_constraints(0, true);
        CHECK(kb.rows()[4].size() == 7);  // multi-line adds the enter key
    }

    // Numeric constraints: digits, with * and # for phone numbers and . and - for decimals.
    {
        SoftKeyboardModel kb;
        kb.set_constraints(TextField::PHONENUMBER, false);
        CHECK(kb.mode() == Mode::Numeric);
        auto rows = kb.rows();
        CHECK(rows.size() == 5);
        CHECK(rows[3][0].label == "*" && rows[3][2].label == "#");
        CHECK(rows[4][0].label == "+");
    }
    {
        SoftKeyboardModel kb;
        kb.set_constraints(TextField::DECIMAL, false);
        auto rows = kb.rows();
        CHECK(rows[3][0].label == "." && rows[3][2].label == "-");
    }

    // Shift from INITIAL_CAPS: capitals until a letter is typed, then back to lower case.
    {
        SoftKeyboardModel kb;
        kb.set_constraints(TextField::INITIAL_CAPS_WORD, false);
        CHECK(kb.shift());
        CHECK(kb.rows()[1][0].label == "Q");
        Effect e = kb.apply(kb.rows()[1][0].action);  // type 'Q'
        CHECK(e.type == Effect::Type::Char && e.ch == u'Q');
        CHECK(!kb.shift());
        CHECK(kb.rows()[1][0].label == "q");
    }

    // The shift key toggles and shows as an accent; a symbol key leaves shift as it is.
    {
        SoftKeyboardModel kb;
        kb.set_constraints(0, false);
        kb.apply(SoftKeyboardModel::Action{Kind::Shift});
        CHECK(kb.shift());
        CHECK(kb.rows()[3][0].role == SoftKeyboardModel::Role::Accent);
        CHECK(kb.rows()[1][0].label == "Q");
        kb.apply(SoftKeyboardModel::Action{Kind::Shift});
        CHECK(!kb.shift());
    }

    // Symbols mode is reached through ?123 and returns through ABC.
    {
        SoftKeyboardModel kb;
        kb.set_constraints(0, false);
        SoftKeyboardModel::Action to_symbols;
        to_symbols.kind = Kind::Mode;
        to_symbols.mode = Mode::Symbols;
        kb.apply(to_symbols);
        CHECK(kb.mode() == Mode::Symbols);
        CHECK(kb.rows()[1][0].label == "@");
        CHECK(kb.rows()[4][0].label == "ABC");
        SoftKeyboardModel::Action to_letters;
        to_letters.kind = Kind::Mode;
        to_letters.mode = Mode::Letters;
        kb.apply(to_letters);
        CHECK(kb.mode() == Mode::Letters);
    }

    // Effects of the non-character keys.
    {
        SoftKeyboardModel kb;
        kb.set_constraints(0, false);
        CHECK(kb.apply(SoftKeyboardModel::Action{Kind::Backspace}).type == Effect::Type::Backspace);
        CHECK(kb.apply(SoftKeyboardModel::Action{Kind::Close}).type == Effect::Type::Close);
        SoftKeyboardModel::Action right;
        right.kind = Kind::Move;
        right.move = 1;
        Effect m = kb.apply(right);
        CHECK(m.type == Effect::Type::Move && m.move == 1);
        Effect sp = kb.apply(SoftKeyboardModel::Action{Kind::Enter});
        CHECK(sp.type == Effect::Type::Enter);
    }

    if (failures == 0) {
        std::printf("shell_keyboard_test: all checks passed\n");
        return 0;
    }
    std::printf("shell_keyboard_test: %d failure(s)\n", failures);
    return 1;
}
