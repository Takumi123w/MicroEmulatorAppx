// Port of uwp-template/Lcdui/Png.cs. Structure, branch order and error reasons follow the C#
// code. Differences are listed in the header comment and in the commit message.
#include "lcdui/png.hpp"

#include <algorithm>
#include <array>
#include <cstddef>
#include <cstdlib>
#include <limits>
#include <optional>
#include <stdexcept>
#include <string>
#include <utility>

namespace microemu::lcdui {

namespace {

using Bytes = std::vector<std::uint8_t>;
using ByteSpan = std::span<const std::uint8_t>;

constexpr std::uint8_t kSignature[8] = {137, 80, 78, 71, 13, 10, 26, 10};
constexpr std::int64_t kMaxInt = std::numeric_limits<std::int32_t>::max();

[[noreturn]] void fail(const std::string& reason) { throw std::runtime_error(reason); }

// Chunk tags as big-endian FourCC values.
constexpr std::uint32_t fourcc(char a, char b, char c, char d) {
    return (std::uint32_t(std::uint8_t(a)) << 24) | (std::uint32_t(std::uint8_t(b)) << 16) |
           (std::uint32_t(std::uint8_t(c)) << 8) | std::uint32_t(std::uint8_t(d));
}
constexpr std::uint32_t kIHDR = fourcc('I', 'H', 'D', 'R');
constexpr std::uint32_t kPLTE = fourcc('P', 'L', 'T', 'E');
constexpr std::uint32_t kTRNS = fourcc('t', 'R', 'N', 'S');
constexpr std::uint32_t kIDAT = fourcc('I', 'D', 'A', 'T');
constexpr std::uint32_t kIEND = fourcc('I', 'E', 'N', 'D');

// Bounds-checked reads. The C# code relies on array bounds checks for these; here an
// out-of-range index throws instead of reading past the buffer.
std::uint8_t byte_at(ByteSpan data, std::uint64_t index) {
    if (index >= data.size()) fail("short PNG data");
    return data[static_cast<std::size_t>(index)];
}

std::uint32_t read_u32(ByteSpan data, std::uint64_t i) {
    return (std::uint32_t(byte_at(data, i)) << 24) | (std::uint32_t(byte_at(data, i + 1)) << 16) |
           (std::uint32_t(byte_at(data, i + 2)) << 8) | std::uint32_t(byte_at(data, i + 3));
}

// Png.ReadU2: big-endian 16-bit value, 0..65535.
int read_u2(ByteSpan data, std::uint64_t i) {
    return (int(byte_at(data, i)) << 8) | int(byte_at(data, i + 1));
}

Bytes copy_range(ByteSpan data, std::uint64_t start, std::uint64_t len) {
    const auto first = data.begin() + static_cast<std::ptrdiff_t>(start);
    return Bytes(first, first + static_cast<std::ptrdiff_t>(len));
}

// ---------------------------------------------------------------------------------------
// Inflate (RFC 1951). The C# code hands the data to .NET's DeflateStream; this is a
// self-contained replacement with the same observable behaviour for the streams PNG uses:
//   * a zlib header (2 bytes) is skipped when present, as in the C# Inflate;
//   * a stream that ends early (truncated input) yields the bytes decoded so far, and the
//     caller then reports "short PNG image data", as with DeflateStream;
//   * decoding stops after the final block, so trailing bytes (the zlib Adler-32) are ignored.
// Corrupt data throws std::runtime_error (the reason text differs from .NET's).
// ---------------------------------------------------------------------------------------

constexpr const char* kBadDeflate = "invalid PNG deflate data";

// Thrown by the bit reader when the input runs out. Caught in inflate_raw only.
struct TruncatedDeflate {};

class BitReader {
public:
    explicit BitReader(ByteSpan in) : in_(in) {}

    // Reads n (<= 16) bits, least significant bit first.
    std::uint32_t bits(int n) {
        while (count_ < n) {
            if (pos_ >= in_.size()) throw TruncatedDeflate{};
            buf_ |= std::uint32_t(in_[pos_++]) << count_;
            count_ += 8;
        }
        const std::uint32_t value = buf_ & ((std::uint32_t(1) << n) - 1u);
        buf_ >>= n;
        count_ -= n;
        return value;
    }

    // Discards the bits left in the current byte. Fewer than 8 bits are ever buffered.
    void align() {
        buf_ = 0;
        count_ = 0;
    }

private:
    ByteSpan in_;
    std::size_t pos_ = 0;
    std::uint32_t buf_ = 0;
    int count_ = 0;
};

// Canonical Huffman code, decoded one bit at a time (the "puff" method).
struct Huffman {
    std::array<std::uint16_t, 16> count{};
    std::vector<std::uint16_t> symbol;
};

// Builds `h` from code lengths. Over-subscribed sets throw. Returns the number of unused
// code slots (0 when complete); incomplete sets are accepted by the caller where zlib does.
int build_huffman(Huffman& h, const std::uint8_t* lengths, std::size_t n) {
    h.count.fill(0);
    for (std::size_t i = 0; i < n; ++i) h.count[lengths[i]]++;
    if (h.count[0] == n) {
        h.symbol.clear();
        return 0;
    }
    int left = 1;
    for (int len = 1; len <= 15; ++len) {
        left <<= 1;
        left -= h.count[len];
        if (left < 0) fail(kBadDeflate);
    }
    std::array<std::uint16_t, 16> offs{};
    for (int len = 1; len < 15; ++len) offs[len + 1] = static_cast<std::uint16_t>(offs[len] + h.count[len]);
    h.symbol.assign(n - h.count[0], 0);
    for (std::size_t sym = 0; sym < n; ++sym) {
        if (lengths[sym] != 0) h.symbol[offs[lengths[sym]]++] = static_cast<std::uint16_t>(sym);
    }
    return left;
}

int decode_symbol(BitReader& br, const Huffman& h) {
    int code = 0;
    int first = 0;
    int index = 0;
    for (int len = 1; len <= 15; ++len) {
        code |= static_cast<int>(br.bits(1));
        const int count = h.count[len];
        if (code - count < first) {
            const int pos = index + (code - first);
            if (pos < 0 || static_cast<std::size_t>(pos) >= h.symbol.size()) fail(kBadDeflate);
            return h.symbol[static_cast<std::size_t>(pos)];
        }
        index += count;
        first += count;
        first <<= 1;
        code <<= 1;
    }
    fail(kBadDeflate);
}

constexpr std::array<int, 29> kLengthBase = {3,  4,  5,  6,  7,  8,  9,  10, 11,  13,  15,  17,  19,  23, 27,
                                             31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258};
constexpr std::array<int, 29> kLengthExtra = {0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2,
                                              2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0};
constexpr std::array<int, 30> kDistBase = {1,    2,    3,    4,    5,    7,     9,     13,    17,    25,
                                           33,   49,   65,   97,   129,  193,   257,   385,   513,   769,
                                           1025, 1537, 2049, 3073, 4097, 6145,  8193,  12289, 16385, 24577};
constexpr std::array<int, 30> kDistExtra = {0, 0, 0, 0, 1, 1, 2, 2,  3,  3,  4,  4,  5,  5,  6,
                                            6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13};
constexpr std::array<int, 19> kCodeLengthOrder = {16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15};

void inflate_codes(BitReader& br, Bytes& out, const Huffman& lit, const Huffman& dist) {
    for (;;) {
        const int sym = decode_symbol(br, lit);
        if (sym < 256) {
            out.push_back(static_cast<std::uint8_t>(sym));
            continue;
        }
        if (sym == 256) return;
        const int lsym = sym - 257;
        if (lsym >= 29) fail(kBadDeflate);
        const int len = kLengthBase[lsym] + static_cast<int>(br.bits(kLengthExtra[lsym]));
        const int dsym = decode_symbol(br, dist);
        if (dsym >= 30) fail(kBadDeflate);
        const std::size_t d = static_cast<std::size_t>(kDistBase[dsym]) + br.bits(kDistExtra[dsym]);
        if (d > out.size()) fail(kBadDeflate);
        const std::size_t from = out.size() - d;
        for (int i = 0; i < len; ++i) {
            const std::uint8_t b = out[from + static_cast<std::size_t>(i)];  // copy first: out may grow
            out.push_back(b);
        }
    }
}

void inflate_stored(BitReader& br, Bytes& out) {
    br.align();
    const std::uint32_t len = br.bits(16);
    const std::uint32_t nlen = br.bits(16);
    if ((len ^ 0xFFFFu) != nlen) fail(kBadDeflate);
    for (std::uint32_t i = 0; i < len; ++i) out.push_back(static_cast<std::uint8_t>(br.bits(8)));
}

void inflate_fixed(BitReader& br, Bytes& out) {
    std::array<std::uint8_t, 288> lengths{};
    for (int i = 0; i < 144; ++i) lengths[i] = 8;
    for (int i = 144; i < 256; ++i) lengths[i] = 9;
    for (int i = 256; i < 280; ++i) lengths[i] = 7;
    for (int i = 280; i < 288; ++i) lengths[i] = 8;
    Huffman lit;
    build_huffman(lit, lengths.data(), lengths.size());
    std::array<std::uint8_t, 30> dl{};
    dl.fill(5);
    Huffman dist;
    build_huffman(dist, dl.data(), dl.size());
    inflate_codes(br, out, lit, dist);
}

void inflate_dynamic(BitReader& br, Bytes& out) {
    const int nlen = static_cast<int>(br.bits(5)) + 257;
    const int ndist = static_cast<int>(br.bits(5)) + 1;
    const int ncode = static_cast<int>(br.bits(4)) + 4;
    if (nlen > 286 || ndist > 30) fail(kBadDeflate);

    std::array<std::uint8_t, 19> cl{};
    for (int i = 0; i < ncode; ++i) cl[kCodeLengthOrder[i]] = static_cast<std::uint8_t>(br.bits(3));
    Huffman lencode;
    if (build_huffman(lencode, cl.data(), cl.size()) != 0) fail(kBadDeflate);

    const int total = nlen + ndist;
    std::array<std::uint8_t, 286 + 30> lengths{};
    int index = 0;
    while (index < total) {
        const int sym = decode_symbol(br, lencode);
        if (sym < 16) {
            lengths[index++] = static_cast<std::uint8_t>(sym);
            continue;
        }
        int len = 0;
        int rep = 0;
        if (sym == 16) {
            if (index == 0) fail(kBadDeflate);
            len = lengths[index - 1];
            rep = 3 + static_cast<int>(br.bits(2));
        } else if (sym == 17) {
            rep = 3 + static_cast<int>(br.bits(3));
        } else {
            rep = 11 + static_cast<int>(br.bits(7));
        }
        if (index + rep > total) fail(kBadDeflate);
        while (rep-- > 0) lengths[index++] = static_cast<std::uint8_t>(len);
    }
    if (lengths[256] == 0) fail(kBadDeflate);

    Huffman lit;
    build_huffman(lit, lengths.data(), static_cast<std::size_t>(nlen));
    Huffman dist;
    build_huffman(dist, lengths.data() + nlen, static_cast<std::size_t>(ndist));
    inflate_codes(br, out, lit, dist);
}

// Raw deflate stream (no zlib header). Stops after the final block.
Bytes inflate_raw(ByteSpan in) {
    BitReader br(in);
    Bytes out;
    try {
        bool last = false;
        while (!last) {
            last = br.bits(1) != 0;
            switch (br.bits(2)) {
                case 0: inflate_stored(br, out); break;
                case 1: inflate_fixed(br, out); break;
                case 2: inflate_dynamic(br, out); break;
                default: fail(kBadDeflate);
            }
        }
    } catch (const TruncatedDeflate&) {
        // Input ended early: keep what was decoded, as DeflateStream does.
    }
    return out;
}

// PNG IDAT data is a zlib stream. The C# code skips a 2-byte zlib header when present.
Bytes inflate_idat(ByteSpan z) {
    std::size_t skip = 0;
    if (z.size() >= 2 && (z[0] & 0x0F) == 8 && ((z[0] << 8) | z[1]) % 31 == 0) skip = 2;
    return inflate_raw(z.subspan(skip));
}

// ---------------------------------------------------------------------------------------
// Scanline filters.
// ---------------------------------------------------------------------------------------

// Undo the five PNG scanline filters. `bpp` is the byte size of one complete pixel.
Bytes unfilter(ByteSpan raw, std::size_t src_offset, std::size_t stride, std::size_t height, std::size_t bpp) {
    Bytes rows(stride * height);
    std::size_t src = src_offset;
    std::size_t dst = 0;
    for (std::size_t y = 0; y < height; ++y) {
        const std::uint8_t filter = raw[src++];
        // Callers check that raw holds (stride + 1) * height bytes, so the indexing below is in range.
        switch (filter) {
            case 0:
                std::copy_n(raw.begin() + static_cast<std::ptrdiff_t>(src), stride,
                            rows.begin() + static_cast<std::ptrdiff_t>(dst));
                break;
            case 1:
                for (std::size_t i = 0; i < bpp && i < stride; ++i) rows[dst + i] = raw[src + i];
                for (std::size_t i = bpp; i < stride; ++i)
                    rows[dst + i] = static_cast<std::uint8_t>(raw[src + i] + rows[dst + i - bpp]);
                break;
            case 2:
                if (y == 0) {
                    std::copy_n(raw.begin() + static_cast<std::ptrdiff_t>(src), stride,
                                rows.begin() + static_cast<std::ptrdiff_t>(dst));
                } else {
                    const std::size_t up_row = dst - stride;
                    for (std::size_t i = 0; i < stride; ++i)
                        rows[dst + i] = static_cast<std::uint8_t>(raw[src + i] + rows[up_row + i]);
                }
                break;
            case 3:
                if (y == 0) {
                    for (std::size_t i = 0; i < bpp && i < stride; ++i) rows[dst + i] = raw[src + i];
                    for (std::size_t i = bpp; i < stride; ++i)
                        rows[dst + i] = static_cast<std::uint8_t>(raw[src + i] + (rows[dst + i - bpp] >> 1));
                } else {
                    const std::size_t up_row = dst - stride;
                    for (std::size_t i = 0; i < bpp && i < stride; ++i)
                        rows[dst + i] = static_cast<std::uint8_t>(raw[src + i] + (rows[up_row + i] >> 1));
                    for (std::size_t i = bpp; i < stride; ++i)
                        rows[dst + i] = static_cast<std::uint8_t>(
                            raw[src + i] + ((rows[dst + i - bpp] + rows[up_row + i]) >> 1));
                }
                break;
            case 4:
                if (y == 0) {
                    for (std::size_t i = 0; i < bpp && i < stride; ++i) rows[dst + i] = raw[src + i];
                    for (std::size_t i = bpp; i < stride; ++i)
                        rows[dst + i] = static_cast<std::uint8_t>(raw[src + i] + rows[dst + i - bpp]);
                } else {
                    const std::size_t up_row = dst - stride;
                    for (std::size_t i = 0; i < bpp && i < stride; ++i)
                        rows[dst + i] = static_cast<std::uint8_t>(raw[src + i] + rows[up_row + i]);
                    for (std::size_t i = bpp; i < stride; ++i) {
                        const int left = rows[dst + i - bpp];
                        const int up = rows[up_row + i];
                        const int ul = rows[up_row + i - bpp];
                        const int p = left + up - ul;
                        const int pa = std::abs(p - left);
                        const int pb = std::abs(p - up);
                        const int pc = std::abs(p - ul);
                        const int pred = (pa <= pb && pa <= pc) ? left : (pb <= pc ? up : ul);
                        rows[dst + i] = static_cast<std::uint8_t>(raw[src + i] + pred);
                    }
                }
                break;
            default:
                fail("bad PNG filter " + std::to_string(filter));
        }
        src += stride;
        dst += stride;
    }
    return rows;
}

// ---------------------------------------------------------------------------------------
// Pixel conversion.
// ---------------------------------------------------------------------------------------

struct PixelFormat {
    int bit_depth;
    int color_type;
    int channels;
    const Bytes* palette;        // PLTE, valid when color_type == 3
    const Bytes* palette_alpha;  // tRNS for palette images (may be empty)
    int trans_gray;              // tRNS for grayscale images, -1 when absent
    std::optional<std::array<int, 3>> trans_rgb;  // tRNS for RGB images
};

// Checked read from a scanline buffer: the C# code would throw IndexOutOfRangeException here.
std::uint8_t sample_at(ByteSpan rows, std::size_t i) {
    if (i >= rows.size()) fail("short PNG image data");
    return rows[i];
}

// The C# code indexes PLTE directly and gets IndexOutOfRangeException for a short palette.
void palette_entry(const PixelFormat& f, std::size_t index, int& r, int& g, int& b) {
    const std::size_t i = index * 3;
    if (i + 2 >= f.palette->size()) fail("PNG palette index out of range");
    r = (*f.palette)[i];
    g = (*f.palette)[i + 1];
    b = (*f.palette)[i + 2];
}

int scale(int v, int bits) {
    const int max = (1 << bits) - 1;
    return max == 0 ? 0 : (v * 255 + max / 2) / max;
}

// DecodePixel from the C# code, one pixel at scanline offset `rp`, pixel column `x`.
std::uint32_t decode_pixel(const PixelFormat& f, ByteSpan rows, std::size_t rp, std::size_t x) {
    int a0 = 0;
    int r = 0;
    int g = 0;
    int b = 0;
    int alpha = 255;
    if (f.bit_depth < 8) {
        const std::size_t bit_pos = x * static_cast<std::size_t>(f.bit_depth);
        const int sample = (sample_at(rows, rp + (bit_pos >> 3)) >> (8 - f.bit_depth - static_cast<int>(bit_pos & 7))) &
                           ((1 << f.bit_depth) - 1);
        if (f.color_type == 3) {
            palette_entry(f, static_cast<std::size_t>(sample), r, g, b);
            if (sample < static_cast<int>(f.palette_alpha->size())) alpha = (*f.palette_alpha)[sample];
            a0 = alpha;
        } else {
            r = g = b = scale(sample, f.bit_depth);
            if (f.trans_gray >= 0 && sample == f.trans_gray) alpha = 0;
            a0 = alpha;
        }
    } else {
        const std::size_t step = static_cast<std::size_t>(f.bit_depth / 8);
        const std::size_t sp = rp + x * static_cast<std::size_t>(f.channels) * step;
        if (f.color_type == 3) {
            const int index = sample_at(rows, sp);
            palette_entry(f, static_cast<std::size_t>(index), r, g, b);
            if (index < static_cast<int>(f.palette_alpha->size())) alpha = (*f.palette_alpha)[index];
        } else if (f.color_type == 0) {
            r = g = b = sample_at(rows, sp);
            const int gray_val = step == 2 ? (int(sample_at(rows, sp)) << 8) | sample_at(rows, sp + 1)
                                           : sample_at(rows, sp);
            if (f.trans_gray >= 0 && gray_val == f.trans_gray) alpha = 0;
        } else {
            // Mirrors the C# code for colour types 2, 4 and 6 alike. For gray+alpha (type 4) this
            // reads the alpha sample as g and the next pixel's first sample as b; see the report.
            r = sample_at(rows, sp);
            g = sample_at(rows, sp + step);
            b = sample_at(rows, sp + 2 * step);
            if (f.color_type == 4) alpha = sample_at(rows, sp + step);
            else if (f.color_type == 6) alpha = sample_at(rows, sp + 3 * step);
            if (f.trans_rgb) {
                const auto& t = *f.trans_rgb;
                const int tr = step == 2 ? (t[0] >> 8) : t[0];
                const int tg = step == 2 ? (t[1] >> 8) : t[1];
                const int tb = step == 2 ? (t[2] >> 8) : t[2];
                if (r == tr && g == tg && b == tb) alpha = 0;
            }
        }
        a0 = alpha;
    }
    return (static_cast<std::uint32_t>(a0 & 0xFF) << 24) | (static_cast<std::uint32_t>(r & 0xFF) << 16) |
           (static_cast<std::uint32_t>(g & 0xFF) << 8) | static_cast<std::uint32_t>(b & 0xFF);
}

}  // namespace

bool is_png(std::span<const std::uint8_t> data) noexcept {
    if (data.size() < sizeof(kSignature)) return false;
    return std::equal(std::begin(kSignature), std::end(kSignature), data.begin());
}

PngPixels decode_png(std::span<const std::uint8_t> data) {
    if (!is_png(data)) fail("not a PNG");
    const std::uint64_t end = data.size();

    std::uint32_t width = 0;
    std::uint32_t height = 0;
    int bit_depth = 0;
    int color_type = 0;
    int interlace = 0;
    std::optional<Bytes> palette;  // null in C# until PLTE is seen
    Bytes palette_alpha;
    int trans_gray = -1;
    std::optional<std::array<int, 3>> trans_rgb;
    Bytes idat;

    std::uint64_t p = sizeof(kSignature);
    while (p + 8 <= end) {
        const std::uint32_t len = read_u32(data, p);
        p += 4;
        // The C# check is "len < 0", i.e. the top bit set; computed here in 64-bit so the
        // bound test cannot overflow.
        if (len > static_cast<std::uint32_t>(kMaxInt) || p + len + 4 > end) fail("bad PNG chunk");
        const std::uint32_t tag = read_u32(data, p);
        const std::uint64_t body = p + 4;
        switch (tag) {
            case kIHDR:
                width = read_u32(data, body);
                height = read_u32(data, body + 4);
                bit_depth = byte_at(data, body + 8);
                color_type = byte_at(data, body + 9);
                if (byte_at(data, body + 10) != 0 || byte_at(data, body + 11) != 0)
                    fail("unsupported PNG compression/filter");
                interlace = byte_at(data, body + 12);
                break;
            case kPLTE:
                palette = copy_range(data, body, len);
                break;
            case kTRNS:
                if (color_type == 3) {
                    palette_alpha = copy_range(data, body, len);
                } else if (color_type == 0) {
                    trans_gray = read_u2(data, body);
                } else if (color_type == 2) {
                    trans_rgb = std::array<int, 3>{read_u2(data, body), read_u2(data, body + 2),
                                                   read_u2(data, body + 4)};
                }
                break;
            case kIDAT: {
                const Bytes chunk = copy_range(data, body, len);
                idat.insert(idat.end(), chunk.begin(), chunk.end());
                break;
            }
            case kIEND:
                p = end;
                continue;
            default:
                break;
        }
        p = body + len + 4;  // skip CRC
    }

    // The C# code never checks CRCs; neither does this port.
    if (width == 0 || height == 0 || width > static_cast<std::uint32_t>(kMaxInt) ||
        height > static_cast<std::uint32_t>(kMaxInt))
        fail("bad PNG size");
    if (interlace != 0 && interlace != 1) fail("unsupported PNG interlace " + std::to_string(interlace));
    if (idat.empty()) fail("PNG has no image data");

    int channels = 0;
    switch (color_type) {
        case 0: channels = 1; break;
        case 2: channels = 3; break;
        case 3: channels = 1; break;
        case 4: channels = 2; break;
        case 6: channels = 4; break;
        default: fail("unsupported PNG color type " + std::to_string(color_type));
    }
    if (bit_depth != 1 && bit_depth != 2 && bit_depth != 4 && bit_depth != 8 && bit_depth != 16)
        fail("unsupported PNG bit depth " + std::to_string(bit_depth));
    if (color_type != 3 && bit_depth < 8 && color_type != 0) fail("unsupported packed PNG color type");
    if (color_type == 3 && !palette) fail("palette PNG has no PLTE");

    const Bytes raw = inflate_idat(idat);
    const std::size_t bpp = static_cast<std::size_t>(std::max(1, (channels * bit_depth + 7) / 8));
    const std::uint64_t pixel_count = std::uint64_t(width) * height;
    if (pixel_count > static_cast<std::uint64_t>(kMaxInt)) fail("bad PNG size");

    PngPixels result;
    result.width = static_cast<int>(width);
    result.height = static_cast<int>(height);
    result.pixels.assign(static_cast<std::size_t>(pixel_count), 0);
    std::uint32_t* pixels = result.pixels.data();

    const PixelFormat fmt{bit_depth, color_type, channels, palette ? &*palette : nullptr, &palette_alpha,
                          trans_gray, trans_rgb};
    const ByteSpan raw_span(raw);
    const std::size_t w = width;

    if (interlace == 0) {
        const std::size_t stride = (std::size_t(width) * channels * bit_depth + 7) / 8;
        if (raw.size() < (stride + 1) * height) fail("short PNG image data");
        const Bytes rows = unfilter(raw_span, 0, stride, height, bpp);
        const ByteSpan rows_span(rows);

        if (bit_depth == 8 && color_type == 6) {
            // 8-bit RGBA: the usual sprite sheet format.
            std::size_t rp = 0;
            for (std::size_t y = 0; y < height; ++y) {
                std::size_t sp = rp;
                std::uint32_t* dst = pixels + y * w;
                for (std::size_t x = 0; x < w; ++x) {
                    dst[x] = (std::uint32_t(rows[sp + 3]) << 24) | (std::uint32_t(rows[sp]) << 16) |
                             (std::uint32_t(rows[sp + 1]) << 8) | std::uint32_t(rows[sp + 2]);
                    sp += 4;
                }
                rp += stride;
            }
        } else if (bit_depth == 8 && color_type == 2 && !trans_rgb) {
            // 8-bit RGB with no transparent colour: fully opaque.
            std::size_t rp = 0;
            for (std::size_t y = 0; y < height; ++y) {
                std::size_t sp = rp;
                std::uint32_t* dst = pixels + y * w;
                for (std::size_t x = 0; x < w; ++x) {
                    dst[x] = 0xFF000000u | (std::uint32_t(rows[sp]) << 16) | (std::uint32_t(rows[sp + 1]) << 8) |
                             std::uint32_t(rows[sp + 2]);
                    sp += 3;
                }
                rp += stride;
            }
        } else {
            std::size_t rp = 0;
            for (std::size_t y = 0; y < height; ++y) {
                for (std::size_t x = 0; x < w; ++x) pixels[y * w + x] = decode_pixel(fmt, rows_span, rp, x);
                rp += stride;
            }
        }
    } else {
        constexpr std::array<std::size_t, 7> kStartX = {0, 4, 0, 2, 0, 1, 0};
        constexpr std::array<std::size_t, 7> kStartY = {0, 0, 4, 0, 2, 0, 1};
        constexpr std::array<std::size_t, 7> kStepX = {8, 8, 4, 4, 2, 2, 1};
        constexpr std::array<std::size_t, 7> kStepY = {8, 8, 8, 4, 4, 2, 2};
        std::size_t raw_off = 0;
        for (std::size_t pass = 0; pass < 7; ++pass) {
            const std::size_t sx = kStartX[pass];
            const std::size_t sy = kStartY[pass];
            const std::size_t dx = kStepX[pass];
            const std::size_t dy = kStepY[pass];
            const std::size_t pw = width <= sx ? 0 : (w - sx + dx - 1) / dx;
            const std::size_t ph = height <= sy ? 0 : (height - sy + dy - 1) / dy;
            if (pw == 0 || ph == 0) continue;
            const std::size_t pass_stride = (pw * channels * bit_depth + 7) / 8;
            const std::size_t needed = (pass_stride + 1) * ph;
            if (raw_off + needed > raw.size()) fail("short interlaced PNG image data");
            const Bytes pass_rows = unfilter(raw_span, raw_off, pass_stride, ph, bpp);
            raw_off += needed;
            const ByteSpan pass_span(pass_rows);
            std::size_t rp = 0;
            for (std::size_t py = 0; py < ph; ++py) {
                const std::size_t y = sy + py * dy;
                for (std::size_t px = 0; px < pw; ++px) {
                    const std::size_t x = sx + px * dx;
                    pixels[y * w + x] = decode_pixel(fmt, pass_span, rp, px);
                }
                rp += pass_stride;
            }
        }
    }
    return result;
}

Image decode_png_image(std::span<const std::uint8_t> data) {
    PngPixels decoded = decode_png(data);
    return Image(decoded.width, decoded.height, std::move(decoded.pixels), false);
}

}  // namespace microemu::lcdui
