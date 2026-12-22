#include "lcdui/game/sprite.hpp"

#include <algorithm>
#include <stdexcept>

namespace microemu::lcdui::game {

namespace {

bool swaps(int transform) {
    return transform == Sprite::TRANS_MIRROR_ROT270 || transform == Sprite::TRANS_ROT90 ||
           transform == Sprite::TRANS_ROT270 || transform == Sprite::TRANS_MIRROR_ROT90;
}

bool mask_mask_overlap(int ax0, int ay0, int aw, int ah, const std::vector<bool>& a,
                       int bx0, int by0, int bw, int bh, const std::vector<bool>& b) {
    int x0 = std::max(ax0, bx0), x1 = std::min(ax0 + aw, bx0 + bw);
    int y0 = std::max(ay0, by0), y1 = std::min(ay0 + ah, by0 + bh);
    for (int y = y0; y < y1; ++y) {
        int ai = (y - ay0) * aw, bi = (y - by0) * bw;
        for (int x = x0; x < x1; ++x) {
            if (a[static_cast<std::size_t>(ai + (x - ax0))] && b[static_cast<std::size_t>(bi + (x - bx0))]) return true;
        }
    }
    return false;
}

bool mask_image_overlap(int ax0, int ay0, int aw, int ah, const std::vector<bool>& a,
                        const Image& image, int ix, int iy) {
    int x0 = std::max(ax0, ix), x1 = std::min(ax0 + aw, ix + image.width());
    int y0 = std::max(ay0, iy), y1 = std::min(ay0 + ah, iy + image.height());
    int stride = image.width();
    const auto& pixels = image.pixels();
    for (int y = y0; y < y1; ++y) {
        int ai = (y - ay0) * aw, bi = (y - iy) * stride;
        for (int x = x0; x < x1; ++x) {
            if (a[static_cast<std::size_t>(ai + (x - ax0))] && (pixels[static_cast<std::size_t>(bi + (x - ix))] >> 24) != 0) {
                return true;
            }
        }
    }
    return false;
}

bool mask_layer_overlap(int ax0, int ay0, int aw, int ah, const std::vector<bool>& a,
                        const TiledLayer& layer, int lx, int ly) {
    int x0 = std::max(ax0, lx), x1 = std::min(ax0 + aw, lx + layer.columns() * layer.cell_width());
    int y0 = std::max(ay0, ly), y1 = std::min(ay0 + ah, ly + layer.rows() * layer.cell_height());
    for (int y = y0; y < y1; ++y) {
        int ai = (y - ay0) * aw;
        for (int x = x0; x < x1; ++x) {
            if (a[static_cast<std::size_t>(ai + (x - ax0))] && layer.opaque_at(x - lx, y - ly)) return true;
        }
    }
    return false;
}

}  // namespace

Sprite::Sprite(const Image& img) : Sprite(img, img.width(), img.height()) {}

Sprite::Sprite(const Image& img, int frame_width, int frame_height)
    : Layer(0, 0, frame_width, frame_height, true), img_(&img) {
    if (img.width() % frame_width != 0 || img.height() % frame_height != 0) {
        throw std::invalid_argument("image is not a whole number of frames");
    }
    cols_ = img.width() / frame_width;
    rows_ = img.height() / frame_height;
    coll_width_ = frame_width;
    coll_height_ = frame_height;
}

Sprite::Sprite(const Sprite& other)
    : Layer(other.x(), other.y(), other.width(), other.height(), other.is_visible()),
      frame_(other.frame_), sequence_(other.sequence_), ref_x_(other.ref_x_), ref_y_(other.ref_y_),
      cols_(other.cols_), rows_(other.rows_), transform_(other.transform_), img_(other.img_),
      coll_x_(other.coll_x_), coll_y_(other.coll_y_), coll_width_(other.coll_width_),
      coll_height_(other.coll_height_) {}

void Sprite::map_point(int transform, int x, int y, int w, int h, int& ox, int& oy) {
    switch (transform) {
        case TRANS_MIRROR_ROT180: ox = w - x; oy = h - y; break;
        case TRANS_MIRROR: ox = w - x; oy = y; break;
        case TRANS_ROT180: ox = x; oy = h - y; break;
        case TRANS_MIRROR_ROT270: ox = h - y; oy = x; break;
        case TRANS_ROT90: ox = h - y; oy = w - x; break;
        case TRANS_ROT270: ox = y; oy = x; break;
        case TRANS_MIRROR_ROT90: ox = y; oy = w - x; break;
        default: ox = x; oy = y; break;
    }
}

// Rectangle collision: the collision rectangle, transformed and moved with the sprite.
void Sprite::bounds(int& x0, int& y0, int& x1, int& y1) const {
    int w = width(), h = height();
    int ax = 0, ay = 0, bx = 0, by = 0;
    map_point(transform_, coll_x_, coll_y_, w, h, ax, ay);
    map_point(transform_, coll_x_ + coll_width_, coll_y_ + coll_height_, w, h, bx, by);
    x0 = x() + std::min(ax, bx);
    x1 = x() + std::max(ax, bx);
    y0 = y() + std::min(ay, by);
    y1 = y() + std::max(ay, by);
}

// Pixel mask of the current frame after the transform: true where the pixel is opaque.
const std::vector<bool>& Sprite::mask(int& mw, int& mh) {
    int f = current_frame();
    if (mask_valid_ && mask_frame_ == f && mask_transform_ == transform_ && mask_image_ == img_) {
        mw = mask_w_;
        mh = mask_h_;
        return mask_;
    }
    int w = width(), h = height();
    int fx = w * (f % cols_), fy = h * (f / cols_);
    mw = swaps(transform_) ? h : w;
    mh = swaps(transform_) ? w : h;
    std::vector<bool> built(static_cast<std::size_t>(mw) * mh, false);
    const auto& pixels = img_->pixels();
    for (int sy = 0; sy < h; ++sy) {
        for (int sx = 0; sx < w; ++sx) {
            if ((pixels[static_cast<std::size_t>(fy + sy) * img_->width() + fx + sx] >> 24) == 0) continue;
            int ox = 0, oy = 0;
            map_point(transform_, sx, sy, w - 1, h - 1, ox, oy);
            built[static_cast<std::size_t>(oy) * mw + ox] = true;
        }
    }
    mask_ = std::move(built);
    mask_valid_ = true;
    mask_frame_ = f;
    mask_transform_ = transform_;
    mask_image_ = img_;
    mask_w_ = mw;
    mask_h_ = mh;
    return mask_;
}

bool Sprite::collides_with(const Image& image, int ix, int iy, bool pixel_level) {
    if (!is_visible()) return false;
    if (!pixel_level) {
        int x0, y0, x1, y1;
        bounds(x0, y0, x1, y1);
        return x0 < ix + image.width() && ix < x1 && y0 < iy + image.height() && iy < y1;
    }
    int mw = 0, mh = 0;
    const std::vector<bool>& m = mask(mw, mh);
    return mask_image_overlap(x(), y(), mw, mh, m, image, ix, iy);
}

bool Sprite::collides_with(const TiledLayer& layer, bool pixel_level) {
    if (!is_visible() || !layer.is_visible()) return false;
    int lx = layer.x(), ly = layer.y();
    int lw = layer.columns() * layer.cell_width();
    int lh = layer.rows() * layer.cell_height();
    if (!pixel_level) {
        int x0, y0, x1, y1;
        bounds(x0, y0, x1, y1);
        if (!(x0 < lx + lw && lx < x1 && y0 < ly + lh && ly < y1)) return false;
        int c0 = std::max(0, (std::max(x0, lx) - lx) / layer.cell_width());
        int c1 = std::min(layer.columns() - 1, (std::min(x1, lx + lw) - 1 - lx) / layer.cell_width());
        int r0 = std::max(0, (std::max(y0, ly) - ly) / layer.cell_height());
        int r1 = std::min(layer.rows() - 1, (std::min(y1, ly + lh) - 1 - ly) / layer.cell_height());
        for (int r = r0; r <= r1; ++r) {
            for (int c = c0; c <= c1; ++c) {
                if (layer.get_cell(c, r) != 0) return true;
            }
        }
        return false;
    }
    int mw = 0, mh = 0;
    const std::vector<bool>& m = mask(mw, mh);
    return mask_layer_overlap(x(), y(), mw, mh, m, layer, lx, ly);
}

bool Sprite::collides_with(Sprite& other, bool pixel_level) {
    if (!other.is_visible() || !is_visible()) return false;
    int ax0, ay0, ax1, ay1, bx0, by0, bx1, by1;
    bounds(ax0, ay0, ax1, ay1);
    other.bounds(bx0, by0, bx1, by1);
    if (!(ax0 < bx1 && bx0 < ax1 && ay0 < by1 && by0 < ay1)) return false;
    if (!pixel_level) return true;
    int mw = 0, mh = 0, nw = 0, nh = 0;
    const std::vector<bool>& m = mask(mw, mh);
    // Copy the other mask first: building it may not invalidate ours, but keep the reads explicit.
    std::vector<bool> om = other.mask(nw, nh);
    return mask_mask_overlap(x(), y(), mw, mh, m, other.x(), other.y(), nw, nh, om);
}

void Sprite::define_reference_pixel(int x, int y) {
    ref_x_ = x;
    ref_y_ = y;
}

void Sprite::set_ref_pixel_position(int x, int y) {
    int cx = 0, cy = 0;
    map_point(transform_, ref_x_, ref_y_, width(), height(), cx, cy);
    set_position(x - cx, y - cy);
}

void Sprite::define_collision_rectangle(int x, int y, int w, int h) {
    if (w < 0 || h < 0) throw std::invalid_argument("negative size");
    coll_x_ = x;
    coll_y_ = y;
    coll_width_ = w;
    coll_height_ = h;
}

void Sprite::set_frame_sequence(const std::vector<int>* sequence) {
    if (sequence == nullptr) {
        sequence_ = nullptr;
        invalidate_mask();
        return;
    }
    if (sequence->empty()) throw std::invalid_argument("empty sequence");
    int max = rows_ * cols_ - 1;
    for (int v : *sequence) {
        if (v > max || v < 0) throw std::out_of_range("frame index outside the sheet");
    }
    sequence_ = sequence;
    frame_ = 0;
    invalidate_mask();
}

int Sprite::frame_sequence_length() const {
    return sequence_ == nullptr ? rows_ * cols_ : static_cast<int>(sequence_->size());
}

void Sprite::set_frame(int frame) {
    if (frame < 0 || frame >= frame_sequence_length()) throw std::out_of_range("frame");
    frame_ = frame;
    invalidate_mask();
}

void Sprite::next_frame() {
    frame_ = frame_ == frame_sequence_length() - 1 ? 0 : frame_ + 1;
    invalidate_mask();
}

void Sprite::prev_frame() {
    frame_ = frame_ == 0 ? frame_sequence_length() - 1 : frame_ - 1;
    invalidate_mask();
}

void Sprite::set_image(const Image& img, int frame_width, int frame_height) {
    if (img.width() % frame_width != 0 || img.height() % frame_height != 0) {
        throw std::invalid_argument("image is not a whole number of frames");
    }
    int old_w = width(), old_h = height();
    int old_frames = rows_ * cols_;
    set_size(frame_width, frame_height);
    img_ = &img;
    invalidate_mask();
    cols_ = img.width() / frame_width;
    rows_ = img.height() / frame_height;
    if (rows_ * cols_ < old_frames) {
        sequence_ = nullptr;
        frame_ = 0;
    }
    if (frame_width != old_w || frame_height != old_h) {
        define_collision_rectangle(0, 0, frame_width, frame_height);
        // Keep the reference pixel where it was on screen.
        int ox = 0, oy = 0, nx = 0, ny = 0;
        map_point(transform_, ref_x_, ref_y_, old_w, old_h, ox, oy);
        map_point(transform_, ref_x_, ref_y_, frame_width, frame_height, nx, ny);
        move(ox - nx, oy - ny);
    }
}

void Sprite::paint(Graphics& g) {
    if (!is_visible()) return;
    int f = current_frame();
    int w = width(), h = height();

    // Cull sprites entirely outside the clip before touching the pixel blitter.
    bool swapped = swaps(transform_);
    int dw = swapped ? h : w;
    int dh = swapped ? w : h;
    int sx = x() + g.translate_x();
    int sy = y() + g.translate_y();
    if (sx + dw <= g.raw_clip_x() || sx >= g.raw_clip_x() + g.raw_clip_width() ||
        sy + dh <= g.raw_clip_y() || sy >= g.raw_clip_y() + g.raw_clip_height()) {
        return;
    }

    int fx = w * (f % cols_), fy = h * (f / cols_);
    g.draw_region(*img_, fx, fy, w, h, transform_, x(), y(), Graphics::TOP | Graphics::LEFT);
}

void Sprite::set_transform(int transform) {
    if (transform_ == transform) return;
    int old_x = 0, old_y = 0, new_x = 0, new_y = 0;
    map_point(transform_, ref_x_, ref_y_, width(), height(), old_x, old_y);
    map_point(transform, ref_x_, ref_y_, width(), height(), new_x, new_y);
    move(old_x - new_x, old_y - new_y);
    transform_ = transform;
    invalidate_mask();
}

}  // namespace microemu::lcdui::game
