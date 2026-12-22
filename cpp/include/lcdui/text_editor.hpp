// Port of uwp-template/Lcdui/TextEditor.cs: the text-entry core shared by TextBox and TextField.
// Holds the text, size limit, input constraints, caret and keypad entry with multi-tap (2-9 cycle
// through letters, 1 through punctuation, 0 through space; * and # type themselves). A repeat press
// of the same key within a second replaces the character before the caret.
#pragma once

#include <cstdint>
#include <string>

namespace microemu::lcdui {

class TextEditor {
public:
    static constexpr int ANY = 0;
    static constexpr int EMAILADDR = 1;
    static constexpr int NUMERIC = 2;
    static constexpr int PHONENUMBER = 3;
    static constexpr int URL = 4;
    static constexpr int DECIMAL = 5;
    static constexpr int PASSWORD = 0x10000;
    static constexpr int UNEDITABLE = 0x20000;
    static constexpr int SENSITIVE = 0x40000;
    static constexpr int NON_PREDICTIVE = 0x80000;
    static constexpr int INITIAL_CAPS_WORD = 0x100000;
    static constexpr int INITIAL_CAPS_SENTENCE = 0x200000;
    static constexpr int CONSTRAINT_MASK = 0xFFFF;

    // Throws std::invalid_argument for a bad constraint mode, a non-positive size or disallowed text.
    TextEditor(std::u16string text, int max_size, int constraints);

    static void check_constraints(int constraints);

    bool allowed(char16_t c) const;

    const std::u16string& text() const noexcept { return text_; }
    int max_size() const noexcept { return max_size_; }
    int constraints() const noexcept { return constraints_; }
    int caret() const noexcept { return caret_; }

    void set_text(std::u16string text);
    void insert(std::u16string_view src, int position);
    void remove(int offset, int length);
    void set_max_size(int max_size);
    void set_constraints(int constraints);
    void move_caret(int delta);
    void set_caret(int position);

    // Advances the multi-tap timeout.
    void advance(long long ms);

    // Handles a keypad key. Returns true when the text changed.
    bool type(int key_code);

    // Applies text from a host soft keyboard, filtering disallowed characters and clamping to the
    // maximum size. Returns true when the text changed.
    bool apply_host_text(std::u16string_view raw, int caret_pos);

    // Inserts one character at the caret. Returns true when the text changed.
    bool insert_char(char16_t c);

    // Deletes the character before the caret. Returns true when the text changed.
    bool backspace();

    // Shown text: asterisks for PASSWORD.
    std::u16string display() const;

private:
    void reset_tap() noexcept { last_key_ = -1; }

    std::u16string text_;
    int max_size_;
    int constraints_;
    int caret_ = 0;

    int last_key_ = -1;
    int tap_index_ = 0;
    long long since_tap_ = 0x7FFFFFFFFFFFFFFFLL;
};

}  // namespace microemu::lcdui
