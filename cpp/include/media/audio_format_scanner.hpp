// Port of uwp-template/Media/AudioFormatScanner.cs: sniffs the real audio format from
// the bytes, because J2ME games often label every stream "audio/midi".
#pragma once

#include "media/media_common.hpp"

#include <cstddef>
#include <string_view>

namespace microemu::media {

enum class AudioKind {
    Unknown,
    Wav,
    Mp3,
    Midi,     // Standard MIDI File (MThd)
    RawMidi,  // bare MIDI event stream, no MThd/MTrk header
    ToneSeq,
    Vorbis,
    Amr,
    Adts,
    Mp4,      // ISO Base Media / MP4 / M4A container (ftyp)
    Pcm,      // headerless 16-bit PCM
};

struct ScanResult {
    AudioKind kind = AudioKind::Unknown;
    // Byte position where the detected payload starts (non-zero when a vendor prefix
    // precedes a magic signature).
    std::size_t offset = 0;
};

struct AudioFormatScanner {
    // content_type may be empty. Mirrors C# Scan(data, contentType, out offset).
    static ScanResult scan(const Bytes& data, std::string_view content_type);
    static std::string_view name(AudioKind kind) noexcept;
};

}  // namespace microemu::media
