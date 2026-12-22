#include "interp/host_sig.hpp"

#include <string>
#include <unordered_map>

namespace microemu::interp {
namespace {

using Table = std::unordered_map<std::string, HostOp>;

std::string key(std::string_view name, std::string_view desc) {
    std::string k;
    k.reserve(name.size() + 1 + desc.size());
    k.append(name);
    k.push_back('\0');
    k.append(desc);
    return k;
}

const Table& table_for(HostFamily family) {
    static const Table graphics = [] {
        Table t;
        t.emplace(key("setColor", "(I)V"), HostOp::g_set_color_i);
        t.emplace(key("setColor", "(III)V"), HostOp::g_set_color_iii);
        t.emplace(key("setGrayScale", "(I)V"), HostOp::g_set_gray_scale);
        t.emplace(key("getColor", "()I"), HostOp::g_get_color);
        t.emplace(key("getDisplayColor", "(I)I"), HostOp::g_get_display_color);
        t.emplace(key("getRedComponent", "()I"), HostOp::g_get_red);
        t.emplace(key("getGreenComponent", "()I"), HostOp::g_get_green);
        t.emplace(key("getBlueComponent", "()I"), HostOp::g_get_blue);
        t.emplace(key("getGrayScale", "()I"), HostOp::g_get_gray_scale);
        t.emplace(key("setStrokeStyle", "(I)V"), HostOp::g_set_stroke_style);
        t.emplace(key("getStrokeStyle", "()I"), HostOp::g_get_stroke_style);
        t.emplace(key("fillRect", "(IIII)V"), HostOp::g_fill_rect);
        t.emplace(key("drawRect", "(IIII)V"), HostOp::g_draw_rect);
        t.emplace(key("drawLine", "(IIII)V"), HostOp::g_draw_line);
        t.emplace(key("drawRoundRect", "(IIIIII)V"), HostOp::g_draw_round_rect);
        t.emplace(key("fillRoundRect", "(IIIIII)V"), HostOp::g_fill_round_rect);
        t.emplace(key("drawArc", "(IIIIII)V"), HostOp::g_draw_arc);
        t.emplace(key("fillArc", "(IIIIII)V"), HostOp::g_fill_arc);
        t.emplace(key("fillTriangle", "(IIIIII)V"), HostOp::g_fill_triangle);
        t.emplace(key("drawString", "(Ljava/lang/String;III)V"), HostOp::g_draw_string);
        t.emplace(key("drawSubstring", "(Ljava/lang/String;IIIII)V"), HostOp::g_draw_substring);
        t.emplace(key("drawChar", "(CIII)V"), HostOp::g_draw_char);
        t.emplace(key("drawChars", "([CIIIII)V"), HostOp::g_draw_chars);
        t.emplace(key("translate", "(II)V"), HostOp::g_translate);
        t.emplace(key("getTranslateX", "()I"), HostOp::g_get_translate_x);
        t.emplace(key("getTranslateY", "()I"), HostOp::g_get_translate_y);
        t.emplace(key("setClip", "(IIII)V"), HostOp::g_set_clip);
        t.emplace(key("clipRect", "(IIII)V"), HostOp::g_clip_rect);
        t.emplace(key("getClipX", "()I"), HostOp::g_get_clip_x);
        t.emplace(key("getClipY", "()I"), HostOp::g_get_clip_y);
        t.emplace(key("getClipWidth", "()I"), HostOp::g_get_clip_width);
        t.emplace(key("getClipHeight", "()I"), HostOp::g_get_clip_height);
        t.emplace(key("getFont", "()Ljavax/microedition/lcdui/Font;"), HostOp::g_get_font);
        t.emplace(key("setFont", "(Ljavax/microedition/lcdui/Font;)V"), HostOp::g_set_font);
        t.emplace(key("drawImage", "(Ljavax/microedition/lcdui/Image;III)V"), HostOp::g_draw_image);
        t.emplace(key("drawRegion", "(Ljavax/microedition/lcdui/Image;IIIIIIII)V"), HostOp::g_draw_region);
        t.emplace(key("drawRGB", "([IIIIIIIZ)V"), HostOp::g_draw_rgb);
        return t;
    }();
    static const Table image = [] {
        Table t;
        t.emplace(key("getWidth", "()I"), HostOp::img_get_width);
        t.emplace(key("getHeight", "()I"), HostOp::img_get_height);
        t.emplace(key("isMutable", "()Z"), HostOp::img_is_mutable);
        t.emplace(key("getGraphics", "()Ljavax/microedition/lcdui/Graphics;"), HostOp::img_get_graphics);
        t.emplace(key("getRGB", "([IIIIIII)V"), HostOp::img_get_rgb);
        return t;
    }();
    static const Table font = [] {
        Table t;
        t.emplace(key("getHeight", "()I"), HostOp::f_get_height);
        t.emplace(key("getBaselinePosition", "()I"), HostOp::f_get_baseline);
        t.emplace(key("charWidth", "(C)I"), HostOp::f_char_width);
        t.emplace(key("charsWidth", "([CII)I"), HostOp::f_chars_width);
        t.emplace(key("stringWidth", "(Ljava/lang/String;)I"), HostOp::f_string_width);
        t.emplace(key("substringWidth", "(Ljava/lang/String;II)I"), HostOp::f_substring_width);
        return t;
    }();
    switch (family) {
        case HostFamily::graphics: return graphics;
        case HostFamily::image: return image;
        case HostFamily::font: return font;
    }
    return graphics;
}

}  // namespace

HostOp resolve_host_op(HostFamily family, std::string_view name, std::string_view desc) {
    const Table& t = table_for(family);
    const auto it = t.find(key(name, desc));
    return it == t.end() ? HostOp::unknown : it->second;
}

}  // namespace microemu::interp
