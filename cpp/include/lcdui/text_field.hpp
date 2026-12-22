// Port of uwp-template/Lcdui/TextField.cs: javax.microedition.lcdui.TextField, a single-line text
// field inside a Form. Entry uses TextEditor. LEFT and RIGHT move the caret while focused.
#pragma once

#include "lcdui/item.hpp"
#include "lcdui/text_editor.hpp"

namespace microemu::lcdui {

class TextField : public Item {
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

    TextField(std::u16string label, std::u16string text, int max_size, int constraints);

    Kind kind() const noexcept override { return Kind::TextField; }

    const std::u16string& string() const noexcept { return editor_.text(); }
    void set_string(std::u16string text);
    int size() const noexcept { return static_cast<int>(editor_.text().size()); }
    void insert(std::u16string_view src, int position);
    void remove(int offset, int length);
    int max_size() const noexcept { return editor_.max_size(); }
    int set_max_size(int max_size);
    int caret_position() const noexcept { return editor_.caret(); }
    int constraints() const noexcept { return editor_.constraints(); }
    void set_constraints(int constraints);
    void set_initial_input_mode(std::u16string_view character_subset) { (void)character_subset; }

    bool interactive() const override { return true; }
    bool is_editable() const override { return (editor_.constraints() & UNEDITABLE) == 0; }

    bool apply_host_text(std::u16string_view text, int caret);
    bool type_char(char16_t c);
    bool backspace();
    void move_caret(int delta);

    void handle_tap(int local_x, int local_body_y, int width) override;
    void set_focused(bool focused) override { focused_ = focused; }
    bool handle_key(int key_code) override;
    void on_tick(long long ms) override { editor_.advance(ms); }

    int body_height(int width) const override;
    void paint_body(Graphics& g, int y, int width, bool focused) override;

private:
    TextEditor editor_;
    bool focused_ = false;
};

}  // namespace microemu::lcdui
