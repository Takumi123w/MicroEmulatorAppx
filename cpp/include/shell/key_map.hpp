// Keyboard keymap: physical keys to MIDP key codes. Port of uwp-template/KeyMap.cs.
//
// Keys are given as Windows virtual-key codes (the values of Windows.System.VirtualKey), so the
// mapping can be tested on any host. Keys not listed return 0 and are ignored by the page.
//   Arrows or W A S D  -> up, left, down, right
//   Enter              -> fire (select)
//   Q / F1             -> left soft key
//   E / F2 / Escape    -> right soft key
//   0-9 (top or numpad) -> keys 0-9
//   *                  -> *
//   # (the + key)      -> #
#pragma once

namespace microemu::shell {

class KeyMap {
public:
    // Windows virtual-key codes used by the mapping.
    static constexpr int VK_ESCAPE = 0x1B;  // Escape
    static constexpr int VK_RETURN = 0x0D;       // Enter
    static constexpr int VK_LEFT = 0x25;
    static constexpr int VK_UP = 0x26;
    static constexpr int VK_RIGHT = 0x27;
    static constexpr int VK_DOWN = 0x28;
    static constexpr int VK_NUMBER0 = 0x30;      // top-row '0'..'9' are 0x30..0x39
    static constexpr int VK_NUMBER9 = 0x39;
    static constexpr int VK_A = 0x41;
    static constexpr int VK_D = 0x44;
    static constexpr int VK_E = 0x45;
    static constexpr int VK_Q = 0x51;
    static constexpr int VK_S = 0x53;
    static constexpr int VK_W = 0x57;
    static constexpr int VK_NUMPAD0 = 0x60;     // numpad '0'..'9' are 0x60..0x69
    static constexpr int VK_NUMPAD9 = 0x69;
    static constexpr int VK_MULTIPLY = 0x6A;
    static constexpr int VK_F1 = 0x70;
    static constexpr int VK_F2 = 0x71;
    static constexpr int VK_PLUS_KEY = 187;     // the '+' / '#' key on standard keyboards

    // Returns the MIDP key code for a virtual key, or 0 when the key is not mapped.
    static int lookup(int vk);
};

}  // namespace microemu::shell
