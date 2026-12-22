#include "lcdui/glyph_font_renderer.hpp"

#include <algorithm>
#include <cstddef>

#include "lcdui/font_atlas.hpp"

namespace microemu::lcdui {
namespace {
int compute_max_advance(const std::int32_t* glyphs, std::size_t glyph_count) {
    int max_advance = 0;
    for (std::size_t i = 0; i + 5 < glyph_count; i += 6) max_advance = std::max(max_advance, glyphs[i]);
    return max_advance;
}
// Index of the glyph record for ch, or the record for '?' when ch is outside the ASCII range.
int glyph_index(char16_t ch) {
    if (ch < font_atlas::first_char || ch > font_atlas::last_char) ch = u'?';
    return (static_cast<int>(ch) - font_atlas::first_char) * 6;
}
}  // namespace

GlyphFontRenderer::GlyphFontRenderer()
    : small_{font_atlas::small().height, font_atlas::small().baseline, font_atlas::small().glyphs,
             compute_max_advance(font_atlas::small().glyphs, font_atlas::small().glyph_count)},
      medium_{font_atlas::medium().height, font_atlas::medium().baseline, font_atlas::medium().glyphs,
              compute_max_advance(font_atlas::medium().glyphs, font_atlas::medium().glyph_count)},
      large_{font_atlas::large().height, font_atlas::large().baseline, font_atlas::large().glyphs,
             compute_max_advance(font_atlas::large().glyphs, font_atlas::large().glyph_count)} {}

const GlyphFontRenderer::Decoded& GlyphFontRenderer::for_font(const Font& font) const {
    switch (font.size()) {
        case Font::SIZE_SMALL: return small_;
        case Font::SIZE_LARGE: return large_;
        default: return medium_;
    }
}

int GlyphFontRenderer::get_height(const Font& font) const { return for_font(font).height; }

int GlyphFontRenderer::get_baseline(const Font& font) const { return for_font(font).baseline; }

int GlyphFontRenderer::char_width(const Font& font, char16_t ch) const {
    const Decoded& d = for_font(font);
    int w;
    if (ch == u'\t') {
        w = 4 * d.glyphs[glyph_index(u' ')];
    } else {
        w = d.glyphs[glyph_index(ch)];
    }
    // Monospace uses the widest advance so columns line up.
    if (font.face() == Font::FACE_MONOSPACE) w = d.max_advance;
    if (font.is_bold()) w += 1;
    return w;
}

void GlyphFontRenderer::draw_char(std::uint32_t* buffer, int buffer_width, int buffer_height, const Font& font,
                                  char16_t ch, int x, int y, std::uint32_t argb,
                                  int clip_x, int clip_y, int clip_w, int clip_h) const {
    if (ch == u' ' || ch == u'\t') return;
    const Decoded& d = for_font(font);
    const font_atlas::Strike& strike = font.size() == Font::SIZE_SMALL ? font_atlas::small()
                                       : font.size() == Font::SIZE_LARGE ? font_atlas::large()
                                                                         : font_atlas::medium();
    const int g = glyph_index(ch);
    const std::int32_t* rec = d.glyphs + g;
    const int advance = rec[0];
    const int left = rec[1], top = rec[2], w = rec[3], h = rec[4], offset = rec[5];
    if (w == 0 || h == 0) return;

    const int clip_left = std::max(0, clip_x);
    const int clip_top = std::max(0, clip_y);
    const int clip_right = std::min(buffer_width, clip_x + clip_w);
    const int clip_bottom = std::min(buffer_height, clip_y + clip_h);
    if (clip_left >= clip_right || clip_top >= clip_bottom) return;

    const int mono_shift = font.face() == Font::FACE_MONOSPACE ? (d.max_advance - advance) / 2 : 0;
    const int passes = font.is_bold() ? 2 : 1;
    const int src_alpha = static_cast<int>(argb >> 24);
    const int src_r = static_cast<int>((argb >> 16) & 0xFFu);
    const int src_g = static_cast<int>((argb >> 8) & 0xFFu);
    const int src_b = static_cast<int>(argb & 0xFFu);
    const std::uint32_t opaque_rgb = 0xFF000000u | (argb & 0x00FFFFFFu);
    const int base_y = y + top;
    const int gy_start = std::max(0, clip_top - base_y);
    const int gy_end = std::min(h, clip_bottom - base_y);
    if (gy_start >= gy_end) return;

    const std::uint8_t* alpha = strike.pixels;
    for (int pass = 0; pass < passes; ++pass) {
        const int base_x = x + left + mono_shift + pass;
        const int gx_start = std::max(0, clip_left - base_x);
        const int gx_end = std::min(w, clip_right - base_x);
        if (gx_start >= gx_end) continue;

        for (int gy = gy_start; gy < gy_end; ++gy) {
            const std::size_t src_row = static_cast<std::size_t>(offset) + static_cast<std::size_t>(gy) * w;
            const std::size_t dst_row = static_cast<std::size_t>(base_y + gy) * buffer_width + base_x;
            for (int gx = gx_start; gx < gx_end; ++gx) {
                const int a = alpha[src_row + gx];
                if (a == 0) continue;
                std::uint32_t& dst_px = buffer[dst_row + gx];
                if (a == 255 && src_alpha == 255) {
                    dst_px = opaque_rgb;
                    continue;
                }
                const int sa = (a * src_alpha + 128) >> 8;
                if (sa == 0) continue;
                const int inv = 255 - sa;
                const int dst = static_cast<int>(dst_px);
                const int dr = (dst >> 16) & 0xFF, dg = (dst >> 8) & 0xFF, db = dst & 0xFF;
                const int r = (src_r * sa + dr * inv + 128) >> 8;
                const int gg = (src_g * sa + dg * inv + 128) >> 8;
                const int b = (src_b * sa + db * inv + 128) >> 8;
                dst_px = 0xFF000000u | (static_cast<std::uint32_t>(r) << 16) |
                         (static_cast<std::uint32_t>(gg) << 8) | static_cast<std::uint32_t>(b);
            }
        }
    }
}

}  // namespace microemu::lcdui
