// Port of uwp-template/Lcdui/ChoiceGroup.cs: javax.microedition.lcdui.ChoiceGroup, a set of
// choices in a Form. EXCLUSIVE shows radio marks, MULTIPLE check marks, POPUP shows the selected
// choice and opens on FIRE. UP and DOWN move between choices while focused; FIRE selects or toggles.
#pragma once

#include <string>
#include <vector>

#include "lcdui/image.hpp"
#include "lcdui/item.hpp"

namespace microemu::lcdui {

class ChoiceGroup : public Item {
public:
    static constexpr int EXCLUSIVE = 1;
    static constexpr int MULTIPLE = 2;
    static constexpr int IMPLICIT = 3;
    static constexpr int POPUP = 4;

    static constexpr int TEXT_WRAP_DEFAULT = 0;
    static constexpr int TEXT_WRAP_ON = 1;
    static constexpr int TEXT_WRAP_OFF = 2;

    // Throws std::invalid_argument for a choice type other than EXCLUSIVE, MULTIPLE or POPUP.
    ChoiceGroup(std::u16string label, int choice_type);
    ChoiceGroup(std::u16string label, int choice_type, const std::vector<std::u16string>& strings,
                const std::vector<Image*>& images);

    Kind kind() const noexcept override { return Kind::ChoiceGroup; }

    int choice_type() const noexcept { return type_; }
    int size() const noexcept { return static_cast<int>(elements_.size()); }

    int append(std::u16string string_part, Image* image_part);
    void insert(int element_num, std::u16string string_part, Image* image_part);
    void remove(int element_num);
    void delete_all();
    void set(int element_num, std::u16string string_part, Image* image_part);
    const std::u16string& get_string(int element_num) const;
    Image* get_image(int element_num) const;
    const Font& get_font(int element_num) const;
    void set_font(int element_num, const Font& font);

    int fit_policy() const noexcept { return fit_policy_; }
    void set_fit_policy(int fit_policy);

    bool is_selected(int element_num) const;
    void set_selected_index(int element_num, bool selected);
    // Throws std::runtime_error for MULTIPLE groups, which have no single selection.
    int selected_index() const;
    int get_selected_flags(std::vector<bool>& selected_return) const;
    void set_selected_flags(const std::vector<bool>& selected);

    bool interactive() const override { return true; }
    void set_focused(bool focused) override;
    void handle_tap(int local_x, int local_body_y, int width) override;
    bool handle_key(int key_code) override;

    int body_height(int width) const override;
    void paint_body(Graphics& g, int y, int width, bool focused) override;

private:
    struct Element {
        std::u16string text;
        Image* image = nullptr;
        const Font* font = nullptr;
        bool selected = false;
    };

    void check_index(int index) const;
    int row_height(const Element& e) const;
    int first_selected() const;
    void paint_row(Graphics& g, int y, int width, int row_h, const std::u16string& text, Image* image,
                   bool selected, bool popup, bool highlighted);

    static constexpr int ROW_PADDING = 4;

    std::vector<Element> elements_;
    int type_;
    int fit_policy_ = TEXT_WRAP_DEFAULT;
    int focus_ = 0;
    bool focused_ = false;
    bool popup_open_ = false;
};

}  // namespace microemu::lcdui
