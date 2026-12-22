#include "lcdui/displayable.hpp"

#include <algorithm>

#include "lcdui/display.hpp"
#include "lcdui/game_action.hpp"

namespace microemu::lcdui {

namespace {
constexpr int MENU_ROW_PADDING = 4;
constexpr std::uint32_t kTitleBg = 0xFF1E4D8Cu;
constexpr std::uint32_t kWhite = 0xFFFFFFFFu;
constexpr std::uint32_t kBlack = 0xFF000000u;
constexpr std::uint32_t kTickerBg = 0xFFE0E0E0u;
constexpr std::uint32_t kSoftBg = 0xFF303030u;
constexpr std::uint32_t kMenuBg = 0xFF202020u;
constexpr std::uint32_t kMenuFocus = 0xFF3399FFu;
}  // namespace

int Displayable::screen_width = 240;
int Displayable::screen_height = 320;

void Displayable::set_title(std::u16string title) {
    title_ = std::move(title);
    repaint();
}

int Displayable::height() const {
    return std::max(0, screen_height - (soft_key_bar_shown() ? SOFT_KEY_BAR_PX : 0) - content_top());
}

bool Displayable::is_shown() const noexcept {
    return current_display_ != nullptr && current_display_->current() == this;
}

void Displayable::set_ticker(std::unique_ptr<Ticker> ticker) {
    ticker_ = std::move(ticker);
    repaint();
}

void Displayable::add_command(const Command& cmd) {
    if (std::find(commands_.begin(), commands_.end(), &cmd) != commands_.end()) return;
    commands_.push_back(&cmd);
    commands_changed();
}

void Displayable::remove_command(const Command& cmd) {
    auto it = std::find(commands_.begin(), commands_.end(), &cmd);
    if (it != commands_.end()) {
        commands_.erase(it);
        commands_changed();
    }
}

void Displayable::repaint() {
    if (current_display_ != nullptr) current_display_->request_repaint();
}

int Displayable::title_height() const {
    return shows_title() ? Font::get_font(Font::FACE_SYSTEM, Font::STYLE_BOLD, Font::SIZE_MEDIUM).height() + 6 : 0;
}

int Displayable::ticker_height() const {
    return ticker_ ? Font::default_font().height() + 4 : 0;
}

int Displayable::content_top() const { return title_height() + ticker_height(); }

int Displayable::soft_key_bar_height() const { return soft_key_bar_shown() ? SOFT_KEY_BAR_PX : 0; }

bool Displayable::soft_key_bar_shown() const {
    return !full_screen_mode_ && !soft_key_commands().empty();
}

std::vector<const Command*> Displayable::sort_by_priority(const std::vector<const Command*>& source) {
    std::vector<const Command*> sorted = source;
    std::stable_sort(sorted.begin(), sorted.end(),
                     [](const Command* a, const Command* b) { return a->priority() < b->priority(); });
    return sorted;
}

std::vector<const Command*> Displayable::soft_key_commands() const {
    return sort_by_priority(commands_);
}

void Displayable::dispatch_command(const Command& c) {
    if (listener_ != nullptr) listener_->command_action(c, *this);
}

void Displayable::commands_changed() {
    size_changed(width(), height());
    repaint();
}

void Displayable::show_notify_internal(Display& d) {
    current_display_ = &d;
    size_changed(width(), height());
    show_notify();
}

void Displayable::hide_notify_internal() {
    hide_notify();
    current_display_ = nullptr;
}

void Displayable::request_text_input(void* target) {
    if (current_display_ != nullptr) current_display_->notify_text_input_requested(target);
}

void Displayable::dismiss_text_input() {
    if (current_display_ != nullptr) current_display_->notify_text_input_dismissed();
}

bool Displayable::handle_command_key(int key_code) {
    if (menu_open_) return handle_menu_key(key_code);
    if (key_code != GameAction::CODE_SOFT1 && key_code != GameAction::CODE_SOFT2) return false;
    std::vector<const Command*> cmds = soft_key_commands();
    if (cmds.empty()) return false;
    if (key_code == GameAction::CODE_SOFT1) {
        dispatch_command(*cmds[0]);
        return true;
    }
    if (cmds.size() == 2) {
        dispatch_command(*cmds[1]);
        return true;
    }
    if (cmds.size() > 2) {
        menu_commands_.assign(cmds.begin() + 1, cmds.end());
        menu_focus_ = 0;
        menu_open_ = true;
        repaint();
        return true;
    }
    return false;
}

bool Displayable::handle_menu_key(int key_code) {
    if (key_code == GameAction::CODE_SOFT2) {
        close_menu();
        return true;
    }
    int ga = GameAction::FromKeyCode(key_code);
    if (key_code == GameAction::CODE_SOFT1 || ga == GameAction::FIRE) {
        const Command* picked = menu_commands_[static_cast<std::size_t>(menu_focus_)];
        close_menu();
        dispatch_command(*picked);
        return true;
    }
    if (ga == GameAction::UP && menu_focus_ > 0) --menu_focus_;
    else if (ga == GameAction::DOWN && menu_focus_ < static_cast<int>(menu_commands_.size()) - 1) ++menu_focus_;
    repaint();
    return true;
}

void Displayable::close_menu() {
    menu_open_ = false;
    repaint();
}

void Displayable::handle_pointer_pressed(int x, int y) {
    if (menu_open_ || (soft_key_bar_shown() && y >= screen_height - SOFT_KEY_BAR_PX)) {
        pointer_in_chrome_ = true;
        return;
    }
    pointer_in_chrome_ = false;
    int cy = y - content_top();
    if (cy >= 0 && cy < height()) on_pointer_pressed(x, cy);
}

void Displayable::handle_pointer_dragged(int x, int y) {
    if (pointer_in_chrome_) return;
    on_pointer_dragged(x, y - content_top());
}

void Displayable::handle_pointer_released(int x, int y) {
    if (pointer_in_chrome_) {
        pointer_in_chrome_ = false;
        if (menu_open_) {
            int bar_y = screen_height - SOFT_KEY_BAR_PX;
            const Font& font = Font::default_font();
            int row_h = font.height() + MENU_ROW_PADDING;
            int top = bar_y - (static_cast<int>(menu_commands_.size()) * row_h + MENU_ROW_PADDING);
            if (y >= top && y < bar_y) {
                int idx = (y - (top + MENU_ROW_PADDING / 2)) / row_h;
                if (idx >= 0 && idx < static_cast<int>(menu_commands_.size())) {
                    const Command* picked = menu_commands_[static_cast<std::size_t>(idx)];
                    close_menu();
                    dispatch_command(*picked);
                    return;
                }
            }
            close_menu();
            return;
        }
        if (soft_key_bar_shown() && y >= screen_height - SOFT_KEY_BAR_PX) {
            if (x < screen_width / 2) handle_command_key(GameAction::CODE_SOFT1);
            else handle_command_key(GameAction::CODE_SOFT2);
        }
        return;
    }
    int cy = y - content_top();
    if (cy >= 0 && cy < height()) on_pointer_released(x, cy);
}

void Displayable::paint_decorations(Graphics& g) {
    paint_title(g);
    paint_ticker(g);
    paint_soft_keys(g);
}

void Displayable::paint_title(Graphics& g) {
    int h = title_height();
    if (h == 0) return;
    const Font& title_font = Font::get_font(Font::FACE_SYSTEM, Font::STYLE_BOLD, Font::SIZE_MEDIUM);
    g.set_argb_color(kTitleBg);
    g.fill_rect(0, 0, screen_width, h);
    g.set_font(title_font);
    g.set_argb_color(kWhite);
    g.draw_string(fit_label(title_, title_font, screen_width - 8), 4, 3, Graphics::LEFT | Graphics::TOP);
}

void Displayable::paint_ticker(Graphics& g) {
    if (!ticker_) return;
    const Font& font = Font::default_font();
    int top = title_height();
    g.set_font(font);
    g.set_argb_color(kTickerBg);
    g.fill_rect(0, top, screen_width, ticker_height());
    g.set_clip(0, top, screen_width, ticker_height());
    g.set_argb_color(kBlack);
    int period = ticker_->period();
    for (int x = -ticker_->offset(); x < screen_width; x += period) {
        g.draw_string(ticker_->get_string(), x, top + 2, Graphics::LEFT | Graphics::TOP);
    }
    g.reset_clip();
}

void Displayable::paint_soft_keys(Graphics& g) {
    std::vector<const Command*> cmds = soft_key_commands();
    if (cmds.empty() || full_screen_mode_) return;
    const Font& font = Font::default_font();
    int bar_y = screen_height - SOFT_KEY_BAR_PX;
    int text_y = bar_y + (SOFT_KEY_BAR_PX - font.height()) / 2;
    g.set_font(font);
    g.set_argb_color(kSoftBg);
    g.fill_rect(0, bar_y, screen_width, SOFT_KEY_BAR_PX);
    g.set_argb_color(kWhite);
    g.draw_string(fit_label(cmds[0]->label(), font, screen_width / 2 - 8), 4, text_y, Graphics::LEFT | Graphics::TOP);
    std::u16string right;
    bool has_right = false;
    if (cmds.size() == 2) {
        right = cmds[1]->label();
        has_right = true;
    } else if (cmds.size() > 2) {
        right = u"Menu";
        has_right = true;
    }
    if (has_right) {
        right = fit_label(right, font, screen_width / 2 - 8);
        g.draw_string(right, screen_width - 4 - font.string_width(right), text_y, Graphics::LEFT | Graphics::TOP);
    }
    if (menu_open_) paint_menu(g, bar_y, font);
}

void Displayable::paint_menu(Graphics& g, int bar_y, const Font& font) {
    int row_h = font.height() + MENU_ROW_PADDING;
    int top = bar_y - (static_cast<int>(menu_commands_.size()) * row_h + MENU_ROW_PADDING);
    g.set_argb_color(kMenuBg);
    g.fill_rect(0, top, screen_width, bar_y - top);
    for (std::size_t i = 0; i < menu_commands_.size(); ++i) {
        int y = top + MENU_ROW_PADDING / 2 + static_cast<int>(i) * row_h;
        g.set_argb_color(static_cast<int>(i) == menu_focus_ ? kMenuFocus : kMenuBg);
        g.fill_rect(0, y, screen_width, row_h);
        g.set_argb_color(kWhite);
        g.draw_string(fit_label(menu_commands_[i]->label(), font, screen_width - 8), 4, y + MENU_ROW_PADDING / 2,
                      Graphics::LEFT | Graphics::TOP);
    }
}

std::u16string Displayable::fit_label(std::u16string_view label, const Font& font, int max) {
    int width = 0;
    for (std::size_t i = 0; i < label.size(); ++i) {
        width += font.char_width(label[i]);
        if (width > max) return std::u16string(label.substr(0, i));
    }
    return std::u16string(label);
}

}  // namespace microemu::lcdui
