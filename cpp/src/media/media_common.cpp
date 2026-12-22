#include "media/media_common.hpp"

namespace microemu::media {
namespace {

char ascii_lower(char c) noexcept {
    return (c >= 'A' && c <= 'Z') ? static_cast<char>(c - 'A' + 'a') : c;
}

}  // namespace

bool contains_ignore_case(std::string_view haystack, std::string_view needle) noexcept {
    if (haystack.empty()) return false;
    if (needle.size() > haystack.size()) return false;
    for (std::size_t i = 0; i + needle.size() <= haystack.size(); ++i) {
        std::size_t j = 0;
        while (j < needle.size() && ascii_lower(haystack[i + j]) == ascii_lower(needle[j])) ++j;
        if (j == needle.size()) return true;
    }
    return false;
}

void BeWriter::put_u8(std::uint8_t v) { out_.push_back(v); }

void BeWriter::put_u16(std::uint16_t v) {
    out_.push_back(static_cast<std::uint8_t>(v >> 8));
    out_.push_back(static_cast<std::uint8_t>(v));
}

void BeWriter::put_i16(std::int16_t v) { put_u16(static_cast<std::uint16_t>(v)); }

void BeWriter::put_u24(std::uint32_t v) {
    out_.push_back(static_cast<std::uint8_t>(v >> 16));
    out_.push_back(static_cast<std::uint8_t>(v >> 8));
    out_.push_back(static_cast<std::uint8_t>(v));
}

void BeWriter::put_u32(std::uint32_t v) {
    out_.push_back(static_cast<std::uint8_t>(v >> 24));
    out_.push_back(static_cast<std::uint8_t>(v >> 16));
    out_.push_back(static_cast<std::uint8_t>(v >> 8));
    out_.push_back(static_cast<std::uint8_t>(v));
}

void BeWriter::put_i32(std::int32_t v) { put_u32(static_cast<std::uint32_t>(v)); }

void BeWriter::put_bytes(const Bytes& v) { out_.insert(out_.end(), v.begin(), v.end()); }

void BeWriter::put_ascii(std::string_view s) {
    for (char c : s) out_.push_back(static_cast<std::uint8_t>(c));
}

void BeWriter::put_zeros(std::size_t n) {
    out_.insert(out_.end(), n, static_cast<std::uint8_t>(0));
}

Bytes ascii_bytes(std::string_view s) {
    Bytes out;
    out.reserve(s.size());
    for (char c : s) out.push_back(static_cast<std::uint8_t>(c));
    return out;
}

Bytes make_box(std::string_view type, const Bytes& payload) {
    Bytes out;
    out.reserve(payload.size() + 8);
    BeWriter w(out);
    w.put_u32(static_cast<std::uint32_t>(payload.size() + 8));
    w.put_ascii(type);
    w.put_bytes(payload);
    return out;
}

Bytes make_full_box(std::string_view type, std::uint32_t flags, const Bytes& payload) {
    Bytes body;
    body.reserve(payload.size() + 4);
    BeWriter w(body);
    w.put_u8(0);  // version
    w.put_u8(static_cast<std::uint8_t>((flags >> 16) & 0xFFu));
    w.put_u8(static_cast<std::uint8_t>((flags >> 8) & 0xFFu));
    w.put_u8(static_cast<std::uint8_t>(flags & 0xFFu));
    w.put_bytes(payload);
    return make_box(type, body);
}

void write_desc_len(Bytes& out, int len) {
    if (len < 0) len = 0;
    if (len < 0x80) {
        out.push_back(static_cast<std::uint8_t>(len));
        return;
    }
    // Collect 7-bit groups most-significant first, as the C# List.Insert(0, ...) loop does.
    Bytes groups;
    auto v = static_cast<std::uint32_t>(len);
    while (v > 0) {
        groups.insert(groups.begin(), static_cast<std::uint8_t>(v & 0x7Fu));
        v >>= 7;
    }
    for (std::size_t i = 0; i + 1 < groups.size(); ++i) {
        out.push_back(static_cast<std::uint8_t>(0x80u | groups[i]));
    }
    out.push_back(groups.back());
}

void put_unity_matrix(BeWriter& w) {
    w.put_i32(0x00010000);
    w.put_i32(0);
    w.put_i32(0);
    w.put_i32(0);
    w.put_i32(0x00010000);
    w.put_i32(0);
    w.put_i32(0);
    w.put_i32(0);
    w.put_i32(0x40000000);
}

Bytes make_sound_hdlr() {
    Bytes p;
    BeWriter w(p);
    w.put_i32(0);
    w.put_ascii("soun");
    w.put_i32(0);
    w.put_i32(0);
    w.put_i32(0);
    w.put_ascii("SoundHandler");
    w.put_u8(0);
    return make_full_box("hdlr", 0, p);
}

Bytes make_smhd() {
    Bytes p;
    BeWriter w(p);
    w.put_i16(0);
    w.put_i16(0);
    return make_full_box("smhd", 0, p);
}

Bytes make_dinf() {
    const Bytes url = make_full_box("url ", 1, Bytes{});
    Bytes dref_payload;
    BeWriter w(dref_payload);
    w.put_i32(1);
    w.put_bytes(url);
    return make_box("dinf", make_full_box("dref", 0, dref_payload));
}

}  // namespace microemu::media
