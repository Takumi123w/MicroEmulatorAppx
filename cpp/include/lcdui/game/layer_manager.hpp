// Port of uwp-template/Lcdui/Game/LayerManager.cs: javax.microedition.lcdui.game.LayerManager, an
// ordered list of layers painted through a view window. Layer 0 is on top, as in MIDP.
#pragma once

#include <vector>

#include "lcdui/game/layer.hpp"
#include "lcdui/graphics.hpp"

namespace microemu::lcdui::game {

class LayerManager {
public:
    // Layers are not owned. The caller keeps each layer alive while it is in the manager.
    void append(Layer& layer);
    Layer& get_layer_at(int index) const;
    int size() const noexcept { return static_cast<int>(layers_.size()); }
    void insert(Layer& layer, int index);
    void remove(Layer& layer);
    void set_view_window(int x, int y, int width, int height);
    void paint(Graphics& g, int x, int y) const;

private:
    // Unbounded view, as MIDP's Integer.MAX_VALUE, kept small enough for clip arithmetic.
    static constexpr int UNBOUNDED = 1 << 29;

    std::vector<Layer*> layers_;
    int view_x_ = 0, view_y_ = 0, view_w_ = UNBOUNDED, view_h_ = UNBOUNDED;
};

}  // namespace microemu::lcdui::game
