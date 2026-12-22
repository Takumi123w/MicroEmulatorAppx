// Behavioural checks for the glyph font renderer (port of GlyphFontRenderer.cs).
#include <cstdint>
#include <cstdio>
#include <vector>

#include "lcdui/font.hpp"
#include "lcdui/font_atlas.hpp"
#include "lcdui/glyph_font_renderer.hpp"

using namespace microemu::lcdui;

static int failures = 0;
#define CHECK(cond)                                                                 \
    do {                                                                            \
        if (!(cond)) {                                                              \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond);    \
            ++failures;                                                             \
        }                                                                           \
    } while (0)

static const Font& plain(int size) { return Font::get_font(Font::FACE_SYSTEM, Font::STYLE_PLAIN, size); }

static void test_default_renderer_is_glyph() {
    CHECK(dynamic_cast<const GlyphFontRenderer*>(&Font::renderer()) != nullptr);
}

static void test_metrics_per_size() {
    const GlyphFontRenderer r;
    CHECK(r.get_height(plain(Font::SIZE_SMALL)) == 12);
    CHECK(r.get_baseline(plain(Font::SIZE_SMALL)) == 9);
    CHECK(r.get_height(plain(Font::SIZE_MEDIUM)) == 16);
    CHECK(r.get_baseline(plain(Font::SIZE_MEDIUM)) == 12);
    CHECK(r.get_height(plain(Font::SIZE_LARGE)) == 20);
    CHECK(r.get_baseline(plain(Font::SIZE_LARGE)) == 15);
}

static void test_char_width() {
    const GlyphFontRenderer r;
    const Font& f = plain(Font::SIZE_MEDIUM);
    const int space = font_atlas::medium().glyphs[0];
    CHECK(r.char_width(f, u' ') == space);
    CHECK(r.char_width(f, u'\t') == 4 * space);
    // Non-ASCII characters are measured as '?'.
    CHECK(r.char_width(f, u'\u20AC') == r.char_width(f, u'?'));
    CHECK(r.char_width(f, u'\x7F') == r.char_width(f, u'?'));
    // Bold adds one pixel.
    const Font& bold = Font::get_font(Font::FACE_SYSTEM, Font::STYLE_BOLD, Font::SIZE_MEDIUM);
    CHECK(r.char_width(bold, u'A') == r.char_width(f, u'A') + 1);
}

static void test_monospace_uses_max_advance() {
    const GlyphFontRenderer r;
    const Font& mono = Font::get_font(Font::FACE_MONOSPACE, Font::STYLE_PLAIN, Font::SIZE_MEDIUM);
    const int w = r.char_width(mono, u'i');
    CHECK(w == r.char_width(mono, u'W'));
    CHECK(w >= r.char_width(plain(Font::SIZE_MEDIUM), u'W'));
}

static void test_draw_produces_pixels_inside_bounds() {
    const GlyphFontRenderer r;
    const int bw = 40, bh = 30;
    std::vector<std::uint32_t> buf(bw * bh, 0xFFFFFFFFu);
    r.draw_char(buf.data(), bw, bh, plain(Font::SIZE_MEDIUM), u'A', 2, 2, 0xFF000000u, 0, 0, bw, bh);
    int changed = 0;
    for (std::size_t i = 0; i < buf.size(); ++i) {
        if (buf[i] != 0xFFFFFFFFu) {
            ++changed;
            CHECK((buf[i] & 0xFF000000u) == 0xFF000000u);
        }
    }
    CHECK(changed > 10);
    // Nothing outside the glyph box has changed.
    CHECK(buf[0] == 0xFFFFFFFFu);
    CHECK(buf[bw * bh - 1] == 0xFFFFFFFFu);
}

static void test_space_and_clip_and_transparency() {
    const GlyphFontRenderer r;
    const int bw = 40, bh = 30;
    std::vector<std::uint32_t> buf(bw * bh, 0xFFFFFFFFu);
    r.draw_char(buf.data(), bw, bh, plain(Font::SIZE_MEDIUM), u' ', 2, 2, 0xFF000000u, 0, 0, bw, bh);
    CHECK(buf[2 * bw + 2] == 0xFFFFFFFFu);

    r.draw_char(buf.data(), bw, bh, plain(Font::SIZE_MEDIUM), u'A', 2, 2, 0xFF000000u, 0, 0, 0, 0);
    CHECK(buf[5 * bw + 5] == 0xFFFFFFFFu);

    // Fully transparent source colour draws nothing.
    r.draw_char(buf.data(), bw, bh, plain(Font::SIZE_MEDIUM), u'A', 2, 2, 0x00000000u, 0, 0, bw, bh);
    for (std::uint32_t px : buf) CHECK(px == 0xFFFFFFFFu);
}

static void test_bold_widens_glyph() {
    const GlyphFontRenderer r;
    const int bw = 40, bh = 30;
    std::vector<std::uint32_t> plain_buf(bw * bh, 0xFFFFFFFFu), bold_buf(bw * bh, 0xFFFFFFFFu);
    const Font& bold = Font::get_font(Font::FACE_SYSTEM, Font::STYLE_BOLD, Font::SIZE_MEDIUM);
    r.draw_char(plain_buf.data(), bw, bh, plain(Font::SIZE_MEDIUM), u'l', 2, 2, 0xFF000000u, 0, 0, bw, bh);
    r.draw_char(bold_buf.data(), bw, bh, bold, u'l', 2, 2, 0xFF000000u, 0, 0, bw, bh);
    int dark_plain = 0, dark_bold = 0;
    for (std::size_t i = 0; i < plain_buf.size(); ++i) {
        dark_plain += plain_buf[i] != 0xFFFFFFFFu;
        dark_bold += bold_buf[i] != 0xFFFFFFFFu;
    }
    CHECK(dark_bold > dark_plain);
}

int main() {
    test_default_renderer_is_glyph();
    test_metrics_per_size();
    test_char_width();
    test_monospace_uses_max_advance();
    test_draw_produces_pixels_inside_bounds();
    test_space_and_clip_and_transparency();
    test_bold_widens_glyph();
    if (failures == 0) std::printf("glyph_font_test: all checks passed\n");
    return failures == 0 ? 0 : 1;
}
