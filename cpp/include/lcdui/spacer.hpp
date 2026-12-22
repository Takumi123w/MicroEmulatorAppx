// Port of uwp-template/Lcdui/Spacer.cs: javax.microedition.lcdui.Spacer.
#pragma once

#include "lcdui/graphics.hpp"
#include "lcdui/item.hpp"

namespace microemu::lcdui {

class Spacer final : public Item {
public:
    Spacer(int min_width, int min_height) : Item(u"") { set_minimum_size(min_width, min_height); }

    void set_minimum_size(int min_width, int min_height);

    Kind kind() const noexcept override { return Kind::Spacer; }
    int body_height(int) const override { return min_height_; }
    void paint_body(Graphics&, int, int, bool) override {}

protected:
    int minimum_width_impl() const override { return min_width_; }
    int minimum_height_impl() const override { return min_height_; }

private:
    int min_width_ = 0;
    int min_height_ = 0;
};

}  // namespace microemu::lcdui
