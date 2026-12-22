// Port of uwp-template/Lcdui/TextLayout.cs: word wrap for text drawn with a Font.
#pragma once

#include <string>
#include <vector>

#include "lcdui/font.hpp"

namespace microemu::lcdui {

// Breaks at spaces when a line is too wide, and splits long words by character when there is no
// space to break at. Newlines start a new line; carriage returns are dropped.
std::vector<std::u16string> wrap_text(std::u16string_view text, const Font& font, int width);

}  // namespace microemu::lcdui
