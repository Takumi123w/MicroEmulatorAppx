#include "media/wav_writer.hpp"

#include <string_view>

namespace microemu::media {
namespace {

void put_tag(Bytes& out, std::string_view tag) {
    for (char c : tag) out.push_back(static_cast<std::uint8_t>(c));
}

void put_le16(Bytes& out, std::uint16_t v) {
    out.push_back(static_cast<std::uint8_t>(v));
    out.push_back(static_cast<std::uint8_t>(v >> 8));
}

void put_le32(Bytes& out, std::uint32_t v) {
    out.push_back(static_cast<std::uint8_t>(v));
    out.push_back(static_cast<std::uint8_t>(v >> 8));
    out.push_back(static_cast<std::uint8_t>(v >> 16));
    out.push_back(static_cast<std::uint8_t>(v >> 24));
}

}  // namespace

Bytes build_pcm16_wav(const std::int16_t* samples, std::size_t count,
                      std::int32_t sample_rate, std::int32_t channels) {
    const auto ch = static_cast<std::uint32_t>(channels);
    const auto rate = static_cast<std::uint32_t>(sample_rate);
    const auto data_bytes = static_cast<std::uint32_t>(count) * 2u;

    Bytes out;
    out.reserve(44 + static_cast<std::size_t>(data_bytes));
    put_tag(out, "RIFF");
    put_le32(out, 36u + data_bytes);
    put_tag(out, "WAVE");
    put_tag(out, "fmt ");
    put_le32(out, 16);                                   // PCM chunk size
    put_le16(out, 1);                                    // PCM format
    put_le16(out, static_cast<std::uint16_t>(ch));       // channels
    put_le32(out, rate);                                 // sample rate
    put_le32(out, rate * ch * 2u);                       // byte rate
    put_le16(out, static_cast<std::uint16_t>(ch * 2u));  // block align
    put_le16(out, 16);                                   // bits per sample
    put_tag(out, "data");
    put_le32(out, data_bytes);
    for (std::size_t i = 0; i < count; ++i) {
        put_le16(out, static_cast<std::uint16_t>(samples[i]));
    }
    return out;
}

}  // namespace microemu::media
