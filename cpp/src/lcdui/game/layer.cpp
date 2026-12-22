#include "lcdui/game/layer.hpp"

#include <stdexcept>

namespace microemu::lcdui::game {

Layer::Layer(int x, int y, int width, int height, bool visible) {
    set_size(width, height);
    set_position(x, y);
    set_visible(visible);
}

void Layer::set_size(int width, int height) {
    if (width < 1 || height < 1) throw std::invalid_argument("size must be at least 1x1");
    width_ = width;
    height_ = height;
}

}  // namespace microemu::lcdui::game
