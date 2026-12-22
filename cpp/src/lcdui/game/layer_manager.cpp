#include "lcdui/game/layer_manager.hpp"

#include <algorithm>
#include <stdexcept>

namespace microemu::lcdui::game {

void LayerManager::append(Layer& layer) { layers_.push_back(&layer); }

Layer& LayerManager::get_layer_at(int index) const {
    if (index < 0 || index >= static_cast<int>(layers_.size())) throw std::out_of_range("index");
    return *layers_[static_cast<std::size_t>(index)];
}

void LayerManager::insert(Layer& layer, int index) {
    if (index < 0 || index > static_cast<int>(layers_.size())) throw std::out_of_range("index");
    layers_.insert(layers_.begin() + index, &layer);
}

void LayerManager::remove(Layer& layer) {
    layers_.erase(std::remove(layers_.begin(), layers_.end(), &layer), layers_.end());
}

void LayerManager::set_view_window(int x, int y, int width, int height) {
    if (width < 0 || height < 0) throw std::invalid_argument("negative view size");
    view_x_ = x;
    view_y_ = y;
    view_w_ = width;
    view_h_ = height;
}

void LayerManager::paint(Graphics& g, int x, int y) const {
    int clip_x = g.clip_x(), clip_y = g.clip_y(), clip_w = g.clip_width(), clip_h = g.clip_height();
    g.translate(x - view_x_, y - view_y_);
    g.clip_rect(view_x_, view_y_, view_w_, view_h_);
    for (int i = static_cast<int>(layers_.size()) - 1; i >= 0; --i) {
        Layer* layer = layers_[static_cast<std::size_t>(i)];
        if (layer->is_visible()) layer->paint(g);
    }
    g.translate(-(x - view_x_), -(y - view_y_));
    g.set_clip(clip_x, clip_y, clip_w, clip_h);
}

}  // namespace microemu::lcdui::game
