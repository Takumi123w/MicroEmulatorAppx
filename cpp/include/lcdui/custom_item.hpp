// Port of uwp-template/Lcdui/CustomItem.cs: javax.microedition.lcdui.CustomItem. A subclass draws
// its content and handles its input; the Form forwards pointer events through dispatch_pointer_*.
#pragma once

#include <array>

#include "lcdui/item.hpp"

namespace microemu::lcdui {

class CustomItem : public Item {
public:
    explicit CustomItem(std::u16string label) : Item(std::move(label)) {}

    Kind kind() const noexcept override { return Kind::Custom; }

    bool interactive() const override { return true; }

    bool handle_key(int key_code) override {
        key_pressed(key_code);
        return true;
    }

    void dispatch_pointer_pressed(int x, int y) override { pointer_pressed(x, y); }
    void dispatch_pointer_dragged(int x, int y) override { pointer_dragged(x, y); }
    void dispatch_pointer_released(int x, int y) override { pointer_released(x, y); }

    int body_height(int width) const override;
    void paint_body(Graphics& g, int y, int width, bool focused) override;

    // Hooks for subclasses.
    virtual int min_content_width() const = 0;
    virtual int min_content_height() const = 0;
    virtual int pref_content_width(int height) const = 0;
    virtual int pref_content_height(int width) const = 0;
    virtual void paint(Graphics& g, int w, int h) = 0;
    virtual void size_changed(int w, int h) { (void)w; (void)h; }
    // Returns false when the traversal is not handled. vis_rect holds x, y, w, h of the visible rect.
    virtual bool traverse(int dir, int viewport_width, int viewport_height, std::array<int, 4>& vis_rect) {
        (void)dir; (void)viewport_width; (void)viewport_height; (void)vis_rect;
        return false;
    }
    virtual void hide_notify() {}
    virtual void show_notify() {}
    virtual void key_pressed(int key_code) { (void)key_code; }
    virtual void key_released(int key_code) { (void)key_code; }
    virtual void pointer_pressed(int x, int y) { (void)x; (void)y; }
    virtual void pointer_released(int x, int y) { (void)x; (void)y; }
    virtual void pointer_dragged(int x, int y) { (void)x; (void)y; }

protected:
    void repaint_item(int x, int y, int w, int h) {
        (void)x; (void)y; (void)w; (void)h;
        changed();
    }
    void invalidate_size() { changed(); }

    int minimum_width_impl() const override { return min_content_width(); }
    int minimum_height_impl() const override { return min_content_height(); }
};

}  // namespace microemu::lcdui
