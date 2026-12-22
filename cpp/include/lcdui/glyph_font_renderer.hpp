// Port of uwp-template/Lcdui/GlyphFontRenderer.cs: draws text with the anti-aliased ASCII bitmaps
// in font_atlas. Non-ASCII characters are drawn with '?'. Bold is simulated by a second pass one
// pixel to the right.
#pragma once

#include <vector>

#include "lcdui/font.hpp"

namespace microemu::lcdui {

class GlyphFontRenderer final : public IFontRenderer {
public:
    GlyphFontRenderer();

    int get_height(const Font& font) const override;
    int get_baseline(const Font& font) const override;
    int char_width(const Font& font, char16_t ch) const override;
    void draw_char(std::uint32_t* buffer, int buffer_width, int buffer_height, const Font& font,
                   char16_t ch, int x, int y, std::uint32_t argb,
                   int clip_x, int clip_y, int clip_w, int clip_h) const override;

private:
    struct Decoded {
        int height;
        int baseline;
        const std::int32_t* glyphs;
        int max_advance;
    };

    const Decoded& for_font(const Font& font) const;

    Decoded small_;
    Decoded medium_;
    Decoded large_;
};

}  // namespace microemu::lcdui
