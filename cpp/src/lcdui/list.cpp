#include "lcdui/list.hpp"

#include <algorithm>
#include <cstdlib>
#include <stdexcept>

#include "lcdui/game_action.hpp"

namespace microemu::lcdui {

namespace {
constexpr std::uint32_t kBlue = 0xFF3399FFu;
constexpr std::uint32_t kWhite = 0xFFFFFFFFu;
constexpr std::uint32_t kBlack = 0xFF000000u;
}  // namespace

const Command& List::select_command() {
    static const Command cmd(u"", Command::SCREEN, 0);
    return cmd;
}

List::List(std::u16string title, int list_type) : Screen(std::move(title)), type_(list_type) {
    if (list_type != IMPLICIT && list_type != EXCLUSIVE && list_type != MULTIPLE) {
        throw std::invalid_argument("bad list type");
    }
}

List::List(std::u16string title, int list_type, const std::vector<std::u16string>& strings,
           const std::vector<Image*>& images)
    : List(std::move(title), list_type) {
    for (std::size_t i = 0; i < strings.size(); ++i) {
        append(strings[i], i < images.size() ? images[i] : nullptr);
    }
}

int List::append(std::u16string string_part, Image* image_part) {
    insert(static_cast<int>(elements_.size()), std::move(string_part), image_part);
    return static_cast<int>(elements_.size()) - 1;
}

void List::insert(int element_num, std::u16string string_part, Image* image_part) {
    if (element_num < 0 || element_num > static_cast<int>(elements_.size())) throw std::out_of_range("elementNum");
    Element e;
    e.text = std::move(string_part);
    e.image = image_part;
    elements_.insert(elements_.begin() + element_num, std::move(e));
    repaint();
}

void List::remove(int element_num) {
    check_index(element_num);
    elements_.erase(elements_.begin() + element_num);
    if (focus_ >= static_cast<int>(elements_.size())) focus_ = std::max(0, static_cast<int>(elements_.size()) - 1);
    repaint();
}

void List::delete_all() {
    elements_.clear();
    focus_ = 0;
    repaint();
}

void List::set(int element_num, std::u16string string_part, Image* image_part) {
    check_index(element_num);
    Element& e = elements_[static_cast<std::size_t>(element_num)];
    e.text = std::move(string_part);
    e.image = image_part;
    repaint();
}

const std::u16string& List::get_string(int element_num) const {
    check_index(element_num);
    return elements_[static_cast<std::size_t>(element_num)].text;
}

Image* List::get_image(int element_num) const {
    check_index(element_num);
    return elements_[static_cast<std::size_t>(element_num)].image;
}

const Font& List::get_font(int element_num) const {
    check_index(element_num);
    const Element& e = elements_[static_cast<std::size_t>(element_num)];
    return e.font != nullptr ? *e.font : Font::default_font();
}

void List::set_font(int element_num, const Font& font) {
    check_index(element_num);
    elements_[static_cast<std::size_t>(element_num)].font = &font;
    repaint();
}

void List::set_fit_policy(int fit_policy) {
    if (fit_policy < TEXT_WRAP_DEFAULT || fit_policy > TEXT_WRAP_OFF) throw std::invalid_argument("bad fit policy");
    fit_policy_ = fit_policy;
    repaint();
}

bool List::is_selected(int element_num) const {
    check_index(element_num);
    return elements_[static_cast<std::size_t>(element_num)].selected;
}

void List::set_selected_index(int element_num, bool selected) {
    check_index(element_num);
    if (selected && type_ != MULTIPLE) {
        for (Element& e : elements_) e.selected = false;
    }
    elements_[static_cast<std::size_t>(element_num)].selected = selected;
    repaint();
}

int List::selected_index() const {
    if (type_ == MULTIPLE) throw std::runtime_error("MULTIPLE lists have no single selection");
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        if (elements_[i].selected) return static_cast<int>(i);
    }
    return -1;
}

int List::get_selected_flags(std::vector<bool>& selected_return) const {
    if (selected_return.size() < elements_.size()) throw std::invalid_argument("array too short");
    int count = 0;
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        selected_return[i] = elements_[i].selected;
        if (selected_return[i]) ++count;
    }
    return count;
}

void List::set_selected_flags(const std::vector<bool>& selected) {
    if (selected.size() < elements_.size()) throw std::invalid_argument("array too short");
    for (std::size_t i = 0; i < elements_.size(); ++i) elements_[i].selected = selected[i];
    repaint();
}

void List::check_index(int index) const {
    if (index < 0 || index >= static_cast<int>(elements_.size())) throw std::out_of_range("elementNum");
}

int List::row_height(const Element& e) const {
    const Font& f = e.font != nullptr ? *e.font : Font::default_font();
    int img_h = e.image != nullptr ? e.image->height() : 0;
    return std::max(f.height(), img_h) + ROW_PADDING;
}

int List::content_height() const {
    int h = 0;
    for (const Element& e : elements_) h += row_height(e);
    return h;
}

void List::clamp_scroll() {
    int max = std::max(0, content_height() - height());
    scroll_ = std::max(0, std::min(max, scroll_));
}

void List::ensure_focus_visible() {
    if (elements_.empty() || focus_ < 0 || focus_ >= static_cast<int>(elements_.size())) return;
    int y = 0;
    for (int i = 0; i < focus_; ++i) y += row_height(elements_[static_cast<std::size_t>(i)]);
    int h = row_height(elements_[static_cast<std::size_t>(focus_)]);
    if (y < scroll_) scroll_ = y;
    else if (y + h > scroll_ + height()) scroll_ = y + h - height();
    clamp_scroll();
}

bool List::handle_key(int key_code) {
    int ga = GameAction::FromKeyCode(key_code);
    if (ga == GameAction::UP) {
        if (focus_ > 0) --focus_;
        ensure_focus_visible();
    } else if (ga == GameAction::DOWN) {
        if (focus_ < static_cast<int>(elements_.size()) - 1) ++focus_;
        ensure_focus_visible();
    } else if (ga == GameAction::FIRE) {
        if (elements_.empty()) return true;
        Element& e = elements_[static_cast<std::size_t>(focus_)];
        if (type_ == MULTIPLE) e.selected = !e.selected;
        else set_selected_index(focus_, true);
        if (type_ == IMPLICIT) dispatch_command(select_command());
    } else {
        return false;
    }
    repaint();
    return true;
}

void List::on_pointer_pressed(int x, int y) {
    (void)x;
    pointer_down_y_ = y;
    drag_start_scroll_ = scroll_;
    dragging_ = false;
}

void List::on_pointer_dragged(int x, int y) {
    (void)x;
    if (!dragging_ && std::abs(y - pointer_down_y_) > 4) dragging_ = true;
    if (dragging_) {
        scroll_ = drag_start_scroll_ - (y - pointer_down_y_);
        clamp_scroll();
        repaint();
    }
}

void List::on_pointer_released(int x, int y) {
    (void)x;
    if (dragging_) {
        dragging_ = false;
        return;
    }
    int content_y = y + scroll_;
    int top = 0;
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        int rh = row_height(elements_[i]);
        if (content_y >= top && content_y < top + rh) {
            focus_ = static_cast<int>(i);
            if (type_ == MULTIPLE) elements_[i].selected = !elements_[i].selected;
            else set_selected_index(static_cast<int>(i), true);
            if (type_ == IMPLICIT) dispatch_command(select_command());
            repaint();
            return;
        }
        top += rh;
    }
}

void List::paint(Graphics& g) {
    clamp_scroll();
    int y = -scroll_;
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        const Element& e = elements_[i];
        int rh = row_height(e);
        if (y + rh > 0 && y < height()) paint_row(g, e, static_cast<int>(i) == focus_, y, rh);
        y += rh;
    }
}

void List::paint_row(Graphics& g, const Element& e, bool focused, int y, int row_h) {
    g.set_argb_color(focused ? kBlue : kWhite);
    g.fill_rect(0, y, width(), row_h);
    g.set_argb_color(focused ? kWhite : kBlack);

    int x = 4;
    if (type_ != IMPLICIT) {
        std::u16string mark;
        if (type_ == MULTIPLE) mark = e.selected ? u"[x]" : u"[ ]";
        else mark = e.selected ? u"(*)" : u"( )";
        const Font& mark_font = Font::default_font();
        g.set_font(mark_font);
        g.draw_string(mark, x, y + ROW_PADDING / 2, Graphics::LEFT | Graphics::TOP);
        x += mark_font.string_width(mark) + 4;
    }
    if (e.image != nullptr) {
        g.draw_image(*e.image, x, y + ROW_PADDING / 2, Graphics::LEFT | Graphics::TOP);
        x += e.image->width() + 4;
    }
    const Font& font = e.font != nullptr ? *e.font : Font::default_font();
    g.set_font(font);
    int max_w = width() - x - 4;
    std::u16string text = fit_policy_ == TEXT_WRAP_ON ? e.text : fit_label(e.text, font, max_w);
    g.draw_string(text, x, y + ROW_PADDING / 2, Graphics::LEFT | Graphics::TOP);
}

}  // namespace microemu::lcdui
