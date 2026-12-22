// Shared byte helpers for the media ports: byte[] -> std::vector<std::uint8_t>, the
// big-endian MP4 box writer (C# BeWriter / AdtsMp4Muxer.Box / FullBox) and the
// ASCII case-insensitive substring test used by the content-type checks.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string_view>
#include <vector>

namespace microemu::media {

using Bytes = std::vector<std::uint8_t>;

// C# IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0, ASCII letters only.
// An empty haystack never matches (the C# string.IsNullOrEmpty guard).
bool contains_ignore_case(std::string_view haystack, std::string_view needle) noexcept;

// Writes big-endian integers. Each put_* writes exactly the width in its name, which
// matches the C# BeWriter overloads (w.Write(0) is a 4-byte int, w.Write((short)x) is 2).
class BeWriter {
public:
    explicit BeWriter(Bytes& out) noexcept : out_(out) {}

    void put_u8(std::uint8_t v);
    void put_u16(std::uint16_t v);
    void put_i16(std::int16_t v);
    void put_u24(std::uint32_t v);
    void put_u32(std::uint32_t v);
    void put_i32(std::int32_t v);
    void put_bytes(const Bytes& v);
    void put_ascii(std::string_view s);
    void put_zeros(std::size_t n);

private:
    Bytes& out_;
};

// 4-character ASCII tag (C# AdtsMp4Muxer.Ascii).
Bytes ascii_bytes(std::string_view s);

// Box: 32-bit size (header included), 4-char type, payload (C# AdtsMp4Muxer.Box).
Bytes make_box(std::string_view type, const Bytes& payload);

// FullBox: Box whose payload starts with version (0) and 24-bit flags (C# FullBox).
Bytes make_full_box(std::string_view type, std::uint32_t flags, const Bytes& payload);

// MPEG-4 descriptor length: one byte below 0x80, otherwise 7-bit groups with the
// continuation bit set on all but the last byte (C# WriteDescLen).
void write_desc_len(Bytes& out, int len);

// 3x3 unity transformation matrix as written into mvhd/tkhd (C# WriteMatrix).
void put_unity_matrix(BeWriter& w);

// hdlr with handler 'soun' and name "SoundHandler" (shared by the ADTS and AMR tracks).
Bytes make_sound_hdlr();

// smhd: sound media header with zero balance (C# smhd box).
Bytes make_smhd();

// dinf -> dref -> self-contained url entry (C# dinf box).
Bytes make_dinf();

}  // namespace microemu::media
