#include "lcdui/graphics.hpp"

#include <algorithm>
#include <cmath>
#include <cstdlib>
#include <limits>
#include <stdexcept>
#include <vector>

namespace microemu::lcdui {

namespace {

// Exact integer division by 255 for 0 <= t <= 65535 (no division instruction needed).
constexpr double kPi = 3.14159265358979323846;

constexpr int div255(int t) { return (t + 1 + (t >> 8)) >> 8; }

constexpr std::uint32_t opaque(std::uint32_t rgb) { return Graphics::OPAQUE_BLACK | (rgb & 0x00FFFFFFu); }

constexpr int alpha_of(std::uint32_t argb) { return static_cast<int>(argb >> 24); }

// True when an angle (degrees, counter-clockwise) lies in the sweep from start_deg.
bool in_sweep(double theta_deg, int start_deg, int arc_deg) {
    int span = std::abs(arc_deg);
    if (span >= 360) return true;
    double rel = arc_deg >= 0 ? theta_deg - start_deg : start_deg - theta_deg;
    rel = std::fmod(rel, 360.0);
    if (rel < 0) rel += 360.0;
    return rel <= span;
}

}  // namespace

Graphics::Graphics(std::uint32_t* buffer, int width, int height)
    : buffer_(buffer), buffer_width_(width), buffer_height_(height) {
    reset_clip();
}

void Graphics::reset_clip() {
    clip_x_ = 0;
    clip_y_ = 0;
    clip_w_ = buffer_width_;
    clip_h_ = buffer_height_;
}

void Graphics::set_clip(int x, int y, int width, int height) {
    // The MIDP clip is relative to the current translation.
    clip_x_ = x + translate_x_;
    clip_y_ = y + translate_y_;
    clip_w_ = width;
    clip_h_ = height;
    clamp_clip();
}

void Graphics::clip_rect(int x, int y, int width, int height) {
    int nx = x + translate_x_;
    int ny = y + translate_y_;
    int x0 = std::max(clip_x_, nx);
    int y0 = std::max(clip_y_, ny);
    int x1 = std::min(clip_x_ + clip_w_, nx + width);
    int y1 = std::min(clip_y_ + clip_h_, ny + height);
    clip_x_ = x0;
    clip_y_ = y0;
    clip_w_ = std::max(0, x1 - x0);
    clip_h_ = std::max(0, y1 - y0);
}

void Graphics::clamp_clip() {
    int x0 = std::max(0, clip_x_);
    int y0 = std::max(0, clip_y_);
    int x1 = std::min(buffer_width_, clip_x_ + clip_w_);
    int y1 = std::min(buffer_height_, clip_y_ + clip_h_);
    clip_x_ = x0;
    clip_y_ = y0;
    clip_w_ = std::max(0, x1 - x0);
    clip_h_ = std::max(0, y1 - y0);
}

void Graphics::set_color(int rgb) {
    color_ = opaque(static_cast<std::uint32_t>(rgb));
}

void Graphics::set_color(int red, int green, int blue) {
    set_color((red << 16) | (green << 8) | blue);
}

void Graphics::set_gray_scale(int grey) {
    if (grey < 0 || grey > 255) throw std::invalid_argument("grey must be 0..255");
    set_color(grey, grey, grey);
}

void Graphics::translate(int x, int y) noexcept {
    translate_x_ += x;
    translate_y_ += y;
}

void Graphics::blend_idx(int idx, std::uint32_t argb) {
    int a = alpha_of(argb);
    if (a == 0) return;
    if (a == 255) {
        buffer_[idx] = argb;
        return;
    }
    std::uint32_t dst = buffer_[idx];
    int inv = 255 - a;
    // Exact /255 via shift-add: a 50% white-over-green blend lands on exactly 255.
    int r = div255(static_cast<int>((argb >> 16) & 0xFF) * a + static_cast<int>((dst >> 16) & 0xFF) * inv);
    int g = div255(static_cast<int>((argb >> 8) & 0xFF) * a + static_cast<int>((dst >> 8) & 0xFF) * inv);
    int b = div255(static_cast<int>(argb & 0xFF) * a + static_cast<int>(dst & 0xFF) * inv);
    buffer_[idx] = opaque(static_cast<std::uint32_t>((r << 16) | (g << 8) | b));
}

void Graphics::blend_span(int row_start, int x0, int x1, std::uint32_t argb) {
    if (x0 >= x1) return;
    int a = alpha_of(argb);
    if (a == 0) return;
    if (a == 255) {
        std::fill(buffer_ + row_start + x0, buffer_ + row_start + x1, argb);
        return;
    }
    int src_r = static_cast<int>((argb >> 16) & 0xFF);
    int src_g = static_cast<int>((argb >> 8) & 0xFF);
    int src_b = static_cast<int>(argb & 0xFF);
    int inv = 255 - a;
    int src_r_base = src_r * a;
    int src_g_base = src_g * a;
    int src_b_base = src_b * a;
    int idx = row_start + x0;
    for (int px = x0; px < x1; ++px, ++idx) {
        std::uint32_t dst = buffer_[idx];
        int r = div255(src_r_base + static_cast<int>((dst >> 16) & 0xFF) * inv);
        int g = div255(src_g_base + static_cast<int>((dst >> 8) & 0xFF) * inv);
        int b = div255(src_b_base + static_cast<int>(dst & 0xFF) * inv);
        buffer_[idx] = opaque(static_cast<std::uint32_t>((r << 16) | (g << 8) | b));
    }
}

void Graphics::plot_argb(int x, int y, std::uint32_t argb) {
    int px = x + translate_x_;
    int py = y + translate_y_;
    if (px < clip_x_ || py < clip_y_ || px >= clip_x_ + clip_w_ || py >= clip_y_ + clip_h_) return;
    blend_idx(py * buffer_width_ + px, argb);
}

void Graphics::plot(int x, int y) {
    if (x < clip_x_ || y < clip_y_ || x >= clip_x_ + clip_w_ || y >= clip_y_ + clip_h_) return;
    blend_idx(y * buffer_width_ + x, color_);
}

void Graphics::fill_rect(int x, int y, int width, int height) {
    if (width <= 0 || height <= 0) return;
    int x0 = std::max(clip_x_, x + translate_x_);
    int y0 = std::max(clip_y_, y + translate_y_);
    int x1 = std::min(clip_x_ + clip_w_, x + translate_x_ + width);
    int y1 = std::min(clip_y_ + clip_h_, y + translate_y_ + height);
    int a = alpha_of(color_);
    if (a == 0) return;
    if (a == 255) {
        if (x0 >= x1 || y0 >= y1) return;
        int span = x1 - x0;
        for (int py = y0; py < y1; ++py) {
            std::uint32_t* row = buffer_ + py * buffer_width_ + x0;
            std::fill(row, row + span, color_);
        }
        return;
    }
    for (int py = y0; py < y1; ++py) {
        blend_span(py * buffer_width_, x0, x1, color_);
    }
}

void Graphics::draw_rect(int x, int y, int width, int height) {
    if (width < 0 || height < 0) return;
    draw_line(x, y, x + width, y);
    draw_line(x, y + height, x + width, y + height);
    draw_line(x, y, x, y + height);
    draw_line(x + width, y, x + width, y + height);
}

void Graphics::set_stroke_style(int style) {
    if (style != SOLID && style != DOTTED) throw std::invalid_argument("bad stroke style");
    stroke_style_ = style;
}

// Bresenham line in device space after translation.
void Graphics::draw_line(int x1, int y1, int x2, int y2) {
    x1 += translate_x_; y1 += translate_y_;
    x2 += translate_x_; y2 += translate_y_;
    if (stroke_style_ == SOLID && alpha_of(color_) == 255) {
        if (y1 == y2) {
            if (y1 < clip_y_ || y1 >= clip_y_ + clip_h_) return;
            int x0 = std::max(clip_x_, std::min(x1, x2));
            int xe = std::min(clip_x_ + clip_w_ - 1, std::max(x1, x2));
            std::uint32_t* row = buffer_ + y1 * buffer_width_;
            for (int px = x0; px <= xe; ++px) row[px] = color_;
            return;
        }
        if (x1 == x2) {
            if (x1 < clip_x_ || x1 >= clip_x_ + clip_w_) return;
            int y0 = std::max(clip_y_, std::min(y1, y2));
            int ye = std::min(clip_y_ + clip_h_ - 1, std::max(y1, y2));
            for (int py = y0; py <= ye; ++py) buffer_[py * buffer_width_ + x1] = color_;
            return;
        }
    }
    int dx = std::abs(x2 - x1), sx = x1 < x2 ? 1 : -1;
    int dy = -std::abs(y2 - y1), sy = y1 < y2 ? 1 : -1;
    int err = dx + dy;
    int step = 0;
    while (true) {
        if (stroke_style_ == SOLID || step % 2 == 0) plot(x1, y1);
        ++step;
        if (x1 == x2 && y1 == y2) break;
        int e2 = 2 * err;
        if (e2 >= dy) { err += dy; x1 += sx; }
        if (e2 <= dx) { err += dx; y1 += sy; }
    }
}

void Graphics::draw_rgb(const std::uint32_t* rgb_data, int offset, int scanlength, int x, int y,
                        int width, int height, bool process_alpha) {
    if (rgb_data == nullptr || width <= 0 || height <= 0) return;
    int dst_x0 = x + translate_x_;
    int dst_y0 = y + translate_y_;
    int x_start = std::max(clip_x_, dst_x0);
    int y_start = std::max(clip_y_, dst_y0);
    int x_end = std::min(clip_x_ + clip_w_, dst_x0 + width);
    int y_end = std::min(clip_y_ + clip_h_, dst_y0 + height);
    if (x_start >= x_end || y_start >= y_end) return;
    int row_start = y_start - dst_y0;
    int row_end = y_end - dst_y0;
    int col_start = x_start - dst_x0;
    int col_end = x_end - dst_x0;
    // Hoist the alpha-mode test out of the per-pixel loop: drawRGB is the hot path for sprites.
    if (process_alpha) {
        for (int row = row_start; row < row_end; ++row) {
            int src_base = offset + row * scanlength;
            int dst_row = (dst_y0 + row) * buffer_width_ + dst_x0;
            for (int col = col_start; col < col_end; ++col) {
                std::uint32_t src = rgb_data[src_base + col];
                if ((src >> 24) != 0) buffer_[dst_row + col] = src;
            }
        }
    } else {
        for (int row = row_start; row < row_end; ++row) {
            int src_base = offset + row * scanlength;
            int dst_row = (dst_y0 + row) * buffer_width_ + dst_x0;
            for (int col = col_start; col < col_end; ++col) {
                buffer_[dst_row + col] = opaque(rgb_data[src_base + col]);
            }
        }
    }
}

void Graphics::draw_string(std::u16string_view str, int x, int y, int anchor) {
    draw_substring(str, 0, static_cast<int>(str.size()), x, y, anchor);
}

void Graphics::draw_substring(std::u16string_view str, int offset, int len, int x, int y, int anchor) {
    int width = font_->substring_width(str, offset, len);
    int left = x;
    if ((anchor & HCENTER) != 0) left = x - width / 2;
    else if ((anchor & RIGHT) != 0) left = x - width;
    int top = y;
    if ((anchor & BASELINE) != 0) top = y - font_->baseline_position();
    else if ((anchor & BOTTOM) != 0) top = y - font_->height();
    else if ((anchor & VCENTER) != 0) top = y - font_->height() / 2;

    int dx = left;
    for (int i = 0; i < len; ++i) {
        char16_t ch = str[offset + i];
        draw_glyph(ch, dx + translate_x_, top + translate_y_);
        dx += font_->char_width(ch);
    }
}

void Graphics::draw_char(char16_t ch, int x, int y, int anchor) {
    std::u16string s(1, ch);
    draw_substring(s, 0, 1, x, y, anchor);
}

void Graphics::draw_chars(const char16_t* data, int offset, int length, int x, int y, int anchor) {
    draw_substring(std::u16string_view(data + offset, static_cast<std::size_t>(length)), 0, length, x, y, anchor);
}

// Solid triangle fill. A pixel is inside when it lies on the same side of all three edges.
void Graphics::fill_triangle(int x1, int y1, int x2, int y2, int x3, int y3) {
    x1 += translate_x_; y1 += translate_y_;
    x2 += translate_x_; y2 += translate_y_;
    x3 += translate_x_; y3 += translate_y_;
    int x0 = std::max(clip_x_, std::min(x1, std::min(x2, x3)));
    int y0 = std::max(clip_y_, std::min(y1, std::min(y2, y3)));
    int x_end = std::min(clip_x_ + clip_w_ - 1, std::max(x1, std::max(x2, x3)));
    int y_end = std::min(clip_y_ + clip_h_ - 1, std::max(y1, std::max(y2, y3)));
    if (x0 > x_end || y0 > y_end) return;
    int e12x = x2 - x1, e12y = y2 - y1;
    int e23x = x3 - x2, e23y = y3 - y2;
    int e31x = x1 - x3, e31y = y1 - y3;
    int da_dx = -2 * e12y, db_dx = -2 * e23y, dc_dx = -2 * e31y;
    int da_dy = 2 * e12x, db_dy = 2 * e23x, dc_dy = 2 * e31x;
    int dx01 = 2 * (x0 - x1) + 1, dy01 = 2 * (y0 - y1) + 1;
    int dx02 = 2 * (x0 - x2) + 1, dy02 = 2 * (y0 - y2) + 1;
    int dx03 = 2 * (x0 - x3) + 1, dy03 = 2 * (y0 - y3) + 1;
    int a_row = e12x * dy01 - e12y * dx01;
    int b_row = e23x * dy02 - e23y * dx02;
    int c_row = e31x * dy03 - e31y * dx03;
    for (int py = y0; py <= y_end; ++py) {
        int row = py * buffer_width_;
        int a = a_row, b = b_row, c = c_row;
        for (int px = x0; px <= x_end; ++px) {
            if ((a >= 0 && b >= 0 && c >= 0) || (a <= 0 && b <= 0 && c <= 0)) {
                buffer_[row + px] = color_;
            }
            a += da_dx;
            b += db_dx;
            c += dc_dx;
        }
        a_row += da_dy;
        b_row += db_dy;
        c_row += dc_dy;
    }
}

void Graphics::draw_glyph(char16_t ch, int x, int y) {
    font_->renderer().draw_char(buffer_, buffer_width_, buffer_height_, *font_, ch, x, y,
                                opaque(color_), clip_x_, clip_y_, clip_w_, clip_h_);
}

void Graphics::draw_image(const Image& img, int x, int y, int anchor) {
    draw_region(img, 0, 0, img.width(), img.height(), 0, x, y, anchor);
}

// MIDP drawRegion with the eight Sprite transforms. The table maps a pixel of the transformed
// region back to the source region; w/h are the source region's size.
void Graphics::draw_region(const Image& img, int xs, int ys, int w, int h, int transform,
                           int x_dest, int y_dest, int anchor) {
    if (w < 0 || h < 0) throw std::invalid_argument("negative region size");
    if (transform < 0 || transform > 7) throw std::invalid_argument("bad transform");

    bool swapped = (transform == 4 || transform == 5 || transform == 6 || transform == 7);
    int dw = swapped ? h : w;
    int dh = swapped ? w : h;
    int left = x_dest;
    int top = y_dest;
    if ((anchor & HCENTER) != 0) left -= dw / 2;
    else if ((anchor & RIGHT) != 0) left -= dw;
    if ((anchor & VCENTER) != 0) top -= dh / 2;
    else if ((anchor & BOTTOM) != 0) top -= dh;

    const auto& src_pixels = img.pixels();
    int src_stride = img.width();

    if (transform == 0) {
        int dst_x0 = left + translate_x_;
        int dst_y0 = top + translate_y_;
        int x_start = std::max(clip_x_, dst_x0);
        int y_start = std::max(clip_y_, dst_y0);
        int x_end = std::min(clip_x_ + clip_w_, dst_x0 + dw);
        int y_end = std::min(clip_y_ + clip_h_, dst_y0 + dh);
        int sx_off = xs - dst_x0;
        int sy_off = ys - dst_y0;
        if (x_start + sx_off < 0) x_start = -sx_off;
        if (y_start + sy_off < 0) y_start = -sy_off;
        if (x_end + sx_off > img.width()) x_end = img.width() - sx_off;
        if (y_end + sy_off > img.height()) y_end = img.height() - sy_off;
        if (x_start >= x_end || y_start >= y_end) return;

        if (img.is_opaque()) {
            int span = x_end - x_start;
            for (int py = y_start; py < y_end; ++py) {
                const std::uint32_t* from = src_pixels.data() + (py + sy_off) * src_stride + sx_off + x_start;
                std::copy(from, from + span, buffer_ + py * buffer_width_ + x_start);
            }
            return;
        }
        for (int py = y_start; py < y_end; ++py) {
            int src_row = (py + sy_off) * src_stride + sx_off;
            int dst_row = py * buffer_width_;
            for (int px = x_start; px < x_end; ++px) {
                std::uint32_t src = src_pixels[src_row + px];
                int sa = static_cast<int>((src >> 24) & 0xFF);
                if (sa == 0) continue;
                if (sa == 255) {
                    buffer_[dst_row + px] = opaque(src);
                    continue;
                }
                blend(src, dst_row + px);
            }
        }
        return;
    }

    int clip_right = clip_x_ + clip_w_;
    int clip_bottom = clip_y_ + clip_h_;
    int base_dest_x = left + translate_x_;
    int base_dest_y = top + translate_y_;
    int dy_start = std::max(0, clip_y_ - base_dest_y);
    int dy_end = std::min(dh, clip_bottom - base_dest_y);
    int dx_start = std::max(0, clip_x_ - base_dest_x);
    int dx_end = std::min(dw, clip_right - base_dest_x);
    if (dx_start >= dx_end || dy_start >= dy_end) return;

    // Hoist the transform mapping out of the per-pixel loop into linear index steps.
    int sx0, sy0, step_x, step_y;
    switch (transform) {
        case 1: sx0 = xs; sy0 = ys + h - 1; step_x = 1; step_y = -src_stride; break;               // MIRROR_ROT180
        case 2: sx0 = xs + w - 1; sy0 = ys; step_x = -1; step_y = src_stride; break;               // MIRROR
        case 3: sx0 = xs + w - 1; sy0 = ys + h - 1; step_x = -1; step_y = -src_stride; break;      // ROT180
        case 4: sx0 = xs; sy0 = ys; step_x = src_stride; step_y = 1; break;                        // MIRROR_ROT270
        case 5: sx0 = xs; sy0 = ys + h - 1; step_x = -src_stride; step_y = 1; break;               // ROT90
        case 6: sx0 = xs + w - 1; sy0 = ys; step_x = src_stride; step_y = -1; break;               // ROT270
        default: sx0 = xs + w - 1; sy0 = ys + h - 1; step_x = -src_stride; step_y = -1; break;     // MIRROR_ROT90 (7)
    }
    int src_row_base = sy0 * src_stride + sx0 + dy_start * step_y + dx_start * step_x;

    if (img.is_opaque()) {
        for (int dy = dy_start; dy < dy_end; ++dy) {
            int dst_row = (base_dest_y + dy) * buffer_width_ + base_dest_x;
            int src_idx = src_row_base;
            for (int dx = dx_start; dx < dx_end; ++dx) {
                buffer_[dst_row + dx] = src_pixels[src_idx];
                src_idx += step_x;
            }
            src_row_base += step_y;
        }
        return;
    }

    for (int dy = dy_start; dy < dy_end; ++dy) {
        int dst_row = (base_dest_y + dy) * buffer_width_ + base_dest_x;
        int src_idx = src_row_base;
        for (int dx = dx_start; dx < dx_end; ++dx) {
            std::uint32_t src = src_pixels[src_idx];
            src_idx += step_x;
            std::uint32_t sa = src >> 24;
            if (sa == 0) continue;
            int idx = dst_row + dx;
            // Rotated/mirrored sprites are almost entirely opaque; handle that inline.
            if (sa == 255) buffer_[idx] = opaque(src);
            else blend(src, idx);
        }
        src_row_base += step_y;
    }
}

// Source-over blending; fully transparent pixels are skipped and opaque ones are copied.
void Graphics::blend(std::uint32_t src, int index) {
    int sa = static_cast<int>(src >> 24);
    if (sa == 0) return;
    std::uint32_t dst = buffer_[index];
    int da = static_cast<int>(dst >> 24);
    if (da == 0 || sa == 255) {
        buffer_[index] = opaque(src);
        return;
    }
    int inv = 255 - sa;
    if (da == 255) {
        int r = div255(static_cast<int>((src >> 16) & 0xFF) * sa + static_cast<int>((dst >> 16) & 0xFF) * inv);
        int g = div255(static_cast<int>((src >> 8) & 0xFF) * sa + static_cast<int>((dst >> 8) & 0xFF) * inv);
        int b = div255(static_cast<int>(src & 0xFF) * sa + static_cast<int>(dst & 0xFF) * inv);
        buffer_[index] = opaque(static_cast<std::uint32_t>((r << 16) | (g << 8) | b));
        return;
    }
    int na = sa + div255(da * inv);
    if (na == 0) {
        buffer_[index] = 0;
        return;
    }
    int sr = static_cast<int>((src >> 16) & 0xFF), sg = static_cast<int>((src >> 8) & 0xFF), sb = static_cast<int>(src & 0xFF);
    int dr = static_cast<int>((dst >> 16) & 0xFF), dg = static_cast<int>((dst >> 8) & 0xFF), db = static_cast<int>(dst & 0xFF);
    int w2 = da * inv; // dst weight, scaled by 255
    int denom = na * 255;
    int rr = (sr * sa * 255 + dr * w2) / denom;
    int rg = (sg * sa * 255 + dg * w2) / denom;
    int rb = (sb * sa * 255 + db * w2) / denom;
    buffer_[index] = (static_cast<std::uint32_t>(na) << 24) | (static_cast<std::uint32_t>(rr) << 16) |
                     (static_cast<std::uint32_t>(rg) << 8) | static_cast<std::uint32_t>(rb);
}

// ---- Arcs and round rectangles. MIDP conventions: angles in degrees, counter-clockwise from
// 3 o'clock; a positive arc angle sweeps counter-clockwise. Round-rect arc sizes are diameters.

void Graphics::draw_arc(int x, int y, int width, int height, int start_angle, int arc_angle) {
    if (width < 0 || height < 0 || arc_angle == 0) return;
    stroke_arc(x, y, width, height, start_angle, arc_angle);
}

void Graphics::fill_arc(int x, int y, int width, int height, int start_angle, int arc_angle) {
    if (width <= 0 || height <= 0 || arc_angle == 0) return;
    fill_ellipse_sector(x, y, width, height, start_angle, arc_angle);
}

void Graphics::draw_round_rect(int x, int y, int width, int height, int arc_width, int arc_height) {
    if (width < 0 || height < 0) return;
    int aw = std::min(std::max(arc_width, 0), width), ah = std::min(std::max(arc_height, 0), height);
    int rx = aw / 2, ry = ah / 2;
    draw_line(x + rx, y, x + width - rx, y);
    draw_line(x + rx, y + height, x + width - rx, y + height);
    draw_line(x, y + ry, x, y + height - ry);
    draw_line(x + width, y + ry, x + width, y + height - ry);
    stroke_arc(x, y, aw, ah, 90, 90);
    stroke_arc(x + width - aw, y, aw, ah, 0, 90);
    stroke_arc(x + width - aw, y + height - ah, aw, ah, 270, 90);
    stroke_arc(x, y + height - ah, aw, ah, 180, 90);
}

void Graphics::fill_round_rect(int x, int y, int width, int height, int arc_width, int arc_height) {
    if (width <= 0 || height <= 0) return;
    int aw = std::min(std::max(arc_width, 0), width), ah = std::min(std::max(arc_height, 0), height);
    int rx = aw / 2, ry = ah / 2;
    fill_rect(x + rx, y, width - 2 * rx, height);
    fill_rect(x, y + ry, width, height - 2 * ry);
    fill_ellipse_sector(x, y, aw, ah, 90, 90);
    fill_ellipse_sector(x + width - aw, y, aw, ah, 0, 90);
    fill_ellipse_sector(x + width - aw, y + height - ah, aw, ah, 270, 90);
    fill_ellipse_sector(x, y + height - ah, aw, ah, 180, 90);
}

// Fills the pixels whose centers lie inside an ellipse sector, then clips to the clip rect.
void Graphics::fill_ellipse_sector(int x, int y, int width, int height, int start_deg, int arc_deg) {
    double rx = width / 2.0, ry = height / 2.0;
    double cx = x + rx + translate_x_, cy = y + ry + translate_y_;
    int x0 = std::max(clip_x_, static_cast<int>(std::floor(cx - rx)));
    int x1 = std::min(clip_x_ + clip_w_ - 1, static_cast<int>(std::ceil(cx + rx)));
    int y0 = std::max(clip_y_, static_cast<int>(std::floor(cy - ry)));
    int y1 = std::min(clip_y_ + clip_h_ - 1, static_cast<int>(std::ceil(cy + ry)));
    for (int py = y0; py <= y1; ++py) {
        double dy = (cy - (py + 0.5)) / ry; // y grows downward on screen, so flip it
        for (int px = x0; px <= x1; ++px) {
            double dx = (px + 0.5 - cx) / rx;
            if (dx * dx + dy * dy > 1.0) continue;
            if (!in_sweep(std::atan2(dy, dx) * 180.0 / kPi, start_deg, arc_deg)) continue;
            buffer_[py * buffer_width_ + px] = color_;
        }
    }
}

// Outline of an elliptical arc, drawn by sampling the sweep finely enough for no gaps.
void Graphics::stroke_arc(int x, int y, int width, int height, int start_deg, int arc_deg) {
    double rx = width / 2.0, ry = height / 2.0;
    double cx = x + rx + translate_x_, cy = y + ry + translate_y_;
    double span = std::min(static_cast<double>(std::abs(arc_deg)), 360.0);
    double sign = arc_deg >= 0 ? 1.0 : -1.0;
    double circumference = 2 * kPi * std::max(rx, ry);
    int steps = std::max(1, static_cast<int>(std::ceil(circumference * span / 360.0 * 2)));
    for (int i = 0; i <= steps; ++i) {
        if (stroke_style_ != SOLID && i % 2 != 0) continue;
        double rad = (start_deg + sign * span * i / steps) * kPi / 180.0;
        int px = static_cast<int>(std::floor(cx + rx * std::cos(rad)));
        int py = static_cast<int>(std::floor(cy - ry * std::sin(rad)));
        plot(px, py);
    }
}

void Graphics::draw_triangle_argb(int x1, int y1, int x2, int y2, int x3, int y3, std::uint32_t argb) {
    std::uint32_t prev = color_;
    color_ = argb;
    draw_line(x1, y1, x2, y2);
    draw_line(x2, y2, x3, y3);
    draw_line(x3, y3, x1, y1);
    color_ = prev;
}

void Graphics::fill_triangle_argb(int x1, int y1, int x2, int y2, int x3, int y3, std::uint32_t argb) {
    std::uint32_t prev = color_;
    color_ = argb;
    fill_triangle(x1, y1, x2, y2, x3, y3);
    color_ = prev;
}

void Graphics::draw_polygon_argb(const int* x_points, int x_offset, const int* y_points, int y_offset,
                                 int n_points, std::uint32_t argb) {
    if (x_points == nullptr || y_points == nullptr || n_points <= 0) return;
    std::uint32_t prev = color_;
    color_ = argb;
    if (n_points == 1) {
        plot(x_points[x_offset] + translate_x_, y_points[y_offset] + translate_y_);
    } else {
        for (int i = 0; i < n_points; ++i) {
            int j = (i + 1) % n_points;
            draw_line(x_points[x_offset + i], y_points[y_offset + i],
                      x_points[x_offset + j], y_points[y_offset + j]);
        }
    }
    color_ = prev;
}

void Graphics::fill_polygon_argb(const int* x_points, int x_offset, const int* y_points, int y_offset,
                                 int n_points, std::uint32_t argb) {
    if (x_points == nullptr || y_points == nullptr || n_points < 3) return;
    if (alpha_of(argb) == 0) return;
    int min_y = std::numeric_limits<int>::max(), max_y = std::numeric_limits<int>::min();
    for (int i = 0; i < n_points; ++i) {
        int py = y_points[y_offset + i] + translate_y_;
        min_y = std::min(min_y, py);
        max_y = std::max(max_y, py);
    }
    int y0 = std::max(clip_y_, min_y);
    int y1 = std::min(clip_y_ + clip_h_ - 1, max_y);
    if (y0 > y1) return;
    std::vector<int> nodes(static_cast<std::size_t>(n_points));
    for (int py = y0; py <= y1; ++py) {
        int count = 0;
        int j = n_points - 1;
        for (int i = 0; i < n_points; ++i) {
            int yi = y_points[y_offset + i] + translate_y_;
            int yj = y_points[y_offset + j] + translate_y_;
            if ((yi < py && yj >= py) || (yj < py && yi >= py)) {
                int xi = x_points[x_offset + i] + translate_x_;
                int xj = x_points[x_offset + j] + translate_x_;
                nodes[count++] = xi + (py - yi) * (xj - xi) / (yj - yi);
            }
            j = i;
        }
        std::sort(nodes.begin(), nodes.begin() + count);
        int row = py * buffer_width_;
        for (int i = 0; i + 1 < count; i += 2) {
            int x0 = std::max(clip_x_, nodes[i]);
            int x1 = std::min(clip_x_ + clip_w_, nodes[i + 1] + 1);
            blend_span(row, x0, x1, argb);
        }
    }
}

}  // namespace microemu::lcdui
