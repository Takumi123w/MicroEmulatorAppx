// Port of uwp-template/Lcdui/Game/Sprite.cs: javax.microedition.lcdui.game.Sprite, an animated
// frame from a sheet image, with a transform, a reference pixel, a collision rectangle, and
// rectangle or pixel collision tests.
#pragma once

#include <cstdint>
#include <vector>

#include "lcdui/game/layer.hpp"
#include "lcdui/game/tiled_layer.hpp"
#include "lcdui/image.hpp"

namespace microemu::lcdui::game {

class Sprite : public Layer {
public:
    static constexpr int TRANS_NONE = 0;
    static constexpr int TRANS_ROT90 = 5;
    static constexpr int TRANS_ROT180 = 3;
    static constexpr int TRANS_ROT270 = 6;
    static constexpr int TRANS_MIRROR = 2;
    static constexpr int TRANS_MIRROR_ROT90 = 7;
    static constexpr int TRANS_MIRROR_ROT180 = 1;
    static constexpr int TRANS_MIRROR_ROT270 = 4;

    // The image is not owned and must outlive the sprite.
    explicit Sprite(const Image& img);
    Sprite(const Image& img, int frame_width, int frame_height);
    Sprite(const Sprite& other);

    // Maps a point of the untransformed frame of size w x h into the transformed frame.
    static void map_point(int transform, int x, int y, int w, int h, int& ox, int& oy);

    bool collides_with(const Image& image, int ix, int iy, bool pixel_level);
    bool collides_with(const TiledLayer& layer, bool pixel_level);
    bool collides_with(Sprite& other, bool pixel_level);

    void define_reference_pixel(int x, int y);
    int ref_pixel_x() const { return x() + ref_x_; }
    int ref_pixel_y() const { return y() + ref_y_; }
    int transform() const noexcept { return transform_; }
    void set_ref_pixel_position(int x, int y);

    void define_collision_rectangle(int x, int y, int width, int height);

    void set_frame_sequence(const std::vector<int>* sequence);
    int frame() const noexcept { return frame_; }
    int frame_sequence_length() const;
    void set_frame(int frame);
    void next_frame();
    void prev_frame();

    void set_image(const Image& img, int frame_width, int frame_height);

    void paint(Graphics& g) override;

    int raw_frame_count() const noexcept { return cols_ * rows_; }
    void set_transform(int transform);

private:
    int current_frame() const { return sequence_ == nullptr ? frame_ : (*sequence_)[static_cast<std::size_t>(frame_)]; }
    void bounds(int& x0, int& y0, int& x1, int& y1) const;
    const std::vector<bool>& mask(int& mw, int& mh);
    void invalidate_mask() noexcept { mask_valid_ = false; }

    int frame_ = 0;
    const std::vector<int>* sequence_ = nullptr;
    int ref_x_ = 0;
    int ref_y_ = 0;
    int cols_ = 1;
    int rows_ = 1;
    int transform_ = TRANS_NONE;
    const Image* img_;
    int coll_x_ = 0;
    int coll_y_ = 0;
    int coll_width_ = 0;
    int coll_height_ = 0;

    // Cached opacity mask for pixel-level collisions, valid until the frame, transform or image changes.
    std::vector<bool> mask_;
    bool mask_valid_ = false;
    int mask_frame_ = -1;
    int mask_transform_ = -1;
    const Image* mask_image_ = nullptr;
    int mask_w_ = 0;
    int mask_h_ = 0;
};

}  // namespace microemu::lcdui::game
