// Port of uwp-template/Lcdui/Graphics.cs: a software renderer for javax.microedition.lcdui.Graphics.
// Draws into a non-owning 32-bit ARGB buffer (0xAARRGGBB) that must outlive the Graphics object.
#pragma once

#include <cstdint>
#include <string_view>

#include "lcdui/font.hpp"
#include "lcdui/image.hpp"

namespace microemu::lcdui {

class Graphics {
public:
    static constexpr int SOLID = 0;
    static constexpr int DOTTED = 1;
    static constexpr int LEFT = 4;
    static constexpr int RIGHT = 8;
    static constexpr int TOP = 16;
    static constexpr int BOTTOM = 32;
    static constexpr int BASELINE = 64;
    static constexpr int HCENTER = 1;
    static constexpr int VCENTER = 2;

    static constexpr std::uint32_t OPAQUE_BLACK = 0xFF000000u;

    Graphics(std::uint32_t* buffer, int width, int height);

    void reset_clip();
    void set_clip(int x, int y, int width, int height);
    void clip_rect(int x, int y, int width, int height);

    int clip_x() const noexcept { return clip_x_ - translate_x_; }
    int clip_y() const noexcept { return clip_y_ - translate_y_; }
    int clip_width() const noexcept { return clip_w_; }
    int clip_height() const noexcept { return clip_h_; }

    // Clip in device pixels, as used by the sprite culling test (no translation removed).
    int raw_clip_x() const noexcept { return clip_x_; }
    int raw_clip_y() const noexcept { return clip_y_; }
    int raw_clip_width() const noexcept { return clip_w_; }
    int raw_clip_height() const noexcept { return clip_h_; }

    // Color as 0x00RRGGBB (MIDP getColor) and the full ARGB value.
    int color() const noexcept { return static_cast<int>(static_cast<std::uint32_t>(color_) & 0x00FFFFFFu); }
    std::uint32_t argb_color() const noexcept { return color_; }
    int alpha_component() const noexcept { return static_cast<int>((color_ >> 24) & 0xFF); }
    void set_argb_color(std::uint32_t argb) noexcept { color_ = argb; }
    std::uint32_t* buffer_pixels() const noexcept { return buffer_; }
    int buffer_width() const noexcept { return buffer_width_; }
    int buffer_height() const noexcept { return buffer_height_; }

    void set_color(int rgb);
    void set_color(int red, int green, int blue);
    void set_gray_scale(int grey);
    int red_component() const noexcept { return static_cast<int>((color_ >> 16) & 0xFF); }
    int green_component() const noexcept { return static_cast<int>((color_ >> 8) & 0xFF); }
    int blue_component() const noexcept { return static_cast<int>(color_ & 0xFF); }
    int gray_scale() const noexcept { return (red_component() + green_component() + blue_component()) / 3; }

    int translate_x() const noexcept { return translate_x_; }
    int translate_y() const noexcept { return translate_y_; }
    void translate(int x, int y) noexcept;

    void plot_argb(int x, int y, std::uint32_t argb);

    void fill_rect(int x, int y, int width, int height);
    void draw_rect(int x, int y, int width, int height);

    int stroke_style() const noexcept { return stroke_style_; }
    void set_stroke_style(int style);

    void draw_line(int x1, int y1, int x2, int y2);

    // Copies ARGB pixels into the target (MIDP drawRGB). process_alpha=false ignores alpha.
    void draw_rgb(const std::uint32_t* rgb_data, int offset, int scanlength, int x, int y,
                  int width, int height, bool process_alpha);

    const Font& font() const noexcept { return *font_; }
    void set_font(const Font& font) noexcept { font_ = &font; }

    void draw_string(std::u16string_view str, int x, int y, int anchor);
    void draw_substring(std::u16string_view str, int offset, int len, int x, int y, int anchor);
    void draw_char(char16_t ch, int x, int y, int anchor);
    void draw_chars(const char16_t* data, int offset, int length, int x, int y, int anchor);

    void fill_triangle(int x1, int y1, int x2, int y2, int x3, int y3);

    void draw_image(const Image& img, int x, int y, int anchor);
    // MIDP drawRegion with the eight Sprite transforms (0..7).
    void draw_region(const Image& img, int xs, int ys, int w, int h, int transform,
                     int x_dest, int y_dest, int anchor);

    void draw_arc(int x, int y, int width, int height, int start_angle, int arc_angle);
    void fill_arc(int x, int y, int width, int height, int start_angle, int arc_angle);
    void draw_round_rect(int x, int y, int width, int height, int arc_width, int arc_height);
    void fill_round_rect(int x, int y, int width, int height, int arc_width, int arc_height);

    void draw_triangle_argb(int x1, int y1, int x2, int y2, int x3, int y3, std::uint32_t argb);
    void fill_triangle_argb(int x1, int y1, int x2, int y2, int x3, int y3, std::uint32_t argb);
    void draw_polygon_argb(const int* x_points, int x_offset, const int* y_points, int y_offset,
                           int n_points, std::uint32_t argb);
    void fill_polygon_argb(const int* x_points, int x_offset, const int* y_points, int y_offset,
                           int n_points, std::uint32_t argb);

private:
    void blend_idx(int idx, std::uint32_t argb);
    void blend_span(int row_start, int x0, int x1, std::uint32_t argb);
    void blend(std::uint32_t src, int index);
    void plot(int x, int y);
    void clamp_clip();
    void draw_glyph(char16_t ch, int x, int y);
    void fill_ellipse_sector(int x, int y, int width, int height, int start_deg, int arc_deg);
    void stroke_arc(int x, int y, int width, int height, int start_deg, int arc_deg);

    std::uint32_t* buffer_;
    int buffer_width_;
    int buffer_height_;

    std::uint32_t color_ = OPAQUE_BLACK;
    int translate_x_ = 0;
    int translate_y_ = 0;
    int clip_x_ = 0, clip_y_ = 0, clip_w_ = 0, clip_h_ = 0;
    const Font* font_ = &Font::default_font();
    int stroke_style_ = SOLID;
};

}  // namespace microemu::lcdui
