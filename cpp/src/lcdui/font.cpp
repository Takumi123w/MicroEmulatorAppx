#include "lcdui/font.hpp"

#include "lcdui/glyph_font_renderer.hpp"

#include <algorithm>
#include <map>
#include <stdexcept>

namespace microemu::lcdui {

namespace {

std::shared_ptr<const IFontRenderer>& renderer_slot() {
    static std::shared_ptr<const IFontRenderer> slot = std::make_shared<GlyphFontRenderer>();
    return slot;
}

std::map<int, std::unique_ptr<Font>>& font_cache() {
    static std::map<int, std::unique_ptr<Font>> cache;
    return cache;
}

}  // namespace

int BlockFontRenderer::get_height(const Font& font) const {
    switch (font.size()) {
        case Font::SIZE_SMALL: return 12;
        case Font::SIZE_LARGE: return 20;
        default: return 16;
    }
}

int BlockFontRenderer::get_baseline(const Font& font) const {
    return (get_height(font) * 4) / 5;
}

int BlockFontRenderer::char_width(const Font& font, char16_t ch) const {
    int h = get_height(font);
    int w = font.face() == Font::FACE_MONOSPACE ? (h * 3) / 5 : (h * 1) / 2;
    if (font.is_bold()) w += 1;
    if (ch == u'\t') return w * 4;
    return w;
}

void BlockFontRenderer::draw_char(std::uint32_t* buffer, int buffer_width, int buffer_height, const Font& font,
                                  char16_t ch, int x, int y, std::uint32_t argb,
                                  int clip_x, int clip_y, int clip_w, int clip_h) const {
    (void)buffer_height;
    int w = char_width(font, ch) - 1;
    int h = get_height(font) - 2;
    if (ch == u' ' || ch == u'\t') return;
    int x0 = std::max(clip_x, x), y0 = std::max(clip_y, y);
    int x1 = std::min(clip_x + clip_w, x + w), y1 = std::min(clip_y + clip_h, y + h);
    for (int py = y0; py < y1; ++py) {
        for (int px = x0; px < x1; ++px) {
            buffer[py * buffer_width + px] = argb;
        }
    }
}

Font::Font(int face, int style, int size) : face_(face), style_(style), size_(size) {
    if (face != FACE_SYSTEM && face != FACE_MONOSPACE && face != FACE_PROPORTIONAL) {
        throw std::invalid_argument("bad face");
    }
    if (size != SIZE_SMALL && size != SIZE_MEDIUM && size != SIZE_LARGE) {
        throw std::invalid_argument("bad size");
    }
}

const IFontRenderer& Font::renderer() { return *renderer_slot(); }

void Font::set_renderer(std::shared_ptr<const IFontRenderer> renderer) {
    renderer_slot() = renderer ? std::move(renderer) : std::make_shared<GlyphFontRenderer>();
}

const Font& Font::default_font() {
    static const Font instance(FACE_SYSTEM, STYLE_PLAIN, SIZE_MEDIUM);
    return instance;
}

const Font& Font::get_font(int specifier) {
    if (specifier != FONT_INPUT_TEXT && specifier != FONT_STATIC_TEXT) {
        throw std::invalid_argument("Bad specifier");
    }
    // Both specifiers map to the default font, as in the PlayerIDE runtime.
    return default_font();
}

const Font& Font::get_font(int face, int style, int size) {
    // The key packs the three parts; the MIDP constants never overlap, so this is unique.
    int key = style | size | face;
    auto& cache = font_cache();
    auto it = cache.find(key);
    if (it != cache.end()) return *it->second;
    auto font = std::unique_ptr<Font>(new Font(face, style, size));
    const Font& ref = *font;
    cache.emplace(key, std::move(font));
    return ref;
}

int Font::height() const {
    if (height_ == -1) height_ = renderer().get_height(*this);
    return height_;
}

int Font::baseline_position() const {
    if (baseline_ == -1) baseline_ = renderer().get_baseline(*this);
    return baseline_;
}

int Font::char_width(char16_t ch) const { return renderer().char_width(*this, ch); }

int Font::chars_width(const char16_t* ch, int offset, int length) const {
    int total = 0;
    for (int i = 0; i < length; ++i) total += char_width(ch[offset + i]);
    return total;
}

int Font::string_width(std::u16string_view str) const {
    return substring_width(str, 0, static_cast<int>(str.size()));
}

int Font::substring_width(std::u16string_view str, int offset, int len) const {
    int total = 0;
    for (int i = 0; i < len; ++i) total += char_width(str[offset + i]);
    return total;
}

}  // namespace microemu::lcdui
