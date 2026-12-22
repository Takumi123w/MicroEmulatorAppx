#include "shell/soft_keyboard_model.hpp"

#include "lcdui/text_field.hpp"

namespace microemu::shell {

using lcdui::TextField;
using Cell = SoftKeyboardModel::Cell;
using Action = SoftKeyboardModel::Action;
using Kind = SoftKeyboardModel::Kind;
using Role = SoftKeyboardModel::Role;
using Mode = SoftKeyboardModel::Mode;

namespace {

// UTF-8 labels used by the keys.
const char* kLeft = "\xE2\x97\x80";      // ◀
const char* kRight = "\xE2\x96\xB6";     // ▶
const char* kBackspace = "\xE2\x8C\xAB";  // ⌫
const char* kShift = "\xE2\x87\xA7";     // ⇧
const char* kEnter = "\xE2\x86\xB5";     // ↵

Action char_action(char16_t c, bool clears_shift = false) {
    Action a;
    a.kind = Kind::Char;
    a.ch = c;
    a.clears_shift = clears_shift;
    return a;
}

Action simple(Kind k) {
    Action a;
    a.kind = k;
    return a;
}

Action move_action(int dir) {
    Action a;
    a.kind = Kind::Move;
    a.move = dir;
    return a;
}

Action mode_action(Mode m) {
    Action a;
    a.kind = Kind::Mode;
    a.mode = m;
    return a;
}

Cell cell(std::string label, Action action, double height, double weight = 1.0, Role role = Role::Key) {
    return Cell{std::move(label), action, weight, height, role};
}

// One single-character key per character of `chars`. Letters drop shift after they are typed.
std::vector<Cell> char_row(const std::string& chars, double height, bool letters) {
    std::vector<Cell> row;
    for (char ch : chars) {
        row.push_back(cell(std::string(1, ch), char_action(static_cast<char16_t>(ch), letters), height));
    }
    return row;
}

}  // namespace

void SoftKeyboardModel::set_constraints(int constraints, bool multi_line) {
    constraints_ = constraints;
    multi_line_ = multi_line;
    const int mask = constraints & TextField::CONSTRAINT_MASK;
    mode_ = (mask == TextField::NUMERIC || mask == TextField::DECIMAL || mask == TextField::PHONENUMBER)
                ? Mode::Numeric
                : Mode::Letters;
    shift_ = (constraints & TextField::INITIAL_CAPS_WORD) != 0 || (constraints & TextField::INITIAL_CAPS_SENTENCE) != 0;
}

std::vector<std::vector<Cell>> SoftKeyboardModel::rows() const {
    std::vector<std::vector<Cell>> out;

    if (mode_ == Mode::Numeric) {
        const int mask = constraints_ & TextField::CONSTRAINT_MASK;
        const std::string extra_left = mask == TextField::PHONENUMBER ? "*" : (mask == TextField::DECIMAL ? "." : "");
        const std::string extra_right = mask == TextField::PHONENUMBER ? "#" : (mask == TextField::DECIMAL ? "-" : "");
        const bool can_switch_letters =
            mask != TextField::NUMERIC && mask != TextField::DECIMAL && mask != TextField::PHONENUMBER;

        out.push_back({cell("1", char_action(u'1'), 38), cell("2", char_action(u'2'), 38), cell("3", char_action(u'3'), 38)});
        out.push_back({cell("4", char_action(u'4'), 38), cell("5", char_action(u'5'), 38), cell("6", char_action(u'6'), 38)});
        out.push_back({cell("7", char_action(u'7'), 38), cell("8", char_action(u'8'), 38), cell("9", char_action(u'9'), 38)});

        std::vector<Cell> r4;
        if (!extra_left.empty()) {
            r4.push_back(cell(extra_left, char_action(static_cast<char16_t>(extra_left[0])), 38, 1.0, Role::Special));
        } else if (mask == TextField::PHONENUMBER) {
            r4.push_back(cell("+", char_action(u'+'), 38, 1.0, Role::Special));
        } else {
            r4.push_back(cell(kLeft, move_action(-1), 38, 1.0, Role::Special));
        }
        r4.push_back(cell("0", char_action(u'0'), 38));
        if (!extra_right.empty()) {
            r4.push_back(cell(extra_right, char_action(static_cast<char16_t>(extra_right[0])), 38, 1.0, Role::Special));
        } else {
            r4.push_back(cell(kRight, move_action(1), 38, 1.0, Role::Special));
        }
        out.push_back(r4);

        std::vector<Cell> r5;
        if (can_switch_letters) {
            r5.push_back(cell("ABC", mode_action(Mode::Letters), 36, 1.0, Role::Special));
        } else if (mask == TextField::PHONENUMBER) {
            r5.push_back(cell("+", char_action(u'+'), 36, 1.0, Role::Special));
        } else {
            r5.push_back(cell(kLeft, move_action(-1), 36, 1.0, Role::Special));
        }
        r5.push_back(cell(kBackspace, simple(Kind::Backspace), 36, 1.0, Role::Special));
        r5.push_back(cell("Done", simple(Kind::Close), 36, 1.0, Role::Accent));
        out.push_back(r5);
        return out;
    }

    if (mode_ == Mode::Symbols) {
        out.push_back(char_row("1234567890", 32, false));
        out.push_back(char_row("@#$_&-+()/", 34, false));
        out.push_back(char_row("*\"':;!?,.\\", 34, false));
        std::vector<Cell> r4;
        r4.push_back(cell("ABC", mode_action(Mode::Letters), 34, 1.4, Role::Special));
        for (char ch : std::string("=~[]{}<>")) {
            r4.push_back(cell(std::string(1, ch), char_action(static_cast<char16_t>(ch)), 34));
        }
        r4.push_back(cell(kBackspace, simple(Kind::Backspace), 34, 1.4, Role::Special));
        out.push_back(r4);
        out.push_back(bottom_bar());
        return out;
    }

    // Letters.
    out.push_back(char_row("1234567890", 32, false));
    out.push_back(char_row(shift_ ? "QWERTYUIOP" : "qwertyuiop", 34, true));
    out.push_back(char_row(shift_ ? "ASDFGHJKL" : "asdfghjkl", 34, true));
    std::vector<Cell> r4;
    r4.push_back(cell(kShift, simple(Kind::Shift), 34, 1.3, shift_ ? Role::Accent : Role::Special));
    for (char ch : std::string(shift_ ? "ZXCVBNM" : "zxcvbnm")) {
        r4.push_back(cell(std::string(1, ch), char_action(static_cast<char16_t>(ch), true), 34));
    }
    r4.push_back(cell(kBackspace, simple(Kind::Backspace), 34, 1.3, Role::Special));
    out.push_back(r4);
    out.push_back(bottom_bar());
    return out;
}

std::vector<Cell> SoftKeyboardModel::bottom_bar() const {
    std::vector<Cell> r;
    if (mode_ == Mode::Symbols) {
        r.push_back(cell("ABC", mode_action(Mode::Letters), 34, 1.3, Role::Special));
    } else {
        r.push_back(cell("?123", mode_action(Mode::Symbols), 34, 1.3, Role::Special));
    }
    r.push_back(cell(kLeft, move_action(-1), 34, 0.8, Role::Special));
    r.push_back(cell("Space", char_action(u' '), 34, 2.8));
    r.push_back(cell(".", char_action(u'.'), 34, 0.8));
    r.push_back(cell(kRight, move_action(1), 34, 0.8, Role::Special));
    if (multi_line_) r.push_back(cell(kEnter, simple(Kind::Enter), 34, 1.0, Role::Special));
    r.push_back(cell("Done", simple(Kind::Close), 34, 1.3, Role::Accent));
    return r;
}

SoftKeyboardModel::Effect SoftKeyboardModel::apply(const Action& action) {
    Effect e;
    switch (action.kind) {
        case Kind::Char:
            e.type = Effect::Type::Char;
            e.ch = action.ch;
            if (action.clears_shift && shift_) shift_ = false;
            break;
        case Kind::Backspace:
            e.type = Effect::Type::Backspace;
            break;
        case Kind::Shift:
            shift_ = !shift_;
            break;
        case Kind::Mode:
            mode_ = action.mode;
            break;
        case Kind::Move:
            e.type = Effect::Type::Move;
            e.move = action.move;
            break;
        case Kind::Enter:
            e.type = Effect::Type::Enter;
            break;
        case Kind::Close:
            e.type = Effect::Type::Close;
            break;
    }
    return e;
}

}  // namespace microemu::shell
