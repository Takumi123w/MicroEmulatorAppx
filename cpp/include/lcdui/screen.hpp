// Port of uwp-template/Lcdui/Screen.cs: the base of Form, List, TextBox and Alert. Screens show a
// title bar; Canvas does not.
#pragma once

#include "lcdui/displayable.hpp"

namespace microemu::lcdui {

class Screen : public Displayable {
protected:
    explicit Screen(std::u16string title) : Displayable(std::move(title)) {}

    bool shows_title() const override { return true; }
};

}  // namespace microemu::lcdui
