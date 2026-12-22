#include "lcdui/item.hpp"

#include <algorithm>
#include <stdexcept>

#include "lcdui/displayable.hpp"
#include "lcdui/form.hpp"
#include "lcdui/text_layout.hpp"

namespace microemu::lcdui {

namespace {
constexpr std::uint32_t kBlack = 0xFF000000u;
constexpr std::uint32_t kBlue = 0xFF0000FFu;
}  // namespace

void Item::set_label(std::u16string label) {
    label_ = std::move(label);
    changed();
}

void Item::set_layout(int layout) {
    layout_ = layout;
    changed();
}

void Item::set_preferred_size(int width, int height) {
    if ((width < 0 && width != -1) || (height < 0 && height != -1)) {
        throw std::invalid_argument("bad size");
    }
    pref_w_ = width;
    pref_h_ = height;
    changed();
}

int Item::minimum_width() const { return std::max(0, minimum_width_impl()); }

int Item::minimum_height() const { return std::max(0, minimum_height_impl()); }

void Item::add_command(const Command& cmd) {
    if (std::find(commands_.begin(), commands_.end(), &cmd) == commands_.end()) {
        commands_.push_back(&cmd);
    }
    changed();
}

void Item::remove_command(const Command& cmd) {
    auto it = std::find(commands_.begin(), commands_.end(), &cmd);
    if (it != commands_.end()) {
        commands_.erase(it);
        if (default_command_ == &cmd) default_command_ = nullptr;
        changed();
    }
}

void Item::set_default_command(const Command& cmd) {
    if (std::find(commands_.begin(), commands_.end(), &cmd) == commands_.end()) {
        commands_.push_back(&cmd);
    }
    default_command_ = &cmd;
    changed();
}

void Item::notify_state_changed() {
    if (owner_ != nullptr) owner_->notify_item_state_changed(*this);
}

void Item::changed() {
    if (host_ != nullptr) host_->repaint();
}

const Font& Item::label_font() {
    return Font::get_font(Font::FACE_SYSTEM, Font::STYLE_BOLD, Font::SIZE_SMALL);
}

int Item::label_height() const {
    return label_.empty() ? 0 : label_font().height();
}

int Item::paint_at(Graphics& g, int y, int width, bool focused) {
    int h = 0;
    if (!label_.empty()) {
        g.set_font(label_font());
        g.set_argb_color(kBlack);
        g.draw_string(fit_label_text(label_, label_font(), width), 0, y, Graphics::LEFT | Graphics::TOP);
        h += label_font().height();
    }
    paint_body(g, y + h, width, focused);
    return label_height() + body_height(width) + SPACING;
}

int Item::align_x(int width, int body_width) const {
    int align = layout_ & 0x0003;
    if (align == LAYOUT_RIGHT) return std::max(0, width - body_width);
    if (align == LAYOUT_CENTER) return std::max(0, (width - body_width) / 2);
    return 0;
}

std::u16string Item::fit_label_text(const std::u16string& label, const Font& font, int max) {
    return Displayable::fit_label(label, font, max);
}

StringItem::StringItem(std::u16string label, std::u16string text, int appearance_mode)
    : Item(std::move(label)), text_(std::move(text)), appearance_(appearance_mode) {
    if (appearance_mode != PLAIN && appearance_mode != HYPERLINK && appearance_mode != BUTTON) {
        throw std::invalid_argument("bad appearance mode");
    }
}

void StringItem::set_font(const Font& font) {
    font_ = &font;
    changed();
}

void StringItem::set_text(std::u16string text) {
    text_ = std::move(text);
    changed();
}

int StringItem::body_height(int width) const {
    if (text_.empty()) return 0;
    return static_cast<int>(wrap_text(text_, font(), width).size()) * font().height();
}

void StringItem::paint_body(Graphics& g, int y, int width, bool focused) {
    (void)focused;
    if (text_.empty()) return;
    const Font& f = font();
    g.set_font(f);
    g.set_argb_color(appearance_ == HYPERLINK ? kBlue : kBlack);
    int y0 = y;
    for (const std::u16string& line : wrap_text(text_, f, width)) {
        int x = align_x(width, f.string_width(line));
        g.draw_string(line, x, y0, Graphics::LEFT | Graphics::TOP);
        if (appearance_ == HYPERLINK) {
            int uy = y0 + f.baseline_position() + 1;
            g.draw_line(x, uy, x + f.string_width(line), uy);
        }
        y0 += f.height();
    }
    if (appearance_ == BUTTON) {
        g.set_argb_color(kBlack);
        g.draw_rect(0, y, width - 1, body_height(width) - 1);
    }
}

}  // namespace microemu::lcdui
