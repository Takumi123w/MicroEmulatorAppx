// Port of uwp-template/Lcdui/TextBox.cs: javax.microedition.lcdui.TextBox, a text entry screen with
// a size limit, input constraints, a caret and keypad entry. LEFT and RIGHT move the caret.
#pragma once

#include "lcdui/screen.hpp"
#include "lcdui/text_editor.hpp"

namespace microemu::lcdui {

class TextBox : public Screen {
public:
    static constexpr int ANY = TextEditor::ANY;
    static constexpr int EMAILADDR = TextEditor::EMAILADDR;
    static constexpr int NUMERIC = TextEditor::NUMERIC;
    static constexpr int PHONENUMBER = TextEditor::PHONENUMBER;
    static constexpr int URL = TextEditor::URL;
    static constexpr int DECIMAL = TextEditor::DECIMAL;
    static constexpr int PASSWORD = TextEditor::PASSWORD;
    static constexpr int UNEDITABLE = TextEditor::UNEDITABLE;
    static constexpr int SENSITIVE = TextEditor::SENSITIVE;
    static constexpr int NON_PREDICTIVE = TextEditor::NON_PREDICTIVE;
    static constexpr int INITIAL_CAPS_WORD = TextEditor::INITIAL_CAPS_WORD;
    static constexpr int INITIAL_CAPS_SENTENCE = TextEditor::INITIAL_CAPS_SENTENCE;
    static constexpr int CONSTRAINT_MASK = TextEditor::CONSTRAINT_MASK;

    TextBox(std::u16string title, std::u16string text, int max_size, int constraints);

    int size() const noexcept { return static_cast<int>(editor_.text().size()); }
    const std::u16string& string() const noexcept { return editor_.text(); }
    void set_string(std::u16string text);
    void insert(std::u16string_view src, int position);
    void remove(int offset, int length);
    int max_size() const noexcept { return editor_.max_size(); }
    // Returns the maximum size now in effect (MIDP): the text is truncated if it is longer.
    int set_max_size(int max_size);
    int caret_position() const noexcept { return editor_.caret(); }
    int constraints() const noexcept { return editor_.constraints(); }
    void set_constraints(int constraints);
    void set_initial_input_mode(std::u16string_view character_subset) { (void)character_subset; }

    bool is_editable() const { return (editor_.constraints() & UNEDITABLE) == 0; }
    bool apply_host_text(std::u16string_view text, int caret);
    bool type_char(char16_t c);
    bool backspace();
    void move_caret(int delta);

    void on_pointer_released(int x, int y) override;
    bool handle_key(int key_code) override;
    void on_tick(long long ms) override { editor_.advance(ms); }
    void paint(Graphics& g) override;

private:
    static constexpr int PADDING = 4;

    TextEditor editor_;
};

}  // namespace microemu::lcdui
