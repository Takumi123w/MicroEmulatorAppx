#pragma once
// Port of MainPage.HandleActiveTextKey (uwp-template/MainPage.xaml.cs): maps a
// key press to a soft-keyboard action while a text field is active. Pure
// model; the view decides whether a text field is active and applies the
// action. Virtual-key codes are literals so this header does not depend on
// windows.h macros.

namespace microemu::shell {

enum class TextKeyKind {
    None,       // not a text key: the caller falls through to the MIDP key map
    Cancel,     // Escape: hide the text input
    Enter,      // Enter: soft-keyboard enter
    Backspace,  // Back: delete before the caret
    Left,       // caret left
    Right,      // caret right
    Char,       // insert `ch`
};

struct TextKeyAction {
    TextKeyKind kind = TextKeyKind::None;
    char16_t ch = 0;  // valid when kind == Char
};

// `vk` is a Windows VirtualKey value. `shift_down` selects upper-case letters.
// Digits come from the top row and the numpad. Returns kind == None for keys
// the text input does not handle.
TextKeyAction text_key_action(int vk, bool shift_down);

}  // namespace microemu::shell
