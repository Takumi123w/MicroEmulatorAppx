#include "media/adts_mp4_muxer.hpp"

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <iterator>
#include <limits>
#include <vector>

namespace microemu::media {
namespace {

constexpr std::int32_t kSampleRates[] = {96000, 88200, 64000, 48000, 44100, 32000, 24000,
                                         22050, 16000, 12000, 11025, 8000,  7350};
constexpr std::int64_t kU32Max = std::numeric_limits<std::uint32_t>::max();

struct Frame {
    std::size_t offset = 0;  // start of raw AAC payload (after the ADTS header)
    std::size_t length = 0;  // payload length
    int blocks = 1;          // raw_data_blocks + 1; each block is 1024 samples
};

// AudioSpecificConfig: 5-bit object type, 4-bit sampling index, 4-bit channels, 1 pad bit.
Bytes audio_specific_config(int profile, int sf_index, int channels) {
    int object_type = profile + 1;  // 1=Main, 2=LC, 3=SSR, 4=LTP
    if (object_type < 1 || object_type > 4) object_type = 2;
    const int bits = (object_type << 11) | (sf_index << 7) | (channels << 3);
    return Bytes{static_cast<std::uint8_t>(bits >> 8), static_cast<std::uint8_t>(bits)};
}

Bytes build_esds(const Bytes& asc) {
    Bytes es;  // ES_Descriptor body
    {
        BeWriter w(es);
        w.put_u16(0);
        w.put_u8(0);
    }
    Bytes dcd;  // DecoderConfigDescriptor body
    {
        BeWriter w(dcd);
        w.put_u8(0x40);  // objectTypeIndication: AAC
        w.put_u8(0x15);  // streamType 5 (audio), upstream 0, reserved 1
        w.put_u24(6144);
        w.put_u32(128000);
        w.put_u32(128000);
        w.put_u8(0x05);
    }
    write_desc_len(dcd, static_cast<int>(asc.size()));
    dcd.insert(dcd.end(), asc.begin(), asc.end());

    {
        BeWriter w(es);
        w.put_u8(0x04);
        write_desc_len(es, static_cast<int>(dcd.size()));
        w.put_bytes(dcd);
        w.put_u8(0x06);
        write_desc_len(es, 1);
        w.put_u8(0x02);
    }

    Bytes body;
    {
        BeWriter w(body);
        w.put_u8(0x03);
    }
    write_desc_len(body, static_cast<int>(es.size()));
    body.insert(body.end(), es.begin(), es.end());
    return make_full_box("esds", 0, body);
}

Bytes build_moov(const std::vector<Frame>& frames, std::uint64_t mdat_offset,
                 std::uint32_t sample_rate, std::int64_t total_samples,
                 int profile, int sf_index, int channels) {
    const auto duration_ms = static_cast<std::uint32_t>(
        std::min<std::int64_t>(kU32Max, total_samples * 1000 / static_cast<std::int64_t>(sample_rate)));
    const auto track_duration = static_cast<std::uint32_t>(std::min<std::int64_t>(kU32Max, total_samples));
    const auto entry_count = static_cast<std::uint32_t>(frames.size());

    Bytes p;
    {
        BeWriter w(p);
        w.put_i32(0);
        w.put_i32(0);
        w.put_i32(1000);
        w.put_u32(duration_ms);
        w.put_i32(0x00010000);  // rate 1.0
        w.put_i16(0x0100);      // volume 1.0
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
        w.put_u32(track_duration);
        w.put_i32(0);
        w.put_i32(0);
        w.put_i16(0);
        w.put_i16(0);
        w.put_i16(0x0100);
        w.put_i16(0);
        put_unity_matrix(w);
        w.put_i32(0);  // width
        w.put_i32(0);  // height (audio)
    }
    const Bytes tkhd = make_full_box("tkhd", 3, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(0);
        w.put_i32(0);
        w.put_u32(sample_rate);
        w.put_u32(track_duration);
        w.put_i16(0x55C4);  // "und"
        w.put_i16(0);
    }
    const Bytes mdhd = make_full_box("mdhd", 0, p);

    const Bytes hdlr = make_sound_hdlr();
    const Bytes smhd = make_smhd();
    const Bytes dinf = make_dinf();

    const Bytes asc = audio_specific_config(profile, sf_index, channels);
    const Bytes esds = build_esds(asc);

    p.clear();
    {
        BeWriter w(p);
        w.put_zeros(6);
        w.put_i16(1);  // data reference index
        w.put_i16(0);  // version
        w.put_i16(0);  // revision
        w.put_i32(0);  // vendor
        w.put_i16(static_cast<std::int16_t>(channels));
        w.put_i16(16);
        w.put_i16(0);
        w.put_i16(0);
        w.put_u32(sample_rate << 16);  // 16.16 fixed point; uint32 shift wraps as in C#
        w.put_bytes(esds);
    }
    const Bytes mp4a = make_box("mp4a", p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(1);
        w.put_bytes(mp4a);
    }
    const Bytes stsd = make_full_box("stsd", 0, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(1);
        w.put_u32(entry_count);
        w.put_i32(1024);
    }
    const Bytes stts = make_full_box("stts", 0, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(1);
        w.put_i32(1);
        w.put_u32(entry_count);
        w.put_i32(1);
    }
    const Bytes stsc = make_full_box("stsc", 0, p);

    p.clear();
    {
        BeWriter w(p);
        w.put_i32(0);
        w.put_u32(entry_count);
        for (const Frame& f : frames) w.put_i32(static_cast<std::int32_t>(f.length));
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

bool AdtsMp4Muxer::is_adts(const Bytes& data, std::string_view content_type) {
    if (data.size() >= 2 && data[0] == 0xFF && (data[1] & 0xF6) == 0xF0) return true;
    if (contains_ignore_case(content_type, "aac") || contains_ignore_case(content_type, "adts")) {
        return data.size() >= 2 && data[0] == 0xFF;
    }
    return false;
}

std::optional<Bytes> AdtsMp4Muxer::wrap(const Bytes& adts) {
    if (adts.size() < 7) return std::nullopt;

    std::vector<Frame> frames;
    std::size_t pos = 0;
    int profile = 1;
    int sf_index = 4;
    int channels = 2;
    bool first = true;
    while (pos + 7 <= adts.size()) {
        if (adts[pos] != 0xFF || (adts[pos + 1] & 0xF0) != 0xF0) break;
        const bool crc = (adts[pos + 1] & 1) == 0;
        const std::size_t header_len = crc ? 9 : 7;
        if (pos + header_len > adts.size()) break;

        const int p = (adts[pos + 2] >> 6) & 0x03;
        const int sf = (adts[pos + 2] >> 2) & 0x0F;
        const int ch = ((adts[pos + 2] & 0x01) << 2) | ((adts[pos + 3] >> 6) & 0x03);
        const int frame_len = ((adts[pos + 3] & 0x03) << 11) | (adts[pos + 4] << 3) | (adts[pos + 5] >> 5);
        const int blocks = (adts[pos + 6] & 0x03) + 1;

        if (static_cast<std::size_t>(frame_len) <= header_len || pos + static_cast<std::size_t>(frame_len) > adts.size()) {
            break;
        }
        if (static_cast<std::size_t>(sf) >= std::size(kSampleRates) || ch == 0 || ch > 8) break;
        if (first) {
            first = false;
            profile = p;
            sf_index = sf;
            channels = ch;
        }
        frames.push_back(Frame{pos + header_len, static_cast<std::size_t>(frame_len) - header_len, blocks});
        pos += static_cast<std::size_t>(frame_len);
    }
    if (frames.empty()) return std::nullopt;

    const std::int32_t sample_rate = kSampleRates[sf_index];
    std::int64_t total_samples = 0;
    for (const Frame& f : frames) total_samples += static_cast<std::int64_t>(f.blocks) * 1024;
    if (total_samples <= 0) return std::nullopt;

    // mdat goes before moov so the chunk offset is known up front.
    Bytes body;
    for (const Frame& f : frames) {
        body.insert(body.end(), adts.begin() + static_cast<std::ptrdiff_t>(f.offset),
                    adts.begin() + static_cast<std::ptrdiff_t>(f.offset + f.length));
    }

    Bytes ftyp_payload;
    {
        BeWriter w(ftyp_payload);
        w.put_ascii("isom");
        w.put_i32(0);
        w.put_ascii("isom");
        w.put_ascii("iso2");
        w.put_ascii("mp41");
    }
    const Bytes ftyp = make_box("ftyp", ftyp_payload);
    const std::uint64_t mdat_offset = ftyp.size() + 8;

    Bytes mp4;
    mp4.reserve(ftyp.size() + 8 + body.size() + 4096);
    mp4.insert(mp4.end(), ftyp.begin(), ftyp.end());
    {
        BeWriter w(mp4);
        w.put_u32(static_cast<std::uint32_t>(8 + body.size()));
        w.put_ascii("mdat");
    }
    mp4.insert(mp4.end(), body.begin(), body.end());

    const Bytes moov = build_moov(frames, mdat_offset, static_cast<std::uint32_t>(sample_rate),
                                  total_samples, profile, sf_index, channels);
    mp4.insert(mp4.end(), moov.begin(), moov.end());
    return mp4;
}

}  // namespace microemu::media
