// Port of uwp-template/Lcdui/List.cs: javax.microedition.lcdui.List, a choice screen. UP and DOWN
// move the focus. FIRE toggles a MULTIPLE item or selects an EXCLUSIVE item; on an IMPLICIT list it
// selects and fires SELECT_COMMAND to the CommandListener.
#pragma once

#include <vector>

#include "lcdui/command.hpp"
#include "lcdui/image.hpp"
#include "lcdui/screen.hpp"

namespace microemu::lcdui {

class List : public Screen {
public:
    static constexpr int IMPLICIT = 3;
    static constexpr int EXCLUSIVE = 1;
    static constexpr int MULTIPLE = 2;

    static constexpr int TEXT_WRAP_DEFAULT = 0;
    static constexpr int TEXT_WRAP_ON = 1;
    static constexpr int TEXT_WRAP_OFF = 2;

    // Command fired on an IMPLICIT list when an item is selected.
    static const Command& select_command();

    // Throws std::invalid_argument for a list type other than IMPLICIT, EXCLUSIVE or MULTIPLE.
    List(std::u16string title, int list_type);
    List(std::u16string title, int list_type, const std::vector<std::u16string>& strings,
         const std::vector<Image*>& images);

    int list_type() const noexcept { return type_; }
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
    // Throws std::runtime_error for MULTIPLE lists, which have no single selection.
    int selected_index() const;
    int get_selected_flags(std::vector<bool>& selected_return) const;
    void set_selected_flags(const std::vector<bool>& selected);

    bool handle_key(int key_code) override;
    void on_pointer_pressed(int x, int y) override;
    void on_pointer_dragged(int x, int y) override;
    void on_pointer_released(int x, int y) override;
    void paint(Graphics& g) override;

private:
    struct Element {
        std::u16string text;
        Image* image = nullptr;
        const Font* font = nullptr;
        bool selected = false;
    };

    static constexpr int ROW_PADDING = 4;

    void check_index(int index) const;
    int row_height(const Element& e) const;
    int content_height() const;
    void clamp_scroll();
    void ensure_focus_visible();
    void paint_row(Graphics& g, const Element& e, bool focused, int y, int row_h);

    std::vector<Element> elements_;
    int type_;
    int focus_ = 0;
    int scroll_ = 0;
    int pointer_down_y_ = 0;
    int drag_start_scroll_ = 0;
    bool dragging_ = false;
    int fit_policy_ = TEXT_WRAP_DEFAULT;
};

}  // namespace microemu::lcdui
