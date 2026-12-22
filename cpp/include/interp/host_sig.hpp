// Port of uwp-template/Interp/HostSig.cs: maps (name, descriptor) of host methods reached from
// bytecode to a small integer opcode, so dispatch can switch on an enum instead of comparing
// strings on every call. The family separates hosts that share a signature (Image.getWidth and
// Canvas.getWidth are both "getWidth()I").
//
// The C# keeps a per-thread memo in front of the lookup. That is a performance item for the VM port
// and is not here yet, so Resolve does a table lookup each time.
#pragma once

#include <string_view>

namespace microemu::interp {

enum class HostOp {
    unknown = 0,

    // javax.microedition.lcdui.Graphics
    g_set_color_i, g_set_color_iii, g_set_gray_scale, g_get_color, g_get_display_color,
    g_get_red, g_get_green, g_get_blue, g_get_gray_scale, g_set_stroke_style, g_get_stroke_style,
    g_fill_rect, g_draw_rect, g_draw_line, g_draw_round_rect, g_fill_round_rect, g_draw_arc,
    g_fill_arc, g_fill_triangle, g_draw_string, g_draw_substring, g_draw_char, g_draw_chars,
    g_translate, g_get_translate_x, g_get_translate_y, g_set_clip, g_clip_rect,
    g_get_clip_x, g_get_clip_y, g_get_clip_width, g_get_clip_height, g_get_font, g_set_font,
    g_draw_image, g_draw_region, g_draw_rgb,

    // javax.microedition.lcdui.Image
    img_get_width, img_get_height, img_is_mutable, img_get_graphics, img_get_rgb,

    // javax.microedition.lcdui.Font
    f_get_height, f_get_baseline, f_char_width, f_chars_width, f_string_width, f_substring_width,
};

enum class HostFamily { graphics = 0, image = 1, font = 2 };

// Returns HostOp::unknown for an unrecognised pair.
HostOp resolve_host_op(HostFamily family, std::string_view name, std::string_view desc);

}  // namespace microemu::interp
