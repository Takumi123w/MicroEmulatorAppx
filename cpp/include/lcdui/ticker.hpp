// Port of uwp-template/Lcdui/Ticker.cs: javax.microedition.lcdui.Ticker, a line of text that
// scrolls across the top of a screen. The display moves it when the host ticks.
#pragma once

#include <stdexcept>
#include <string>

#include "lcdui/font.hpp"

namespace microemu::lcdui {

class Ticker {
public:
    static constexpr int GAP = 32;  // blank space between repeats of the text, in pixels

    explicit Ticker(std::u16string text) { set_string(std::move(text)); }

    const std::u16string& get_string() const noexcept { return text_; }

    void set_string(std::u16string text) {
        text_ = std::move(text);
        offset_ = 0;
    }

    // Distance between two copies of the text, in pixels. Always positive.
    int period() const { return Font::default_font().string_width(text_) + GAP; }

    int offset() const noexcept { return offset_; }

    void advance(int pixels) {
        int p = period();
        offset_ = (offset_ + pixels) % p;
    }

private:
    std::u16string text_;
    int offset_ = 0;
};

}  // namespace microemu::lcdui
