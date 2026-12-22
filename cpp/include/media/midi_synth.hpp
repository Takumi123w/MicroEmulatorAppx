// Port of uwp-template/Media/MidiSynth.cs: Standard MIDI File (SMF) and JSR-135 tone
// sequence synthesis to 22050 Hz, 16-bit mono WAV.
#pragma once

#include "media/media_common.hpp"

#include <array>
#include <cstddef>
#include <cstdint>
#include <optional>
#include <string_view>
#include <vector>

namespace microemu::media {

// C# ToneSynth: single tones and the shared WAV wrapper.
struct ToneSynth {
    static constexpr std::int32_t SAMPLE_RATE = 22050;

    static std::optional<Bytes> build_tone_wav(int note, int duration_ms, int volume);
    static std::optional<Bytes> build_freq_wav(double freq, int duration_ms, int volume);
    static Bytes wrap_pcm16_mono_wav(const std::int16_t* pcm, std::size_t count, std::int32_t sample_rate);
};

// C# ToneSeqSynth: renders JSR-135 ToneControl sequences (audio/x-tone-seq).
struct ToneSeqSynth {
    static bool is_tone_sequence(const Bytes& data, std::string_view content_type);
    static std::optional<Bytes> convert_to_wav(const Bytes& seq, int max_seconds = 60);
};

namespace detail {

inline constexpr std::size_t MAX_VOICES = 16;

enum class MidiEvKind : std::uint8_t { NoteOn, NoteOff, Tempo, AllNotesOff };

struct MidiEv {
    std::int64_t tick = 0;
    int order = 0;
    MidiEvKind kind = MidiEvKind::NoteOn;
    int channel = 0;
    int note = 0;
    int velocity = 0;
    int tempo_us = 0;
};

struct Voice {
    bool active = false;
    bool releasing = false;
    int channel = 0;
    int note = 0;
    float phase = 0.0f;
    float phase_inc = 0.0f;
    float amp = 0.0f;
    float env = 0.0f;
    bool is_drum = false;
};

}  // namespace detail

// C# MidiSynth.MidiRenderer: parses an SMF once, then renders PCM on demand.
// ConvertToWav and the streaming MidiStream both use it, so the output is identical.
class MidiRenderer {
public:
    // Never throws for malformed input: the result is simply empty (total_samples() == 0).
    explicit MidiRenderer(const Bytes& midi, int max_seconds = 90);

    std::int64_t total_samples() const noexcept { return total_samples_; }

    void reset() noexcept;

    // Writes up to count mono samples to dest and returns how many were written.
    std::size_t render_next(std::int16_t* dest, std::size_t count);

private:
    std::vector<detail::MidiEv> events_;
    std::vector<std::int64_t> ev_sample_;
    std::array<detail::Voice, detail::MAX_VOICES> voices_{};
    std::size_t ev_idx_ = 0;
    std::int64_t sample_ = 0;
    std::uint32_t rng_ = 0x12345678u;
    std::int64_t total_samples_ = 0;
};

// C# MidiSynth: SMF to WAV, plus headless (bare event stream) handling.
struct MidiSynth {
    static bool is_midi(const Bytes& data, std::string_view content_type);
    static std::optional<Bytes> convert_to_wav(const Bytes& midi, int max_seconds = 90);

    // Wraps a bare MIDI event stream starting at offset in a minimal format-0 SMF.
    static std::optional<Bytes> wrap_headless_smf(const Bytes& events, std::int64_t offset);
    static std::optional<Bytes> convert_headless_to_wav(const Bytes& events, std::int64_t offset,
                                                        int max_seconds = 90);
};

}  // namespace microemu::media
