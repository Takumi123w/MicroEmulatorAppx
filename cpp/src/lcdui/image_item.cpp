#include "lcdui/image_item.hpp"

#include <algorithm>
#include <stdexcept>

namespace microemu::lcdui {

namespace {
constexpr std::uint32_t kBlack = 0xFF000000u;
}  // namespace

ImageItem::ImageItem(std::u16string label, Image* img, int layout, std::u16string alt_text, int appearance_mode)
    : Item(std::move(label)), image_(img), alt_text_(std::move(alt_text)), has_alt_(false), appearance_(appearance_mode) {
    if (img == nullptr && alt_text_.empty()) throw std::invalid_argument("img");
    has_alt_ = !alt_text_.empty();
    set_layout(layout);
}

void ImageItem::set_alt_text(std::u16string text) {
    alt_text_ = std::move(text);
    has_alt_ = !alt_text_.empty();
    changed();
}

void ImageItem::set_image(Image* img) {
    if (img == nullptr && !has_alt_) throw std::invalid_argument("img");
    image_ = img;
    changed();
}

int ImageItem::body_height(int width) const {
    (void)width;
    if (image_ != nullptr) return image_->height();
    return alt_text_.empty() ? 0 : Font::default_font().height();
}

void ImageItem::paint_body(Graphics& g, int y, int width, bool focused) {
    (void)focused;
    if (image_ != nullptr) {
        g.draw_image(*image_, align_x(width, image_->width()), y, Graphics::LEFT | Graphics::TOP);
        return;
    }
    if (alt_text_.empty()) return;
    const Font& f = Font::default_font();
    g.set_font(f);
    g.set_argb_color(kBlack);
    g.draw_string(fit_label_text(alt_text_, f, width), align_x(width, f.string_width(alt_text_)), y,
                  Graphics::LEFT | Graphics::TOP);
}

ImageStringItem::ImageStringItem(std::u16string text, Image* image) : Item(u""), image_(image), text_(std::move(text)) {}

int ImageStringItem::body_height(int width) const {
    (void)width;
    return std::max(Font::default_font().height(), image_ != nullptr ? image_->height() : 0);
}

void ImageStringItem::paint_body(Graphics& g, int y, int width, bool focused) {
    (void)focused;
    int x = 0;
    if (image_ != nullptr) {
        g.draw_image(*image_, 0, y, Graphics::LEFT | Graphics::TOP);
        x = image_width();
    }
    const Font& f = Font::default_font();
    g.set_font(f);
    g.set_argb_color(kBlack);
    g.draw_string(fit_label_text(text_, f, width - x), x, y, Graphics::LEFT | Graphics::TOP);
}

}  // namespace microemu::lcdui
