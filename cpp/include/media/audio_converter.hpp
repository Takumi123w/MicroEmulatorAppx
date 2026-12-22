// Port of uwp-template/Media/AudioConverter.cs: converts J2ME audio into a format the
// UWP MediaElement can play (PCM WAV for tone sequences, MIDI, AMR and Vorbis; AAC in
// MP4 for raw ADTS). Nothing here depends on a platform API.
#pragma once

#include "media/media_common.hpp"

#include <cstdint>
#include <optional>
#include <string_view>
#include <vector>

namespace microemu::media {

inline constexpr std::string_view MIME_WAV = "audio/wav";
inline constexpr std::string_view MIME_MP3 = "audio/mpeg";
inline constexpr std::string_view MIME_MP4 = "audio/mp4";

struct AudioConversionResult {
    Bytes bytes;
    std::string_view mime;
    std::string_view format;
};

struct AudioConverter {
    // Returns std::nullopt when the bytes should be handed to the platform unchanged
    // (the C# null return).
    static std::optional<AudioConversionResult> convert(const Bytes& data, std::string_view detected_mime,
                                                        std::string_view requested_content_type);

    static bool is_wav(const Bytes& d);
    static bool is_mp3(const Bytes& d);

    // Interleaved 16-bit PCM as a canonical WAV. nullopt for empty input or bad rate/channels.
    static std::optional<Bytes> pcm_to_wav(const std::vector<std::int16_t>& pcm, int sample_rate, int channels);
};

}  // namespace microemu::media
