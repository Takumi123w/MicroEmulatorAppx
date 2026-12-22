#include "media/amr_3gp_muxer.hpp"

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <iterator>
#include <limits>
#include <stdexcept>
#include <vector>

namespace microemu::media {
namespace {

// Total frame bytes including the 1-byte ToC header, per RFC 4867.
constexpr int kFrameBytes[] = {13, 14, 16, 18, 20, 21, 27, 32};
constexpr std::int64_t kSamplesPerFrame = 160;
constexpr std::size_t kMagicSize = 6;
constexpr std::uint8_t kMagic[kMagicSize] = {'#', '!', 'A', 'M', 'R', '\n'};
constexpr std::int64_t kU32Max = std::numeric_limits<std::uint32_t>::max();

bool has_magic(const Bytes& data) noexcept {
    if (data.size() < kMagicSize) return false;
    for (std::size_t i = 0; i < kMagicSize; ++i) {
        if (data[i] != kMagic[i]) return false;
    }
    return true;
}

Bytes build_damr() {
    Bytes p;
    BeWriter w(p);
    w.put_ascii("FFMP");  // vendor
    w.put_u8(0);          // decoder version
    w.put_u8(0x81);       // mode set: all 8 NB modes
    w.put_u8(0xFF);
    w.put_u8(0);          // mode change period
    w.put_u8(1);          // frames per sample
    return make_box("damr", p);
}

Bytes build_samr() {
    const Bytes damr = build_damr();
    Bytes p;
    BeWriter w(p);
    w.put_zeros(6);
    w.put_i16(1);
    w.put_zeros(8);
    w.put_i16(1);         // mono
    w.put_i16(16);        // sample size
    w.put_i16(0);         // pre_defined
    w.put_i16(0);         // reserved
    w.put_i32(8000 << 16);  // 8 kHz, 16.16
    w.put_bytes(damr);
    return make_box("samr", p);
}

Bytes build_moov(const std::vector<int>& sizes, std::uint64_t mdat_offset,
                 std::uint32_t total_samples, std::uint32_t duration_ms) {
    const auto count = static_cast<std::uint32_t>(sizes.size());
    Bytes p;
    {
        BeWriter w(p);
        w.put_i32(0);
        w.put_i32(0);
        w.put_i32(1000);
        w.put_u32(duration_ms);
        w.put_i32(0x00010000);
        w.put_i16(0x0100);
        w.put_i16(0);
        w.put_i32(0);
        w.put_i32(0);
        put_unity_matrix(w);
        for (int i = 0; i < 6; ++i) w.put_i32(0);
        w.put_i32(2);
    }
    const Bytes mvhd = make_full_box("mvhd", 0, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(0);
        w.put_i32(0);
        w.put_i32(1);
        w.put_i32(0);
        w.put_u32(duration_ms);  // tkhd duration uses the millisecond value, as in the C#
        w.put_i32(0);
        w.put_i32(0);
        w.put_i16(0);
        w.put_i16(0);
        w.put_i16(0x0100);
        w.put_i16(0);
        put_unity_matrix(w);
        w.put_i32(0);
        w.put_i32(0);
    }
    const Bytes tkhd = make_full_box("tkhd", 3, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(0);
        w.put_i32(0);
        w.put_u32(8000);
        w.put_u32(total_samples);
        w.put_i16(0x55C4);
        w.put_i16(0);
    }
    const Bytes mdhd = make_full_box("mdhd", 0, p);

    const Bytes hdlr = make_sound_hdlr();
    const Bytes smhd = make_smhd();
    const Bytes dinf = make_dinf();

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(1);
        w.put_bytes(build_samr());
    }
    const Bytes stsd = make_full_box("stsd", 0, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(1);
        w.put_u32(total_samples);
        w.put_i32(static_cast<std::int32_t>(kSamplesPerFrame));
    }
    const Bytes stts = make_full_box("stts", 0, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(1);
        w.put_i32(1);
        w.put_u32(count);
        w.put_i32(1);
    }
    const Bytes stsc = make_full_box("stsc", 0, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(0);
        w.put_u32(count);
        for (int s : sizes) w.put_i32(s);
    }
    const Bytes stsz = make_full_box("stsz", 0, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(1);
        w.put_u32(static_cast<std::uint32_t>(mdat_offset));
    }
    const Bytes stco = make_full_box("stco", 0, p);

    p.clear();
    p.insert(p.end(), stsd.begin(), stsd.end());
    p.insert(p.end(), stts.begin(), stts.end());
    p.insert(p.end(), stsc.begin(), stsc.end());
    p.insert(p.end(), stsz.begin(), stsz.end());
    p.insert(p.end(), stco.begin(), stco.end());
    const Bytes stbl = make_box("stbl", p);

    p.clear();
    p.insert(p.end(), smhd.begin(), smhd.end());
    p.insert(p.end(), dinf.begin(), dinf.end());
    p.insert(p.end(), stbl.begin(), stbl.end());
    const Bytes minf = make_box("minf", p);

    p.clear();
    p.insert(p.end(), mdhd.begin(), mdhd.end());
    p.insert(p.end(), hdlr.begin(), hdlr.end());
    p.insert(p.end(), minf.begin(), minf.end());
    const Bytes mdia = make_box("mdia", p);

    p.clear();
    p.insert(p.end(), tkhd.begin(), tkhd.end());
    p.insert(p.end(), mdia.begin(), mdia.end());
    const Bytes trak = make_box("trak", p);

    p.clear();
    p.insert(p.end(), mvhd.begin(), mvhd.end());
    p.insert(p.end(), trak.begin(), trak.end());
    return make_box("moov", p);
}

}  // namespace

bool Amr3gpMuxer::is_amr(const Bytes& data, std::string_view content_type) {
    if (has_magic(data)) return true;
    if (contains_ignore_case(content_type, "amr")) return data.size() > 1;
    return false;
}

std::optional<Bytes> Amr3gpMuxer::wrap(const Bytes& amr) {
    // Pass 1: find the frame sizes, starting after the magic when it is present.
    std::size_t pos = has_magic(amr) ? kMagicSize : 0;
    std::vector<int> sizes;
    while (pos < amr.size()) {
        const int mode = (amr[pos] >> 3) & 0x07;
        if (mode >= static_cast<int>(std::size(kFrameBytes))) break;  // 8..15 are reserved/DTX
        const int size = kFrameBytes[mode];
        if (pos + static_cast<std::size_t>(size) > amr.size()) break;
        sizes.push_back(size);
        pos += static_cast<std::size_t>(size);
    }
    if (sizes.empty()) return std::nullopt;

    const auto total_samples = static_cast<std::int64_t>(sizes.size()) * kSamplesPerFrame;
    const std::int64_t duration_ms = total_samples * 1000 / 8000;

    // Pass 2: copy the frames. Kept from the C# source, the start test here is only
    // '#' + length >= 6, while pass 1 needs the full magic. The two can disagree.
    Bytes payload;
    pos = (amr.size() >= kMagicSize && amr[0] == '#') ? kMagicSize : 0;
    for (int size : sizes) {
        const auto len = static_cast<std::size_t>(size);
        if (pos + len > amr.size()) {
            throw std::runtime_error("Amr3gpMuxer: frame copy ran past the end of the input");
        }
        payload.insert(payload.end(), amr.begin() + static_cast<std::ptrdiff_t>(pos),
                       amr.begin() + static_cast<std::ptrdiff_t>(pos + len));
        pos += len;
    }

    Bytes ftyp_payload;
    {
        BeWriter w(ftyp_payload);
        w.put_ascii("3gp4");
        w.put_i32(512);
        w.put_ascii("3gp4");
        w.put_ascii("isom");
        w.put_ascii("iso2");
    }
    const Bytes ftyp = make_box("ftyp", ftyp_payload);
    const std::uint64_t mdat_offset = ftyp.size() + 8;

    Bytes output;
    output.reserve(ftyp.size() + 8 + payload.size() + 4096);
    output.insert(output.end(), ftyp.begin(), ftyp.end());
    {
        BeWriter w(output);
        w.put_u32(static_cast<std::uint32_t>(8 + payload.size()));
        w.put_ascii("mdat");
    }
    output.insert(output.end(), payload.begin(), payload.end());

    const Bytes moov = build_moov(sizes, mdat_offset,
                                  static_cast<std::uint32_t>(std::min<std::int64_t>(kU32Max, total_samples)),
                                  static_cast<std::uint32_t>(std::min<std::int64_t>(kU32Max, duration_ms)));
    output.insert(output.end(), moov.begin(), moov.end());
    return output;
}

}  // namespace microemu::media
