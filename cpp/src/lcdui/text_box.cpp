#include "lcdui/text_box.hpp"

#include <algorithm>
#include <cstdlib>

#include "lcdui/game_action.hpp"
#include "lcdui/text_layout.hpp"

namespace microemu::lcdui {

namespace {
constexpr std::uint32_t kBlack = 0xFF000000u;
}  // namespace

TextBox::TextBox(std::u16string title, std::u16string text, int max_size, int constraints)
    : Screen(std::move(title)), editor_(std::move(text), max_size, constraints) {}

void TextBox::set_string(std::u16string text) {
    editor_.set_text(std::move(text));
    repaint();
}

void TextBox::insert(std::u16string_view src, int position) {
    editor_.insert(src, position);
    repaint();
}

void TextBox::remove(int offset, int length) {
    editor_.remove(offset, length);
    repaint();
}

int TextBox::set_max_size(int max_size) {
    editor_.set_max_size(max_size);
    repaint();
    return editor_.max_size();
}

void TextBox::set_constraints(int constraints) {
    editor_.set_constraints(constraints);
    repaint();
}

bool TextBox::apply_host_text(std::u16string_view text, int caret) {
    bool c = editor_.apply_host_text(text, caret);
    repaint();
    return c;
}

bool TextBox::type_char(char16_t c) {
    if (!editor_.insert_char(c)) return false;
    repaint();
    return true;
}

bool TextBox::backspace() {
    if (!editor_.backspace()) return false;
    repaint();
    return true;
}

void TextBox::move_caret(int delta) {
    editor_.move_caret(delta);
    repaint();
}

void TextBox::on_pointer_released(int x, int y) {
    const Font& font = Font::default_font();
    std::u16string shown = editor_.display();
    std::vector<std::u16string> lines = wrap_text(shown, font, width() - 2 * PADDING);
    int row = std::max(0, std::min(static_cast<int>(lines.size()) - 1, (y - (PADDING + 1)) / font.height()));
    int offset = 0;
    for (int r = 0; r < row; ++r) offset += static_cast<int>(lines[static_cast<std::size_t>(r)].size());
    std::u16string line = lines.empty() ? u"" : lines[static_cast<std::size_t>(row)];
    int target_x = x - (PADDING + 1);
    int best_col = 0;
    int best_dist = std::abs(target_x);
    for (int i = 1; i <= static_cast<int>(line.size()); ++i) {
        int dist = std::abs(font.string_width(std::u16string_view(line).substr(0, static_cast<std::size_t>(i))) - target_x);
        if (dist <= best_dist) {
            best_dist = dist;
            best_col = i;
        }
    }
    editor_.set_caret(std::min(static_cast<int>(shown.size()), offset + best_col));
    repaint();
    if (is_editable()) request_text_input(this);
}

bool TextBox::handle_key(int key_code) {
    // Only the arrow keys move the caret; keypad digits type in a text box.
    if (key_code == GameAction::CODE_LEFT) editor_.move_caret(-1);
    else if (key_code == GameAction::CODE_RIGHT) editor_.move_caret(1);
    else if (!editor_.type(key_code)) return false;
    repaint();
    return true;
}

void TextBox::paint(Graphics& g) {
    const Font& font = Font::default_font();
    g.set_font(font);
    std::u16string shown = editor_.display();
    std::vector<std::u16string> lines = wrap_text(shown, font, width() - 2 * PADDING);
    int box_h = std::max<int>(1, static_cast<int>(lines.size())) * font.height() + 2 * PADDING;
    g.set_argb_color(kBlack);
    g.draw_rect(1, 1, width() - 3, box_h);

    int y = PADDING + 1;
    for (const std::u16string& line : lines) {
        g.draw_string(line, PADDING + 1, y, Graphics::LEFT | Graphics::TOP);
        y += font.height();
    }

    // Caret: find the line that holds it by wrapping the text before the caret.
    std::size_t upto = std::min<std::size_t>(static_cast<std::size_t>(editor_.caret()), shown.size());
    std::vector<std::u16string> before = wrap_text(std::u16string_view(shown).substr(0, upto), font, width() - 2 * PADDING);
    int row = std::max(0, static_cast<int>(before.size()) - 1);
    int col = before.empty() ? 0 : font.string_width(before.back());
    int cx = PADDING + 1 + col;
    int cy = PADDING + 1 + row * font.height();
    g.fill_rect(cx, cy, 1, font.height());
}

}  // namespace microemu::lcdui
