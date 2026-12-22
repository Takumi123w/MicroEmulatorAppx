#include "lcdui/text_field.hpp"

#include <algorithm>
#include <cstdlib>

#include "lcdui/game_action.hpp"

namespace microemu::lcdui {

namespace {
constexpr int PADDING = 3;
constexpr std::uint32_t kBlack = 0xFF000000u;
}  // namespace

TextField::TextField(std::u16string label, std::u16string text, int max_size, int constraints)
    : Item(std::move(label)), editor_(std::move(text), max_size, constraints) {}

void TextField::set_string(std::u16string text) {
    editor_.set_text(std::move(text));
    changed();
}

void TextField::insert(std::u16string_view src, int position) {
    editor_.insert(src, position);
    changed();
}

void TextField::remove(int offset, int length) {
    editor_.remove(offset, length);
    changed();
}

int TextField::set_max_size(int max_size) {
    editor_.set_max_size(max_size);
    changed();
    return editor_.max_size();
}

void TextField::set_constraints(int constraints) {
    editor_.set_constraints(constraints);
    changed();
}

bool TextField::apply_host_text(std::u16string_view text, int caret) {
    bool c = editor_.apply_host_text(text, caret);
    if (c) notify_state_changed();
    changed();
    return c;
}

bool TextField::type_char(char16_t c) {
    if (!editor_.insert_char(c)) return false;
    notify_state_changed();
    changed();
    return true;
}

bool TextField::backspace() {
    if (!editor_.backspace()) return false;
    notify_state_changed();
    changed();
    return true;
}

void TextField::move_caret(int delta) {
    editor_.move_caret(delta);
    changed();
}

void TextField::handle_tap(int local_x, int local_body_y, int width) {
    (void)local_body_y;
    const Font& font = Font::default_font();
    std::u16string shown = editor_.display();
    int caret_x = font.string_width(std::u16string_view(shown).substr(0, std::min<std::size_t>(static_cast<std::size_t>(editor_.caret()), shown.size())));
    int inner = width - 2 * PADDING - 2;
    int offset = std::max(0, caret_x - inner + 2);
    int target_x = local_x - (PADDING - offset);
    int best_pos = 0;
    int best_dist = std::abs(target_x);
    for (int i = 1; i <= static_cast<int>(shown.size()); ++i) {
        int dist = std::abs(font.string_width(std::u16string_view(shown).substr(0, static_cast<std::size_t>(i))) - target_x);
        if (dist <= best_dist) {
            best_dist = dist;
            best_pos = i;
        }
    }
    editor_.set_caret(best_pos);
    changed();
}

bool TextField::handle_key(int key_code) {
    if (key_code == GameAction::CODE_LEFT) editor_.move_caret(-1);
    else if (key_code == GameAction::CODE_RIGHT) editor_.move_caret(1);
    else if (!editor_.type(key_code)) return false;
    notify_state_changed();
    changed();
    return true;
}

int TextField::body_height(int width) const {
    (void)width;
    return Font::default_font().height() + 2 * PADDING + 2;
}

void TextField::paint_body(Graphics& g, int y, int width, bool focused) {
    const Font& font = Font::default_font();
    int box_h = font.height() + 2 * PADDING;
    g.set_argb_color(kBlack);
    g.draw_rect(0, y, width - 1, box_h);

    std::u16string shown = editor_.display();
    int caret_x = font.string_width(std::u16string_view(shown).substr(0, std::min<std::size_t>(static_cast<std::size_t>(editor_.caret()), shown.size())));
    int inner = width - 2 * PADDING - 2;
    // Scroll horizontally so the caret stays visible.
    int offset = std::max(0, caret_x - inner + 2);

    g.set_font(font);
    int cx = g.clip_x(), cy = g.clip_y(), cw = g.clip_width(), ch = g.clip_height();
    g.set_clip(1, y + 1, width - 2, box_h - 2);
    g.draw_string(shown, PADDING - offset, y + PADDING, Graphics::LEFT | Graphics::TOP);
    if (focused) g.fill_rect(PADDING + caret_x - offset, y + PADDING, 1, font.height());
    g.set_clip(cx, cy, cw, ch);
    (void)focused_;
}

}  // namespace microemu::lcdui
