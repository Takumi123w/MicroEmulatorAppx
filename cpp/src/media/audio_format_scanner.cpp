#include "media/audio_format_scanner.hpp"

#include <algorithm>

namespace microemu::media {
namespace {

ScanResult at(AudioKind kind, std::size_t offset) noexcept { return ScanResult{kind, offset}; }

}  // namespace

ScanResult AudioFormatScanner::scan(const Bytes& data, std::string_view content_type) {
    if (data.empty()) return at(AudioKind::Unknown, 0);

    // Magic signatures, allowing a small vendor prefix (search the first 8 KiB).
    const std::size_t limit = std::min<std::size_t>(data.size(), 8192);
    for (std::size_t i = 0; i + 4 <= limit; ++i) {
        if (data[i] == 'M' && data[i + 1] == 'T' && data[i + 2] == 'h' && data[i + 3] == 'd') {
            return at(AudioKind::Midi, i);
        }
        if (data[i] == 'O' && data[i + 1] == 'g' && data[i + 2] == 'g' && data[i + 3] == 'S') {
            return at(AudioKind::Vorbis, i);
        }
        if (data[i] == 'R' && data[i + 1] == 'I' && data[i + 2] == 'F' && data[i + 3] == 'F' &&
            i + 12 <= data.size() && data[i + 8] == 'W' && data[i + 9] == 'A' &&
            data[i + 10] == 'V' && data[i + 11] == 'E') {
            return at(AudioKind::Wav, i);
        }
        if (i + 6 <= data.size() && data[i] == '#' && data[i + 1] == '!' && data[i + 2] == 'A' &&
            data[i + 3] == 'M' && data[i + 4] == 'R' && data[i + 5] == '\n') {
            return at(AudioKind::Amr, i);
        }
    }

    const std::uint8_t b0 = data[0];
    const std::uint8_t b1 = data.size() > 1 ? data[1] : 0;
    if (data.size() >= 8 && data[4] == 'f' && data[5] == 't' && data[6] == 'y' && data[7] == 'p') {
        return at(AudioKind::Mp4, 0);
    }
    if (b0 == 0xFE && b1 == 0x01) return at(AudioKind::ToneSeq, 0);
    if (b0 == 0xFF && (b1 & 0xF6) == 0xF0) return at(AudioKind::Adts, 0);
    if (b0 == 0xFF && (b1 & 0xE0) == 0xE0 && (b1 & 0x06) != 0) return at(AudioKind::Mp3, 0);
    if (data.size() >= 3 && data[0] == 'I' && data[1] == 'D' && data[2] == '3') {
        return at(AudioKind::Mp3, 0);
    }

    // No magic found: fall back to the declared type. Raw kinds let callers try
    // headerless decoding instead of assuming a complete file.
    if (contains_ignore_case(content_type, "tone-seq")) return at(AudioKind::ToneSeq, 0);
    if (contains_ignore_case(content_type, "midi") || contains_ignore_case(content_type, "/mid")) {
        return at(AudioKind::RawMidi, 0);
    }
    // Kept from the C# source: a "wav"/"wave" hint maps to Pcm, not Wav.
    if (contains_ignore_case(content_type, "wav") || contains_ignore_case(content_type, "wave")) {
        return at(AudioKind::Pcm, 0);
    }
    if (contains_ignore_case(content_type, "amr")) return at(AudioKind::Amr, 0);
    if (contains_ignore_case(content_type, "ogg") || contains_ignore_case(content_type, "vorbis")) {
        return at(AudioKind::Unknown, 0);
    }
    if (contains_ignore_case(content_type, "aac") || contains_ignore_case(content_type, "adts")) {
        return at(AudioKind::Adts, 0);
    }
    if (contains_ignore_case(content_type, "pcm")) return at(AudioKind::Pcm, 0);
    return at(AudioKind::Unknown, 0);
}

std::string_view AudioFormatScanner::name(AudioKind kind) noexcept {
    switch (kind) {
        case AudioKind::Wav: return "wav";
        case AudioKind::Mp3: return "mp3";
        case AudioKind::Midi: return "midi";
        case AudioKind::RawMidi: return "raw-midi";
        case AudioKind::ToneSeq: return "tone-seq";
        case AudioKind::Vorbis: return "vorbis";
        case AudioKind::Amr: return "amr";
        case AudioKind::Adts: return "aac";
        case AudioKind::Mp4: return "mp4";
        case AudioKind::Pcm: return "pcm";
        default: return "unknown";
    }
}

}  // namespace microemu::media
