// Port of uwp-template/Lcdui/Font.cs: javax.microedition.lcdui.Font with MIDP metrics.
// Metrics come from an IFontRenderer, so the host can supply real glyph metrics.
#pragma once

#include <cstdint>
#include <memory>
#include <string>
#include <string_view>

namespace microemu::lcdui {

class Font;

class IFontRenderer {
public:
    virtual ~IFontRenderer() = default;
    virtual int get_height(const Font& font) const = 0;
    virtual int get_baseline(const Font& font) const = 0;
    virtual int char_width(const Font& font, char16_t ch) const = 0;
    // Draws one character with its top-left at (x, y) in device pixels, into an ARGB buffer.
    virtual void draw_char(std::uint32_t* buffer, int buffer_width, int buffer_height, const Font& font,
                           char16_t ch, int x, int y, std::uint32_t argb,
                           int clip_x, int clip_y, int clip_w, int clip_h) const = 0;
};

// Fallback renderer: fixed cells sized from the font metrics. Text layout is correct but glyphs
// are drawn as solid blocks until a real glyph renderer is supplied.
class BlockFontRenderer final : public IFontRenderer {
public:
    int get_height(const Font& font) const override;
    int get_baseline(const Font& font) const override;
    int char_width(const Font& font, char16_t ch) const override;
    void draw_char(std::uint32_t* buffer, int buffer_width, int buffer_height, const Font& font,
                   char16_t ch, int x, int y, std::uint32_t argb,
                   int clip_x, int clip_y, int clip_w, int clip_h) const override;
};

class Font {
public:
    static constexpr int STYLE_PLAIN = 0;
    static constexpr int STYLE_BOLD = 1;
    static constexpr int STYLE_ITALIC = 2;
    static constexpr int STYLE_UNDERLINED = 4;
    static constexpr int SIZE_SMALL = 8;
    static constexpr int SIZE_MEDIUM = 0;
    static constexpr int SIZE_LARGE = 16;
    static constexpr int FACE_SYSTEM = 0;
    static constexpr int FACE_MONOSPACE = 32;
    static constexpr int FACE_PROPORTIONAL = 64;
    static constexpr int FONT_STATIC_TEXT = 0;
    static constexpr int FONT_INPUT_TEXT = 1;

    // Renderer used for all fonts. Defaults to BlockFontRenderer.
    static const IFontRenderer& renderer();
    static void set_renderer(std::shared_ptr<const IFontRenderer> renderer);

    static const Font& default_font();
    // Throws std::invalid_argument for an unknown specifier.
    static const Font& get_font(int specifier);
    // Throws std::invalid_argument for an unknown face or size.
    static const Font& get_font(int face, int style, int size);

    int face() const noexcept { return face_; }
    int style() const noexcept { return style_; }
    int size() const noexcept { return size_; }

    bool is_plain() const noexcept { return style_ == STYLE_PLAIN; }
    bool is_bold() const noexcept { return (style_ & STYLE_BOLD) != 0; }
    bool is_italic() const noexcept { return (style_ & STYLE_ITALIC) != 0; }
    bool is_underlined() const noexcept { return (style_ & STYLE_UNDERLINED) != 0; }

    int height() const;
    int baseline_position() const;
    int char_width(char16_t ch) const;
    int chars_width(const char16_t* ch, int offset, int length) const;
    int string_width(std::u16string_view str) const;
    int substring_width(std::u16string_view str, int offset, int len) const;

private:
    Font(int face, int style, int size);

    int face_;
    int style_;
    int size_;
    mutable int height_ = -1;
    mutable int baseline_ = -1;
};

}  // namespace microemu::lcdui
