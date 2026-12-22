#include "lcdui/game/tiled_layer.hpp"

#include <algorithm>
#include <stdexcept>

namespace microemu::lcdui::game {

namespace {

int floor_div(int a, int b) {
    int q = a / b;
    int r = a % b;
    if (r != 0 && r < 0) --q;
    return q;
}

int ceil_div(int a, int b) {
    int q = a / b;
    int r = a % b;
    if (r != 0 && r > 0) ++q;
    return q;
}

}  // namespace

TiledLayer::TiledLayer(int cols, int rows, const Image& img, int tile_width, int tile_height)
    : Layer(0, 0, cols * tile_width, rows * tile_height, true), rows_(rows), cols_(cols), img_(&img),
      tile_width_(tile_width), tile_height_(tile_height), num_static_tiles_(0) {
    if (cols <= 0 || rows <= 0 || tile_height <= 0 || tile_width <= 0) throw std::invalid_argument("bad size");
    if (img.width() % tile_width != 0 || img.height() % tile_height != 0) {
        throw std::invalid_argument("image is not a whole number of tiles");
    }
    num_static_tiles_ = (img.width() / tile_width) * (img.height() / tile_height);
    tiles_.assign(static_cast<std::size_t>(rows) * cols, 0);
}

int TiledLayer::create_animated_tile(int static_tile_index) {
    if (static_tile_index < 0 || static_tile_index > num_static_tiles_) throw std::out_of_range("staticTileIndex");
    animated_tiles_.push_back(static_tile_index);
    return -static_cast<int>(animated_tiles_.size());
}

int TiledLayer::get_animated_tile(int index) const {
    int i = -index - 1;
    if (i < 0 || i >= static_cast<int>(animated_tiles_.size())) throw std::out_of_range("index");
    return animated_tiles_[static_cast<std::size_t>(i)];
}

void TiledLayer::set_animated_tile(int index, int static_tile_index) {
    int i = -index - 1;
    if (i < 0 || i >= static_cast<int>(animated_tiles_.size())) throw std::out_of_range("index");
    if (static_tile_index < 0 || static_tile_index > num_static_tiles_) throw std::out_of_range("staticTileIndex");
    animated_tiles_[static_cast<std::size_t>(i)] = static_tile_index;
}

int TiledLayer::get_cell(int col, int row) const {
    check_cell(col, row);
    return cell(col, row);
}

void TiledLayer::set_cell(int col, int row, int index) {
    check_cell(col, row);
    check_index(index);
    tiles_[static_cast<std::size_t>(row) * cols_ + col] = index;
}

void TiledLayer::set_static_tile_set(const Image& image, int tile_width, int tile_height) {
    if (tile_height <= 0 || tile_width <= 0) throw std::invalid_argument("bad tile size");
    if (image.width() % tile_width != 0 || image.height() % tile_height != 0) {
        throw std::invalid_argument("image is not a whole number of tiles");
    }
    int new_num_static = (image.width() / tile_width) * (image.height() / tile_height);
    set_size(cols_ * tile_width, rows_ * tile_height);
    img_ = &image;
    tile_width_ = tile_width;
    tile_height_ = tile_height;
    if (new_num_static >= num_static_tiles_) {
        num_static_tiles_ = new_num_static;
        return;
    }
    // Fewer tiles: animated tiles refer to indexes that no longer exist, so they are dropped and
    // every cell is cleared, as in MIDP.
    num_static_tiles_ = new_num_static;
    animated_tiles_.clear();
    fill_cells(0, 0, cols_, rows_, 0);
}

void TiledLayer::fill_cells(int col, int row, int num_cols, int num_rows, int index) {
    if (num_cols < 0 || num_rows < 0) throw std::invalid_argument("negative size");
    if (row < 0 || col < 0 || col + num_cols > cols_ || row + num_rows > rows_) {
        throw std::out_of_range("cells outside the layer");
    }
    check_index(index);
    for (int r = row; r < row + num_rows; ++r) {
        for (int c = col; c < col + num_cols; ++c) {
            tiles_[static_cast<std::size_t>(r) * cols_ + c] = index;
        }
    }
}

void TiledLayer::check_cell(int col, int row) const {
    if (col < 0 || col >= cols_ || row < 0 || row >= rows_) throw std::out_of_range("cell outside the layer");
}

void TiledLayer::check_index(int index) const {
    if (-index - 1 >= static_cast<int>(animated_tiles_.size()) || index > num_static_tiles_) {
        throw std::out_of_range("tile index");
    }
}

int TiledLayer::static_tile_at(int col, int row) const {
    int tile = cell(col, row);
    if (tile < 0) tile = get_animated_tile(tile);
    return tile;
}

bool TiledLayer::opaque_at(int px, int py) const {
    if (px < 0 || py < 0 || px >= cols_ * tile_width_ || py >= rows_ * tile_height_) return false;
    int tile = static_tile_at(px / tile_width_, py / tile_height_);
    if (tile == 0) return false;
    int img_cols = img_->width() / tile_width_;
    int sx = tile_width_ * ((tile - 1) % img_cols) + px % tile_width_;
    int sy = tile_height_ * ((tile - 1) / img_cols) + py % tile_height_;
    return (img_->pixels()[static_cast<std::size_t>(sy) * img_->width() + sx] >> 24) != 0;
}

void TiledLayer::paint(Graphics& g) {
    if (!is_visible()) return;
    int x = this->x();
    int y = this->y();
    int t_w = tile_width_;
    int t_h = tile_height_;
    int clip_x = g.clip_x(), clip_y = g.clip_y(), clip_w = g.clip_width(), clip_h = g.clip_height();
    int c0 = std::max(0, floor_div(clip_x - x, t_w));
    int c1 = std::min(cols_, ceil_div(clip_x + clip_w - x, t_w));
    int r0 = std::max(0, floor_div(clip_y - y, t_h));
    int r1 = std::min(rows_, ceil_div(clip_y + clip_h - y, t_h));
    int img_cols = img_->width() / t_w;
    for (int r = r0; r < r1; ++r) {
        int dy = y + r * t_h;
        for (int c = c0; c < c1; ++c) {
            int tile = static_tile_at(c, r);
            if (tile == 0) continue;
            --tile;
            int x_src = t_w * (tile % img_cols);
            int y_src = (tile / img_cols) * t_h;
            g.draw_region(*img_, x_src, y_src, t_w, t_h, 0, x + c * t_w, dy, Graphics::LEFT | Graphics::TOP);
        }
    }
}

}  // namespace microemu::lcdui::game
