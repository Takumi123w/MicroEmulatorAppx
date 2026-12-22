// Checks for the active text-input key mapping port (MainPage.HandleActiveTextKey).
#include <cstdio>

#include "shell/text_key_map.hpp"

using namespace microemu::shell;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

static bool is_char(TextKeyAction a, char16_t c) {
    return a.kind == TextKeyKind::Char && a.ch == c;
}

int main() {
    // Control keys.
    CHECK(text_key_action(0x1B, false).kind == TextKeyKind::Cancel);  // Escape
    CHECK(text_key_action(0x0D, false).kind == TextKeyKind::Enter);
    CHECK(text_key_action(0x08, false).kind == TextKeyKind::Backspace);
    CHECK(text_key_action(0x25, false).kind == TextKeyKind::Left);
    CHECK(text_key_action(0x27, false).kind == TextKeyKind::Right);

    // Space.
    CHECK(is_char(text_key_action(0x20, false), u' '));

    // Letters: lower case unless shift is down.
    CHECK(is_char(text_key_action(0x41, false), u'a'));  // VK_A
    CHECK(is_char(text_key_action(0x41, true), u'A'));
    CHECK(is_char(text_key_action(0x5A, false), u'z'));  // VK_Z
    CHECK(is_char(text_key_action(0x5A, true), u'Z'));
    CHECK(is_char(text_key_action(0x51, false), u'q'));  // VK_Q

    // Digits from the top row and the numpad.
    CHECK(is_char(text_key_action(0x30, false), u'0'));
    CHECK(is_char(text_key_action(0x39, false), u'9'));
    CHECK(is_char(text_key_action(0x60, false), u'0'));  // VK_NUMPAD0
    CHECK(is_char(text_key_action(0x69, false), u'9'));  // VK_NUMPAD9

    // Shift does not change digits or space.
    CHECK(is_char(text_key_action(0x35, true), u'5'));
    CHECK(is_char(text_key_action(0x20, true), u' '));

    // Keys outside the text input fall through to the MIDP key map.
    CHECK(text_key_action(0x26, false).kind == TextKeyKind::None);  // Up
    CHECK(text_key_action(0x70, false).kind == TextKeyKind::None);  // F1
    CHECK(text_key_action(0x2E, false).kind == TextKeyKind::None);  // Delete
    CHECK(text_key_action(0x40, false).kind == TextKeyKind::None);  // '@' is not VK_A..VK_Z
    CHECK(text_key_action(0x5B, false).kind == TextKeyKind::None);  // Left Windows key

    if (failures == 0) {
        std::printf("shell_text_key_map_test: all checks passed\n");
        return 0;
    }
    std::printf("shell_text_key_map_test: %d failure(s)\n", failures);
    return 1;
}
