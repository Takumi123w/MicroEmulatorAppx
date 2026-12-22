#include "lcdui/choice_group.hpp"

#include <algorithm>
#include <stdexcept>

#include "lcdui/game_action.hpp"

namespace microemu::lcdui {

namespace {
constexpr std::uint32_t kBlack = 0xFF000000u;
constexpr std::uint32_t kHighlight = 0xFFCCE5FFu;
}  // namespace

ChoiceGroup::ChoiceGroup(std::u16string label, int choice_type) : Item(std::move(label)), type_(choice_type) {
    if (choice_type != EXCLUSIVE && choice_type != MULTIPLE && choice_type != POPUP) {
        throw std::invalid_argument("bad choice type");
    }
}

ChoiceGroup::ChoiceGroup(std::u16string label, int choice_type, const std::vector<std::u16string>& strings,
                         const std::vector<Image*>& images)
    : ChoiceGroup(std::move(label), choice_type) {
    for (std::size_t i = 0; i < strings.size(); ++i) {
        append(strings[i], i < images.size() ? images[i] : nullptr);
    }
}

int ChoiceGroup::append(std::u16string string_part, Image* image_part) {
    insert(static_cast<int>(elements_.size()), std::move(string_part), image_part);
    return static_cast<int>(elements_.size()) - 1;
}

void ChoiceGroup::insert(int element_num, std::u16string string_part, Image* image_part) {
    if (element_num < 0 || element_num > static_cast<int>(elements_.size())) {
        throw std::out_of_range("elementNum");
    }
    Element e;
    e.text = std::move(string_part);
    e.image = image_part;
    elements_.insert(elements_.begin() + element_num, std::move(e));
    changed();
}

void ChoiceGroup::remove(int element_num) {
    check_index(element_num);
    elements_.erase(elements_.begin() + element_num);
    if (focus_ >= static_cast<int>(elements_.size())) {
        focus_ = std::max(0, static_cast<int>(elements_.size()) - 1);
    }
    changed();
}

void ChoiceGroup::delete_all() {
    elements_.clear();
    focus_ = 0;
    changed();
}

void ChoiceGroup::set(int element_num, std::u16string string_part, Image* image_part) {
    check_index(element_num);
    elements_[static_cast<std::size_t>(element_num)].text = std::move(string_part);
    elements_[static_cast<std::size_t>(element_num)].image = image_part;
    changed();
}

const std::u16string& ChoiceGroup::get_string(int element_num) const {
    check_index(element_num);
    return elements_[static_cast<std::size_t>(element_num)].text;
}

Image* ChoiceGroup::get_image(int element_num) const {
    check_index(element_num);
    return elements_[static_cast<std::size_t>(element_num)].image;
}

const Font& ChoiceGroup::get_font(int element_num) const {
    check_index(element_num);
    const Element& e = elements_[static_cast<std::size_t>(element_num)];
    return e.font != nullptr ? *e.font : Font::default_font();
}

void ChoiceGroup::set_font(int element_num, const Font& font) {
    check_index(element_num);
    elements_[static_cast<std::size_t>(element_num)].font = &font;
    changed();
}

void ChoiceGroup::set_fit_policy(int fit_policy) {
    if (fit_policy < TEXT_WRAP_DEFAULT || fit_policy > TEXT_WRAP_OFF) throw std::invalid_argument("bad fit policy");
    fit_policy_ = fit_policy;
    changed();
}

bool ChoiceGroup::is_selected(int element_num) const {
    check_index(element_num);
    return elements_[static_cast<std::size_t>(element_num)].selected;
}

void ChoiceGroup::set_selected_index(int element_num, bool selected) {
    check_index(element_num);
    if (selected && type_ != MULTIPLE) {
        for (Element& e : elements_) e.selected = false;
    }
    elements_[static_cast<std::size_t>(element_num)].selected = selected;
    changed();
}

int ChoiceGroup::selected_index() const {
    if (type_ == MULTIPLE) throw std::runtime_error("MULTIPLE groups have no single selection");
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        if (elements_[i].selected) return static_cast<int>(i);
    }
    return -1;
}

int ChoiceGroup::get_selected_flags(std::vector<bool>& selected_return) const {
    if (selected_return.size() < elements_.size()) throw std::invalid_argument("array too short");
    int count = 0;
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        selected_return[i] = elements_[i].selected;
        if (selected_return[i]) ++count;
    }
    return count;
}

void ChoiceGroup::set_selected_flags(const std::vector<bool>& selected) {
    if (selected.size() < elements_.size()) throw std::invalid_argument("array too short");
    for (std::size_t i = 0; i < elements_.size(); ++i) elements_[i].selected = selected[i];
    changed();
}

void ChoiceGroup::check_index(int index) const {
    if (index < 0 || index >= static_cast<int>(elements_.size())) throw std::out_of_range("elementNum");
}

int ChoiceGroup::row_height(const Element& e) const {
    const Font& f = e.font != nullptr ? *e.font : Font::default_font();
    return std::max(f.height(), e.image != nullptr ? e.image->height() : 0) + ROW_PADDING;
}

int ChoiceGroup::first_selected() const {
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        if (elements_[i].selected) return static_cast<int>(i);
    }
    return -1;
}

void ChoiceGroup::set_focused(bool focused) {
    focused_ = focused;
    if (!focused) popup_open_ = false;
}

void ChoiceGroup::handle_tap(int local_x, int local_body_y, int width) {
    (void)local_x;
    (void)width;
    if (elements_.empty()) return;
    if (type_ == POPUP && !popup_open_) {
        popup_open_ = true;
        changed();
        return;
    }
    int row_top = 0;
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        int rh = row_height(elements_[i]);
        if (local_body_y >= row_top && local_body_y < row_top + rh) {
            focus_ = static_cast<int>(i);
            if (type_ == MULTIPLE) elements_[i].selected = !elements_[i].selected;
            else set_selected_index(static_cast<int>(i), true);
            if (type_ == POPUP) popup_open_ = false;
            notify_state_changed();
            changed();
            return;
        }
        row_top += rh;
    }
}

bool ChoiceGroup::handle_key(int key_code) {
    int ga = GameAction::FromKeyCode(key_code);
    if (elements_.empty()) return false;
    if (type_ == POPUP && !popup_open_) {
        if (ga == GameAction::FIRE) {
            popup_open_ = true;
            changed();
            return true;
        }
        return false;
    }
    if (ga == GameAction::UP) {
        if (focus_ == 0) return false;
        --focus_;
    } else if (ga == GameAction::DOWN) {
        if (focus_ >= static_cast<int>(elements_.size()) - 1) return false;
        ++focus_;
    } else if (ga == GameAction::FIRE) {
        Element& e = elements_[static_cast<std::size_t>(focus_)];
        if (type_ == MULTIPLE) e.selected = !e.selected;
        else set_selected_index(focus_, true);
        if (type_ == POPUP) popup_open_ = false;
        notify_state_changed();
        return true;
    } else {
        return false;
    }
    changed();
    return true;
}

int ChoiceGroup::body_height(int width) const {
    (void)width;
    if (type_ == POPUP && !popup_open_) {
        int sel = first_selected();
        Element empty;
        return sel < 0 ? row_height(empty) : row_height(elements_[static_cast<std::size_t>(sel)]);
    }
    int h = 0;
    for (const Element& e : elements_) h += row_height(e);
    return h;
}

void ChoiceGroup::paint_body(Graphics& g, int y, int width, bool focused) {
    if (type_ == POPUP && !popup_open_) {
        int sel = first_selected();
        std::u16string text = sel < 0 ? u"" : elements_[static_cast<std::size_t>(sel)].text;
        Element empty;
        paint_row(g, y, width, row_height(empty), text, nullptr, false, true, focused);
        return;
    }
    int row = y;
    for (std::size_t i = 0; i < elements_.size(); ++i) {
        const Element& e = elements_[i];
        int rh = row_height(e);
        paint_row(g, row, width, rh, e.text, e.image, e.selected, false,
                  focused && static_cast<int>(i) == focus_);
        row += rh;
    }
}

void ChoiceGroup::paint_row(Graphics& g, int y, int width, int row_h, const std::u16string& text, Image* image,
                            bool selected, bool popup, bool highlighted) {
    if (highlighted) {
        g.set_argb_color(kHighlight);
        g.fill_rect(0, y, width, row_h);
    }
    g.set_argb_color(kBlack);
    int x = 2;
    if (!popup && type_ != IMPLICIT) {
        std::u16string mark;
        if (type_ == MULTIPLE) mark = selected ? u"[x]" : u"[ ]";
        else mark = selected ? u"(*)" : u"( )";
        g.set_font(Font::default_font());
        g.draw_string(mark, x, y + ROW_PADDING / 2, Graphics::LEFT | Graphics::TOP);
        x += Font::default_font().string_width(mark) + 4;
    }
    if (image != nullptr) {
        g.draw_image(*image, x, y + ROW_PADDING / 2, Graphics::LEFT | Graphics::TOP);
        x += image->width() + 4;
    }
    const Font& font = Font::default_font();
    g.set_font(font);
    std::u16string shown = popup ? text + u" v" : text;
    g.draw_string(fit_label_text(shown, font, width - x - 2), x, y + ROW_PADDING / 2, Graphics::LEFT | Graphics::TOP);
}

}  // namespace microemu::lcdui
