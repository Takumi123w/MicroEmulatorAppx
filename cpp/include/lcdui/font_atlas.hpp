// Port of uwp-template/Lcdui/FontAtlas.g.cs: generated ASCII glyph strikes (Open Sans, SIL OFL 1.1).
// The tables live in font_atlas.cpp and are produced mechanically from the C# source.
#pragma once

#include <cstddef>
#include <cstdint>

namespace microemu::lcdui::font_atlas {

inline constexpr int first_char = 32;
inline constexpr int last_char = 126;

// Glyphs holds six ints per character (advance, left, top, width, height, offset into pixels).
// Pixels is 8-bit alpha, row-major per glyph, with offset relative to the start of the table.
struct Strike {
    int height;
    int baseline;
    const std::int32_t* glyphs;
    std::size_t glyph_count;
    const std::uint8_t* pixels;
    std::size_t pixel_count;
};

const Strike& small();
const Strike& medium();
const Strike& large();

}  // namespace microemu::lcdui::font_atlas
