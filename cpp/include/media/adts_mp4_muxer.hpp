// Port of uwp-template/Media/AdtsMp4Muxer.cs: wraps raw ADTS AAC in an MP4 container.
// AAC packets are copied verbatim (no re-encoding).
#pragma once

#include "media/media_common.hpp"

#include <optional>
#include <string_view>

namespace microemu::media {

struct AdtsMp4Muxer {
    static bool is_adts(const Bytes& data, std::string_view content_type);

    // Returns std::nullopt where the C# returns null (too short, no valid frame).
    static std::optional<Bytes> wrap(const Bytes& adts);
};

}  // namespace microemu::media
