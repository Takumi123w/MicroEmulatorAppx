// Port of uwp-template/Lcdui/Item.cs: javax.microedition.lcdui.Item and StringItem.
// A Form lays items out top to bottom, or two to a row with LAYOUT_2. Each item has an optional
// bold label, then its body. Subclasses override the body hooks; Form dispatches through Kind so
// it does not depend on the concrete item types.
#pragma once

#include <cstdint>
#include <string>
#include <vector>

#include "lcdui/command.hpp"
#include "lcdui/font.hpp"
#include "lcdui/graphics.hpp"

namespace microemu::lcdui {

class Form;
class Displayable;

class Item {
public:
    // Concrete item category, used by Form for the few types it treats specially.
    enum class Kind { Other, Custom, Gauge, TextField, ChoiceGroup, DateField, Spacer };

    static constexpr int LAYOUT_DEFAULT = 0x0000;
    static constexpr int LAYOUT_LEFT = 0x0001;
    static constexpr int LAYOUT_RIGHT = 0x0002;
    static constexpr int LAYOUT_CENTER = 0x0003;
    static constexpr int LAYOUT_TOP = 0x0010;
    static constexpr int LAYOUT_BOTTOM = 0x0020;
    static constexpr int LAYOUT_VCENTER = 0x0030;
    static constexpr int LAYOUT_NEWLINE_BEFORE = 0x0100;
    static constexpr int LAYOUT_NEWLINE_AFTER = 0x0200;
    static constexpr int LAYOUT_SHRINK = 0x0400;
    static constexpr int LAYOUT_EXPAND = 0x0800;
    static constexpr int LAYOUT_VSHRINK = 0x1000;
    static constexpr int LAYOUT_VEXPAND = 0x2000;
    static constexpr int LAYOUT_2 = 0x4000;

    static constexpr int SPACING = 4;

    explicit Item(std::u16string label) : label_(std::move(label)) {}
    virtual ~Item() = default;

    Item(const Item&) = delete;
    Item& operator=(const Item&) = delete;

    virtual Kind kind() const noexcept { return Kind::Other; }

    const std::u16string& label() const noexcept { return label_; }
    void set_label(std::u16string label);

    int layout() const noexcept { return layout_; }
    void set_layout(int layout);

    void set_preferred_size(int width, int height);
    int preferred_width() const noexcept { return pref_w_; }
    int preferred_height() const noexcept { return pref_h_; }
    int minimum_width() const;
    int minimum_height() const;

    void add_command(const Command& cmd);
    void remove_command(const Command& cmd);
    void set_default_command(const Command& cmd);
    void set_item_command_listener(ItemCommandListener* l) noexcept { command_listener_ = l; }

    // Commands are held by pointer; the caller must keep each Command alive while it is added.
    const std::vector<const Command*>& commands() const noexcept { return commands_; }
    const Command* default_command() const noexcept { return default_command_; }
    ItemCommandListener* command_listener() const noexcept { return command_listener_; }

    // Called after a user action changes the item (MIDP notifyStateChanged).
    void notify_state_changed();

    // Whether the item takes key input when it has the focus.
    virtual bool interactive() const { return false; }
    // Text-input items report whether they are editable, so Form can show the text editor.
    virtual bool is_editable() const { return false; }

    virtual void set_focused(bool focused) { (void)focused; }
    // Handles a key while focused. Returns true when the item used the key.
    virtual bool handle_key(int key_code) { (void)key_code; return false; }
    // Handles a tap inside the item's body (coordinates relative to body top-left).
    virtual void handle_tap(int local_x, int local_body_y, int width) { (void)local_x; (void)local_body_y; (void)width; }
    // Called from Display::tick with the milliseconds since the last tick.
    virtual void on_tick(long long ms) { (void)ms; }

    // Pointer dispatch for Custom items (the Form forwards pointer events to them directly).
    virtual void dispatch_pointer_pressed(int x, int y) { (void)x; (void)y; }
    virtual void dispatch_pointer_dragged(int x, int y) { (void)x; (void)y; }
    virtual void dispatch_pointer_released(int x, int y) { (void)x; (void)y; }

    int label_height() const;
    virtual int body_height(int width) const = 0;
    // Draws the body with its top at y, in an area of the given width.
    virtual void paint_body(Graphics& g, int y, int width, bool focused) = 0;

    // Height of the whole item (label plus body) at the given width.
    int measure_height(int width) const { return label_height() + body_height(width) + SPACING; }

    // Draws the label and the body. Returns the height used, including the spacing below.
    int paint_at(Graphics& g, int y, int width, bool focused);

    // Horizontal offset of a body of body_width inside width, from the LAYOUT_* alignment.
    int align_x(int width, int body_width) const;

    static const Font& label_font();
    static std::u16string fit_label_text(const std::u16string& label, const Font& font, int max);

    // Owner and host are set by the Form/Alert that holds the item.
    Form* owner() const noexcept { return owner_; }
    void set_owner(Form* owner) noexcept { owner_ = owner; }
    Displayable* host() const noexcept { return host_; }
    void set_host(Displayable* host) noexcept { host_ = host; }

protected:
    virtual int minimum_width_impl() const { return 0; }
    virtual int minimum_height_impl() const { return 0; }
    void changed();

private:
    std::u16string label_;
    int layout_ = 0;
    int pref_w_ = -1;
    int pref_h_ = -1;
    const Command* default_command_ = nullptr;
    ItemCommandListener* command_listener_ = nullptr;
    std::vector<const Command*> commands_;
    Form* owner_ = nullptr;
    Displayable* host_ = nullptr;
};

class StringItem : public Item {
public:
    static constexpr int PLAIN = 0;
    static constexpr int HYPERLINK = 1;
    static constexpr int BUTTON = 2;

    StringItem(std::u16string label, std::u16string text, int appearance_mode = PLAIN);

    int appearance_mode() const noexcept { return appearance_; }
    const Font& font() const noexcept { return font_ ? *font_ : Font::default_font(); }
    void set_font(const Font& font);
    const std::u16string& text() const noexcept { return text_; }
    void set_text(std::u16string text);

    int body_height(int width) const override;
    void paint_body(Graphics& g, int y, int width, bool focused) override;

private:
    std::u16string text_;
    int appearance_;
    const Font* font_ = nullptr;
};

}  // namespace microemu::lcdui
