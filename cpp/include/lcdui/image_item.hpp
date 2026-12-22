// Port of uwp-template/Lcdui/ImageItem.cs: javax.microedition.lcdui.ImageItem. Shows an image, or
// its alt text when the image is missing. ImageStringItem is the row shape used by ChoiceGroup.
#pragma once

#include "lcdui/image.hpp"
#include "lcdui/item.hpp"

namespace microemu::lcdui {

class ImageItem : public Item {
public:
    static constexpr int PLAIN = StringItem::PLAIN;
    static constexpr int HYPERLINK = StringItem::HYPERLINK;
    static constexpr int BUTTON = StringItem::BUTTON;

    // Throws std::invalid_argument when both img and alt_text are missing.
    ImageItem(std::u16string label, Image* img, int layout, std::u16string alt_text, int appearance_mode = PLAIN);

    const std::u16string& alt_text() const noexcept { return alt_text_; }
    void set_alt_text(std::u16string text);
    bool has_alt_text() const noexcept { return has_alt_; }
    int appearance_mode() const noexcept { return appearance_; }
    Image* image() const noexcept { return image_; }
    void set_image(Image* img);

    int body_height(int width) const override;
    void paint_body(Graphics& g, int y, int width, bool focused) override;

private:
    Image* image_;
    std::u16string alt_text_;
    bool has_alt_;
    int appearance_;
};

// Image beside a line of text (the element shape used by ChoiceGroup rows).
class ImageStringItem : public Item {
public:
    ImageStringItem(std::u16string text, Image* image);

    int image_width() const { return image_ != nullptr ? image_->width() + 4 : 0; }

    int body_height(int width) const override;
    void paint_body(Graphics& g, int y, int width, bool focused) override;

private:
    Image* image_;
    std::u16string text_;
};

}  // namespace microemu::lcdui
