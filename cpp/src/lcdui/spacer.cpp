#include "lcdui/spacer.hpp"

#include <stdexcept>

namespace microemu::lcdui {

void Spacer::set_minimum_size(int min_width, int min_height) {
    if (min_width < 0 || min_height < 0) throw std::invalid_argument("negative size");
    min_width_ = min_width;
    min_height_ = min_height;
    changed();
}

}  // namespace microemu::lcdui
