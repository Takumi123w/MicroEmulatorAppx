// On-screen keyboard for TextField/TextBox input: layout rows and the effect of each key.
// Port of the logic in uwp-template/SoftKeyboard.cs. The Windows view builds one button per Cell
// and calls apply() with the cell's action; this file holds no UI.
#pragma once

#include <cstdint>
#include <string>
#include <vector>

namespace microemu::shell {

class SoftKeyboardModel {
public:
    enum class Mode { Letters, Symbols, Numeric };
    enum class Kind { Char, Backspace, Shift, Mode, Move, Enter, Close };
    enum class Role { Key, Special, Accent };

    struct Action {
        Kind kind = Kind::Char;
        char16_t ch = 0;           // Char
        bool clears_shift = false; // Char: a letter key drops shift after it is typed
        Mode mode = Mode::Letters; // Mode
        int move = 0;              // Move: -1 left, +1 right
    };

    struct Cell {
        std::string label;
        Action action;
        double weight = 1.0;
        double height = 34;
        Role role = Role::Key;
    };

    // What the host has to do after a key. Rebuilding the layout is the caller's job too.
    struct Effect {
        enum class Type { None, Char, Backspace, Move, Enter, Close } type = Type::None;
        char16_t ch = 0;
        int move = 0;
    };

    // Applies TextField/TextBox constraints (the mode, and whether shift starts on).
    void set_constraints(int constraints, bool multi_line);

    // Current layout as rows of cells, top to bottom.
    std::vector<std::vector<Cell>> rows() const;

    // Applies a key press. Updates mode and shift state, and returns what to do with the text.
    Effect apply(const Action& action);

    Mode mode() const noexcept { return mode_; }
    bool shift() const noexcept { return shift_; }

private:
    std::vector<Cell> bottom_bar() const;

    Mode mode_ = Mode::Letters;
    bool shift_ = false;
    int constraints_ = 0;
    bool multi_line_ = false;
};

}  // namespace microemu::shell
