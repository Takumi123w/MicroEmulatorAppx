// On-screen phone keypad: key press state and layout. Port of the logic in uwp-template/VirtualKeypad.cs.
// The Windows view builds one button per KeySpec; this file holds no UI.
#pragma once

#include <functional>
#include <string>
#include <vector>

namespace microemu::shell {

// One key. A press sends each of its codes down, and a release sends each code up. Each transition
// is sent once: a second press while down does nothing, as does a release while up.
class KeyTile {
public:
    using Send = std::function<void(int code, bool down)>;

    KeyTile(std::vector<int> codes, Send send);

    void press();
    void release();
    bool is_down() const noexcept { return down_; }

private:
    std::vector<int> codes_;
    Send send_;
    bool down_ = false;
};

// Visual role of a key; the view maps it to a colour.
enum class KeyRole { Pad, Soft1, Soft2, Ok };

struct KeySpec {
    std::string label;
    std::vector<int> codes;
    double height;
    KeyRole role;
};

// The two soft keys, row-major 3x3 D-pad (OK in the centre), and the 4x3 phone pad (1-9, *, 0, #).
std::vector<KeySpec> soft_keys();
std::vector<KeySpec> dpad_keys();
std::vector<KeySpec> phone_keys();

// MIDP key code of a phone-pad label: "*" and "#", or a digit.
int phone_code(const std::string& label);

}  // namespace microemu::shell
