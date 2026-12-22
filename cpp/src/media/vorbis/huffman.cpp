#include "media/vorbis/huffman.hpp"

#include <algorithm>

namespace microemu::media::vorbis {
namespace {
constexpr int kMaxTableBits = 10;
constexpr int kUnused = 99999;
}  // namespace

HuffmanTable build_prefixed_linked_list(const std::vector<int>& values, const std::vector<int>& length_list,
                                        const std::vector<int>& code_list) {
    HuffmanTable t;
    const std::size_t n = length_list.size();
    t.nodes.resize(n);

    int max_len = 0;
    for (std::size_t i = 0; i < n; ++i) {
        HuffmanListNode& node = t.nodes[i];
        node.value = values[i];
        node.length = length_list[i] <= 0 ? kUnused : length_list[i];
        node.bits = code_list[i];
        // C# evaluates (1 << len) - 1 with the shift count masked to 5 bits.
        node.mask = static_cast<int>((1u << (length_list[i] & 31)) - 1u);
        if (length_list[i] > 0 && max_len < length_list[i]) max_len = length_list[i];
    }

    // Sort by length, then by code (the C# comparator; equal pairs cannot occur in a valid codebook).
    std::sort(t.nodes.begin(), t.nodes.end(), [](const HuffmanListNode& a, const HuffmanListNode& b) {
        const int len = a.length - b.length;
        if (len == 0) return a.bits < b.bits;
        return len < 0;
    });

    t.table_bits = max_len > kMaxTableBits ? kMaxTableBits : max_len;
    t.prefix.assign(static_cast<std::size_t>(1) << t.table_bits, -1);

    for (std::size_t i = 0; i < n && t.nodes[i].length < kUnused; ++i) {
        if (t.first_overflow < 0) {
            const int item_bits = t.nodes[i].length;
            if (item_bits > t.table_bits) {
                t.first_overflow = static_cast<int>(i);
            } else {
                const int max_val = 1 << (t.table_bits - item_bits);
                for (int j = 0; j < max_val; ++j) {
                    const int idx = (j << item_bits) | t.nodes[i].bits;
                    if (idx >= static_cast<int>(t.prefix.size())) t.prefix.resize(static_cast<std::size_t>(idx) + 1, -1);
                    t.prefix[static_cast<std::size_t>(idx)] = static_cast<int>(i);
                }
            }
        } else {
            t.nodes[i - 1].next = static_cast<int>(i);
        }
    }

    t.prefix.resize(static_cast<std::size_t>(1) << t.table_bits, -1);
    return t;
}

}  // namespace microemu::media::vorbis
