// Port of uwp-template/Media/Amr3gpMuxer.cs: wraps raw AMR-NB (#!AMR streams) in a 3GP
// container with a 'samr' sample entry. Encoded speech is copied verbatim.
#pragma once

#include "media/media_common.hpp"

#include <optional>
#include <string_view>

namespace microemu::media {

struct Amr3gpMuxer {
    static bool is_amr(const Bytes& data, std::string_view content_type);

    // Returns std::nullopt where the C# returns null (no valid AMR-NB frame).
    // Throws std::runtime_error if the copy pass runs past the input, which the C#
    // reports as an ArgumentException. That happens only when the input begins with
    // '#' but lacks the full "#!AMR\n" magic.
    static std::optional<Bytes> wrap(const Bytes& amr);
};

}  // namespace microemu::media
