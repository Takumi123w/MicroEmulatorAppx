// Prefix-table builder for Vorbis Huffman codebooks. Port of uwp-template/Media/Vorbis/Huffman.cs.
//
// The C# version links nodes with object references. Here the nodes live in one vector and
// `next` holds an index (-1 for none), and an empty prefix slot is -1.
#pragma once

#include <cstdint>
#include <vector>

namespace microemu::media::vorbis {

struct HuffmanListNode {
    int value = 0;
    int length = 0;  // 99999 marks an unused entry (length <= 0 in the input)
    int bits = 0;
    int mask = 0;
    int next = -1;
};

struct HuffmanTable {
    std::vector<HuffmanListNode> nodes;  // sorted by (length, bits)
    std::vector<int> prefix;             // 2^table_bits entries, each an index into nodes or -1
    int table_bits = 0;
    int first_overflow = -1;             // first node whose code is longer than table_bits, or -1
};

// Builds the prefix table for the given value, length and code lists.
HuffmanTable build_prefixed_linked_list(const std::vector<int>& values, const std::vector<int>& length_list,
                                        const std::vector<int>& code_list);

}  // namespace microemu::media::vorbis
