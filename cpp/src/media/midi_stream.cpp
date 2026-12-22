#include "media/midi_stream.hpp"

#include "media/midi_synth.hpp"

#include <algorithm>
#include <array>
#include <mutex>
#include <utility>

namespace microemu::media {
namespace {

constexpr std::int64_t kHeaderBytes = static_cast<std::int64_t>(MidiPcmStream::HEADER_BYTES);
constexpr std::size_t kChunkSamples = 8192;

void put_tag(Bytes& out, const char* tag) {
    for (int i = 0; i < 4; ++i) out.push_back(static_cast<std::uint8_t>(tag[i]));
}

void put_le16(Bytes& out, std::uint16_t v) {
    out.push_back(static_cast<std::uint8_t>(v));
    out.push_back(static_cast<std::uint8_t>(v >> 8));
}

void put_le32(Bytes& out, std::uint32_t v) {
    put_le16(out, static_cast<std::uint16_t>(v));
    put_le16(out, static_cast<std::uint16_t>(v >> 16));
}

// 44-byte header for `data_bytes` of 22050 Hz, 16-bit mono PCM. Little-endian, unlike the MIDI.
Bytes wav_header(std::int64_t data_bytes) {
    Bytes h;
    h.reserve(static_cast<std::size_t>(kHeaderBytes));
    put_tag(h, "RIFF");
    put_le32(h, static_cast<std::uint32_t>(36 + data_bytes));
    put_tag(h, "WAVE");
    put_tag(h, "fmt ");
    put_le32(h, 16);
    put_le16(h, 1);  // PCM
    put_le16(h, 1);  // mono
    put_le32(h, static_cast<std::uint32_t>(ToneSynth::SAMPLE_RATE));
    put_le32(h, static_cast<std::uint32_t>(ToneSynth::SAMPLE_RATE) * 2u);
    put_le16(h, 2);   // block align
    put_le16(h, 16);  // bits per sample
    put_tag(h, "data");
    put_le32(h, static_cast<std::uint32_t>(data_bytes));
    return h;
}

}  // namespace

// Rendered state shared by a stream and its clones (C# _renderer, _cache, _sync).
struct MidiPcmStream::Shared {
    Shared(const Bytes& midi, int max_seconds) : renderer(midi, max_seconds) {}

    MidiRenderer renderer;
    Bytes cache;  // header followed by the PCM rendered so far
    std::mutex mutex;
};

MidiPcmStream::MidiPcmStream(const Bytes& midi, int max_seconds)
    : shared_(std::make_shared<Shared>(midi, max_seconds)) {
    shared_->cache = wav_header(shared_->renderer.total_samples() * 2);
}

MidiPcmStream::MidiPcmStream(std::shared_ptr<Shared> shared, std::uint64_t position) noexcept
    : shared_(std::move(shared)), position_(position) {}

std::uint64_t MidiPcmStream::size() const noexcept {
    return static_cast<std::uint64_t>(kHeaderBytes + shared_->renderer.total_samples() * 2);
}

void MidiPcmStream::seek(std::uint64_t position) noexcept {
    position_ = std::min(position, size());
}

MidiPcmStream MidiPcmStream::clone_at(std::uint64_t position) const {
    return MidiPcmStream(shared_, position);
}

Bytes MidiPcmStream::read(std::size_t count) {
    const std::uint64_t total = size();
    const std::uint64_t remaining = position_ < total ? total - position_ : 0;
    const auto want = static_cast<std::size_t>(std::min<std::uint64_t>(count, remaining));
    if (want == 0) return {};

    Shared& s = *shared_;
    std::lock_guard<std::mutex> lock(s.mutex);

    // Render just far enough to cover the request. Rendering continues from where the
    // previous call stopped, so forward reads stay linear.
    {
        const std::int64_t end_byte = static_cast<std::int64_t>(position_ + want);
        std::int64_t target = (end_byte - kHeaderBytes) / 2;
        target = std::clamp<std::int64_t>(target, 0, s.renderer.total_samples());
        std::int64_t generated = std::max<std::int64_t>(
            0, (static_cast<std::int64_t>(s.cache.size()) - kHeaderBytes) / 2);

        std::array<std::int16_t, kChunkSamples> chunk{};
        while (generated < target) {
            const auto request = static_cast<std::size_t>(
                std::min<std::int64_t>(static_cast<std::int64_t>(kChunkSamples), target - generated));
            const std::size_t n = s.renderer.render_next(chunk.data(), request);
            if (n == 0) break;
            for (std::size_t i = 0; i < n; ++i) put_le16(s.cache, static_cast<std::uint16_t>(chunk[i]));
            generated += static_cast<std::int64_t>(n);
        }
    }

    Bytes out;
    if (position_ < s.cache.size()) {
        const auto start = static_cast<std::size_t>(position_);
        const std::size_t avail = std::min(want, s.cache.size() - start);
        out.assign(s.cache.begin() + static_cast<std::ptrdiff_t>(start),
                   s.cache.begin() + static_cast<std::ptrdiff_t>(start + avail));
    }
    position_ += out.size();
    return out;
}

}  // namespace microemu::media
