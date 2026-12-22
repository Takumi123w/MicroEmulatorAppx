#include "jar/inflate.hpp"

#include <algorithm>
#include <array>
#include <stdexcept>

namespace microemu::jar {
namespace {

constexpr int kMaxBits = 15;
constexpr std::size_t kMaxReserve = 16u * 1024u * 1024u;

constexpr std::array<std::uint16_t, 29> kLenBase = {3,  4,  5,  6,  7,  8,  9,  10, 11,  13,
                                                    15, 17, 19, 23, 27, 31, 35, 43, 51,  59,
                                                    67, 83, 99, 115, 131, 163, 195, 227, 258};
constexpr std::array<std::uint8_t, 29> kLenExtra = {0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2,
                                                    2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0};
constexpr std::array<std::uint16_t, 30> kDistBase = {1,    2,    3,    4,    5,    7,     9,     13,
                                                     17,   25,   33,   49,   65,   97,    129,   193,
                                                     257,  385,  513,  769,  1025, 1537,  2049,  3073,
                                                     4097, 6145, 8193, 12289, 16385, 24577};
constexpr std::array<std::uint8_t, 30> kDistExtra = {0, 0, 0, 0, 1, 1, 2, 2,  3,  3,  4,  4,  5,  5,  6,
                                                     6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13};
constexpr std::array<std::uint8_t, 19> kCodeOrder = {16, 17, 18, 0, 8,  7, 9,  6, 10, 5,
                                                     11, 4,  12, 3, 13, 2, 14, 1, 15};

class BitReader {
public:
    BitReader(const std::uint8_t* data, std::size_t size) : data_(data), size_(size) {}

    unsigned bits(int need) {
        std::uint32_t val = bitbuf_;
        while (bitcnt_ < need) {
            if (pos_ >= size_) throw std::runtime_error("inflate: unexpected end of data");
            val |= static_cast<std::uint32_t>(data_[pos_++]) << bitcnt_;
            bitcnt_ += 8;
        }
        bitbuf_ = val >> need;
        bitcnt_ -= need;
        return val & ((1u << need) - 1u);
    }

    // Discards bits up to the next byte boundary (stored blocks start byte-aligned).
    void align_to_byte() {
        bitbuf_ = 0;
        bitcnt_ = 0;
    }

    std::uint8_t byte() {
        if (pos_ >= size_) throw std::runtime_error("inflate: unexpected end of data");
        return data_[pos_++];
    }

private:
    const std::uint8_t* data_;
    std::size_t size_;
    std::size_t pos_ = 0;
    std::uint32_t bitbuf_ = 0;
    int bitcnt_ = 0;
};

struct Huffman {
    std::array<std::uint16_t, kMaxBits + 1> count{};
    std::vector<std::uint16_t> symbol;
};

// Canonical Huffman table construction. Returns 0 when complete, >0 when incomplete,
// and <0 when over-subscribed.
int build(Huffman& h, const std::uint16_t* length, int n) {
    h.count.fill(0);
    for (int s = 0; s < n; ++s) h.count[length[s]]++;
    if (h.count[0] == n) {
        h.symbol.clear();
        return 0;
    }
    int left = 1;
    for (int len = 1; len <= kMaxBits; ++len) {
        left <<= 1;
        left -= h.count[len];
        if (left < 0) return left;
    }
    std::array<std::uint16_t, kMaxBits + 2> offs{};
    for (int len = 1; len < kMaxBits; ++len) offs[len + 1] = static_cast<std::uint16_t>(offs[len] + h.count[len]);
    h.symbol.assign(static_cast<std::size_t>(n), 0);
    for (int s = 0; s < n; ++s) {
        if (length[s] != 0) h.symbol[offs[length[s]]++] = static_cast<std::uint16_t>(s);
    }
    return left;
}

int decode(BitReader& br, const Huffman& h) {
    int code = 0, first = 0, index = 0;
    for (int len = 1; len <= kMaxBits; ++len) {
        code |= static_cast<int>(br.bits(1));
        const int count = h.count[len];
        if (code - count < first) {
            const int idx = index + (code - first);
            if (idx < 0 || static_cast<std::size_t>(idx) >= h.symbol.size())
                throw std::runtime_error("inflate: invalid Huffman code");
            return h.symbol[static_cast<std::size_t>(idx)];
        }
        index += count;
        first += count;
        first <<= 1;
        code <<= 1;
    }
    throw std::runtime_error("inflate: invalid Huffman code");
}

void decode_codes(BitReader& br, std::vector<std::uint8_t>& out, const Huffman& lencode, const Huffman& distcode) {
    for (;;) {
        int sym = decode(br, lencode);
        if (sym < 256) {
            out.push_back(static_cast<std::uint8_t>(sym));
        } else if (sym == 256) {
            return;
        } else {
            sym -= 257;
            if (sym >= 29) throw std::runtime_error("inflate: invalid length symbol");
            const std::size_t len = kLenBase[sym] + br.bits(kLenExtra[sym]);
            const int dsym = decode(br, distcode);
            if (dsym >= 30) throw std::runtime_error("inflate: invalid distance symbol");
            const std::size_t dist = kDistBase[dsym] + br.bits(kDistExtra[dsym]);
            if (dist > out.size()) throw std::runtime_error("inflate: distance too far back");
            const std::size_t from = out.size() - dist;
            for (std::size_t i = 0; i < len; ++i) {
                const std::uint8_t b = out[from + i];  // copy first: push_back may reallocate
                out.push_back(b);
            }
        }
    }
}

void stored_block(BitReader& br, std::vector<std::uint8_t>& out) {
    br.align_to_byte();
    const unsigned lo = br.byte();
    const unsigned hi = br.byte();
    const unsigned len = lo | (hi << 8);
    const unsigned nlo = br.byte();
    const unsigned nhi = br.byte();
    const unsigned nlen = nlo | (nhi << 8);
    if ((len ^ 0xFFFFu) != nlen) throw std::runtime_error("inflate: stored block length mismatch");
    for (unsigned i = 0; i < len; ++i) out.push_back(br.byte());
}

void fixed_block(BitReader& br, std::vector<std::uint8_t>& out) {
    std::array<std::uint16_t, 288> lengths{};
    for (int s = 0; s < 288; ++s) lengths[s] = s < 144 ? 8 : s < 256 ? 9 : s < 280 ? 7 : 8;
    Huffman lencode;
    build(lencode, lengths.data(), 288);
    std::array<std::uint16_t, 30> dist_lengths{};
    dist_lengths.fill(5);
    Huffman distcode;
    build(distcode, dist_lengths.data(), 30);
    decode_codes(br, out, lencode, distcode);
}

void dynamic_block(BitReader& br, std::vector<std::uint8_t>& out) {
    const int nlen = static_cast<int>(br.bits(5)) + 257;
    const int ndist = static_cast<int>(br.bits(5)) + 1;
    const int ncode = static_cast<int>(br.bits(4)) + 4;
    if (nlen > 286 || ndist > 30) throw std::runtime_error("inflate: too many length or distance codes");

    std::array<std::uint16_t, 320> lengths{};
    for (int i = 0; i < ncode; ++i) lengths[kCodeOrder[i]] = static_cast<std::uint16_t>(br.bits(3));
    Huffman lencode;
    if (build(lencode, lengths.data(), 19) != 0) throw std::runtime_error("inflate: invalid code lengths");

    lengths.fill(0);
    const int total = nlen + ndist;
    int index = 0;
    while (index < total) {
        const int sym = decode(br, lencode);
        if (sym < 16) {
            lengths[index++] = static_cast<std::uint16_t>(sym);
            continue;
        }
        std::uint16_t len = 0;
        int rep;
        if (sym == 16) {
            if (index == 0) throw std::runtime_error("inflate: repeat with no previous length");
            len = lengths[index - 1];
            rep = 3 + static_cast<int>(br.bits(2));
        } else if (sym == 17) {
            rep = 3 + static_cast<int>(br.bits(3));
        } else {
            rep = 11 + static_cast<int>(br.bits(7));
        }
        if (index + rep > total) throw std::runtime_error("inflate: too many code lengths");
        while (rep-- > 0) lengths[index++] = len;
    }
    if (lengths[256] == 0) throw std::runtime_error("inflate: missing end-of-block code");

    Huffman lc, dc;
    int err = build(lc, lengths.data(), nlen);
    if (err < 0 || (err > 0 && nlen != lc.count[0] + lc.count[1]))
        throw std::runtime_error("inflate: invalid literal/length code");
    err = build(dc, lengths.data() + nlen, ndist);
    if (err < 0 || (err > 0 && ndist != dc.count[0] + dc.count[1]))
        throw std::runtime_error("inflate: invalid distance code");
    decode_codes(br, out, lc, dc);
}

}  // namespace

std::vector<std::uint8_t> inflate_raw(const std::uint8_t* data, std::size_t size, std::size_t expected_size) {
    BitReader br(data, size);
    std::vector<std::uint8_t> out;
    out.reserve(std::min(expected_size, kMaxReserve));
    bool last = false;
    while (!last) {
        last = br.bits(1) != 0;
        switch (br.bits(2)) {
            case 0: stored_block(br, out); break;
            case 1: fixed_block(br, out); break;
            case 2: dynamic_block(br, out); break;
            default: throw std::runtime_error("inflate: invalid block type");
        }
    }
    return out;
}

}  // namespace microemu::jar
