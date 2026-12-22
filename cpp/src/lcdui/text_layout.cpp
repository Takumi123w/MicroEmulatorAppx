#include "lcdui/text_layout.hpp"

#include <algorithm>

namespace microemu::lcdui {

std::vector<std::u16string> wrap_text(std::u16string_view text, const Font& font, int width) {
    std::vector<std::u16string> lines;
    if (text.empty()) return lines;

    std::u16string cleaned;
    cleaned.reserve(text.size());
    for (char16_t c : text) {
        if (c != u'\r') cleaned.push_back(c);
    }

    std::size_t pos = 0;
    while (true) {
        std::size_t nl = cleaned.find(u'\n', pos);
        std::u16string_view paragraph = std::u16string_view(cleaned).substr(
            pos, (nl == std::u16string::npos ? cleaned.size() : nl) - pos);

        if (paragraph.empty()) {
            lines.emplace_back();
        } else {
            std::size_t start = 0;
            std::ptrdiff_t last_space = -1;
            int w = 0;
            for (std::size_t i = 0; i < paragraph.size(); ++i) {
                char16_t c = paragraph[i];
                int cw = font.char_width(c);
                if (w + cw > width && i > start) {
                    std::size_t cut = (last_space > static_cast<std::ptrdiff_t>(start))
                                          ? static_cast<std::size_t>(last_space)
                                          : i;
                    std::u16string line(paragraph.substr(start, cut - start));
                    while (!line.empty() && line.back() == u' ') line.pop_back();
                    lines.push_back(std::move(line));
                    bool broke_at_space = (cut == static_cast<std::size_t>(last_space));
                    start = broke_at_space ? cut + 1 : cut;
                    last_space = -1;
                    w = 0;
                    // Rescan the rest of the line from its new start.
                    i = start - 1;
                    continue;
                }
                if (c == u' ') last_space = static_cast<std::ptrdiff_t>(i);
                w += cw;
            }
            lines.emplace_back(paragraph.substr(start));
        }

        if (nl == std::u16string::npos) break;
        pos = nl + 1;
    }
    return lines;
}

}  // namespace microemu::lcdui
