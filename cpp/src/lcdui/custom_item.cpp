#include "lcdui/custom_item.hpp"

#include <algorithm>

namespace microemu::lcdui {

int CustomItem::body_height(int width) const {
    int pref = pref_content_height(width);
    return std::max(pref, min_content_height());
}

void CustomItem::paint_body(Graphics& g, int y, int width, bool focused) {
    (void)focused;
    int h = body_height(width);
    int cx = g.clip_x(), cy = g.clip_y(), cw = g.clip_width(), ch = g.clip_height();
    g.translate(0, y);
    g.set_clip(0, 0, width, h);
    paint(g, width, h);
    g.translate(0, -y);
    g.set_clip(cx, cy, cw, ch);
}

}  // namespace microemu::lcdui
