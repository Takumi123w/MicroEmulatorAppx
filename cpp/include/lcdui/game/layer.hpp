// Port of uwp-template/Lcdui/Game/Layer.cs: javax.microedition.lcdui.game.Layer, a rectangle that
// can be painted and moved.
#pragma once

#include "lcdui/graphics.hpp"

namespace microemu::lcdui::game {

class Layer {
public:
    virtual ~Layer() = default;

    // Throws std::invalid_argument when width or height is below 1.
    void set_size(int width, int height);
    int width() const noexcept { return width_; }
    int height() const noexcept { return height_; }
    int x() const noexcept { return x_; }
    int y() const noexcept { return y_; }
    bool is_visible() const noexcept { return visible_; }

    void move(int dx, int dy) noexcept {
        x_ += dx;
        y_ += dy;
    }
    void set_position(int x, int y) noexcept {
        x_ = x;
        y_ = y;
    }
    void set_visible(bool visible) noexcept { visible_ = visible; }

    virtual void paint(Graphics& g) = 0;

protected:
    Layer(int x, int y, int width, int height, bool visible);

private:
    int width_ = 1;
    int height_ = 1;
    int x_ = 0;
    int y_ = 0;
    bool visible_ = true;
};

}  // namespace microemu::lcdui::game
