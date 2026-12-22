// Port of uwp-template/Lcdui/Form.cs: javax.microedition.lcdui.Form, a scrollable screen of Items.
// Items are laid out top to bottom, or two to a row with LAYOUT_2. UP and DOWN move the focus
// between interactive items and scroll when no item takes the key. FIRE on a focused item fires
// its default command.
#pragma once

#include <memory>
#include <vector>

#include "lcdui/screen.hpp"

namespace microemu::lcdui {

class Form : public Screen {
public:
    explicit Form(std::u16string title);
    Form(std::u16string title, const std::vector<Item*>& items);

    int size() const noexcept { return static_cast<int>(items_.size()); }

    // Appends an item and returns its index. The Form does not own items.
    int append(Item& item);
    int append(std::unique_ptr<Item> item);
    int append(std::u16string str);

    void insert(int item_num, Item& item);
    void remove(int item_num);
    void delete_all();
    Item& get(int item_num) const;
    void set(int item_num, Item& item);

    void set_item_state_listener(ItemStateListener* listener) noexcept { item_state_listener_ = listener; }

    void notify_item_state_changed(Item& item);

    bool handle_key(int key_code) override;
    void on_tick(long long ms) override;
    void on_pointer_pressed(int x, int y) override;
    void on_pointer_dragged(int x, int y) override;
    void on_pointer_released(int x, int y) override;
    void paint(Graphics& g) override;

    std::vector<const Command*> soft_key_commands() const override;
    void dispatch_command(const Command& c) override;

    void show_notify() override;

private:
    struct Placed {
        Item* item;
        int x, y, w, h;
    };

    void adopt(Item& item);
    static void release(Item& item);
    void focus_first_interactive();
    void set_focus_index(int index);
    std::vector<Placed> layout() const;
    int content_height(const std::vector<Placed>& placed) const;
    void ensure_focus_visible(const std::vector<Placed>& placed);
    void clamp_scroll(const std::vector<Placed>& placed);
    Item* focused_item() const;
    void dispatch_item_command(Item& item, const Command& c);

    std::vector<Item*> items_;
    // Items created by append(string) are owned here; caller-supplied items are not.
    std::vector<std::unique_ptr<Item>> owned_;
    int scroll_ = 0;
    int focus_ = -1;
    ItemStateListener* item_state_listener_ = nullptr;
    int pointer_down_x_ = 0;
    int pointer_down_y_ = 0;
    int drag_start_scroll_ = 0;
    bool dragging_ = false;
    Item* pointer_item_ = nullptr;
    int pointer_item_x_ = 0;
    int pointer_item_y_ = 0;
    int pointer_item_w_ = 0;
};

}  // namespace microemu::lcdui
