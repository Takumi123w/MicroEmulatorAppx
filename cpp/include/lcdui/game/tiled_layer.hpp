// Port of uwp-template/Lcdui/Game/TiledLayer.cs: javax.microedition.lcdui.game.TiledLayer. Cell
// values: 0 is empty, n > 0 is static tile n (1-based, row-major in the tile set), and n < 0 is
// animated tile -n (see create_animated_tile).
#pragma once

#include <vector>

#include "lcdui/game/layer.hpp"
#include "lcdui/image.hpp"

namespace microemu::lcdui::game {

class TiledLayer : public Layer {
public:
    // The image is not owned and must outlive the layer.
    TiledLayer(int cols, int rows, const Image& img, int tile_width, int tile_height);

    int create_animated_tile(int static_tile_index);
    int get_animated_tile(int index) const;
    void set_animated_tile(int index, int static_tile_index);

    int get_cell(int col, int row) const;
    void set_cell(int col, int row, int index);
    void set_static_tile_set(const Image& image, int tile_width, int tile_height);
    void fill_cells(int col, int row, int num_cols, int num_rows, int index);

    int columns() const noexcept { return cols_; }
    int rows() const noexcept { return rows_; }
    int cell_width() const noexcept { return tile_width_; }
    int cell_height() const noexcept { return tile_height_; }

    // True when the cell at layer-relative pixel (px, py) is drawn with an opaque pixel.
    bool opaque_at(int px, int py) const;

    void paint(Graphics& g) override;

private:
    void check_cell(int col, int row) const;
    void check_index(int index) const;
    int static_tile_at(int col, int row) const;
    int cell(int col, int row) const { return tiles_[static_cast<std::size_t>(row) * cols_ + col]; }

    int rows_;
    int cols_;
    const Image* img_;
    int tile_width_;
    int tile_height_;
    int num_static_tiles_;
    std::vector<int> tiles_;
    std::vector<int> animated_tiles_;
};

}  // namespace microemu::lcdui::game
