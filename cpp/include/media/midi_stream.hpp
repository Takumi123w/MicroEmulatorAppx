// Platform-neutral core of uwp-template/Media/MidiStream.cs. The C# class is an
// IRandomAccessStream over an on-demand MIDI render; this class keeps the same bytes
// (a 44-byte WAV header, then PCM rendered as it is read). The WinRT/IBuffer binding
// belongs to the UWP layer and calls read_at() / size().
#pragma once

#include "media/media_common.hpp"

#include <cstddef>
#include <cstdint>
#include <memory>

namespace microemu::media {

class MidiPcmStream {
public:
    static constexpr std::size_t HEADER_BYTES = 44;

    // max_seconds caps the rendered length, as in the C# constructor.
    MidiPcmStream(const Bytes& midi, int max_seconds);

    // Total byte length of the WAV: header plus 16-bit mono PCM.
    std::uint64_t size() const noexcept;

    std::uint64_t position() const noexcept { return position_; }
    void seek(std::uint64_t position) noexcept;  // clamps to size()

    // Reads up to count bytes at the current position and advances it (C# ReadAsync).
    Bytes read(std::size_t count);

    // A stream that shares the rendered cache, positioned at `position`
    // (C# GetInputStreamAt / CloneStream).
    MidiPcmStream clone_at(std::uint64_t position) const;

private:
    struct Shared;
    MidiPcmStream(std::shared_ptr<Shared> shared, std::uint64_t position) noexcept;

    std::shared_ptr<Shared> shared_;
    std::uint64_t position_ = 0;
};

}  // namespace microemu::media
