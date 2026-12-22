#include "media/midi_synth.hpp"

#include "media/wav_writer.hpp"

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <limits>
#include <map>
#include <utility>

namespace microemu::media {
namespace {

// Same double literal as C# Math.PI.
constexpr double kPi = 3.14159265358979323846;

// sbyte view of a MIDI/tone byte (C# (sbyte)seq[i]).
std::int8_t as_sbyte(std::uint8_t b) noexcept { return static_cast<std::int8_t>(b); }

// Tone-sequence command codes (JSR-135 ToneControl), as signed bytes.
constexpr std::int8_t SILENCE = -1;
constexpr std::int8_t VERSION = -2;
constexpr std::int8_t TEMPO = -3;
constexpr std::int8_t RESOLUTION = -4;
constexpr std::int8_t BLOCK_START = -5;
constexpr std::int8_t BLOCK_END = -6;
constexpr std::int8_t PLAY_BLOCK = -7;
constexpr std::int8_t SET_VOLUME = -8;
constexpr std::int8_t REPEAT = -9;

// Tone sequence events: { note (-1 = rest), duration_ms, volume }.
using ToneEvent = std::array<int, 3>;

// Sample count for a duration in ms at the synth rate, at least one sample.
int samples_for_ms(int ms) noexcept {
    return std::max(1, static_cast<int>(static_cast<std::int64_t>(ToneSynth::SAMPLE_RATE) * ms / 1000));
}

// Duration of one tone-sequence unit at the current tempo and resolution.
int unit_ms(int dur, int tempo, int resolution) noexcept {
    return std::max(1, (60000 * dur) / (std::max(1, tempo) * std::max(1, resolution)));
}

// Plays a REPEAT command whose count byte is `val` (already consumed); i points at the
// note byte. The note repeats `count` times at the given duration.
void emit_repeat(const Bytes& seq, std::size_t& i, std::int8_t val, int tempo, int resolution, int volume,
                 std::vector<ToneEvent>& events, int& total_ms, int max_ms) {
    const int count = std::max(1, std::min(64, static_cast<int>(val)));
    const int r_note = as_sbyte(seq[i++]);
    const int r_dur = std::max(1, static_cast<int>(as_sbyte(seq[i++])));
    const int ms = unit_ms(r_dur, tempo, resolution);
    for (int r = 0; r < count && total_ms < max_ms; ++r) {
        events.push_back(ToneEvent{r_note, ms, volume});
        total_ms += ms;
    }
}

// Walks a block body (from start) until its matching BLOCK_END, as the C# EmitRange does.
void emit_range(const Bytes& seq, std::size_t start, int block_id, int& tempo, int& resolution,
                int& volume, std::vector<ToneEvent>& events, int& total_ms, int max_ms) {
    std::size_t i = start;
    while (i + 1 < seq.size() && total_ms < max_ms) {
        const std::int8_t cmd = as_sbyte(seq[i++]);
        const std::int8_t val = as_sbyte(seq[i++]);
        if (cmd == BLOCK_END && val == block_id) break;
        if (cmd == TEMPO && val >= 5) {
            tempo = val;
        } else if (cmd == RESOLUTION && val >= 1) {
            resolution = val;
        } else if (cmd == SET_VOLUME) {
            volume = std::max(0, std::min(100, static_cast<int>(val)));
        } else if (cmd == REPEAT && i + 1 < seq.size()) {
            emit_repeat(seq, i, val, tempo, resolution, volume, events, total_ms, max_ms);
        } else if (cmd >= SILENCE) {
            const int ms = unit_ms(std::max(1, static_cast<int>(val)), tempo, resolution);
            events.push_back(ToneEvent{static_cast<int>(cmd), ms, volume});
            total_ms += ms;
        }
    }
}

// --- Standard MIDI File parsing -------------------------------------------------------

std::uint8_t at(const Bytes& d, std::int64_t i) noexcept { return d[static_cast<std::size_t>(i)]; }

bool is_mthd(const Bytes& d) noexcept {
    return at(d, 0) == 'M' && at(d, 1) == 'T' && at(d, 2) == 'h' && at(d, 3) == 'd';
}

bool is_mtrk(const Bytes& d, std::int64_t pos) noexcept {
    return at(d, pos) == 'M' && at(d, pos + 1) == 'T' && at(d, pos + 2) == 'r' && at(d, pos + 3) == 'k';
}

int read_be16(const Bytes& d, std::int64_t off) noexcept {
    return (at(d, off) << 8) | at(d, off + 1);
}

// Signed like the C# int: a high bit set yields a negative value.
std::int32_t read_be32(const Bytes& d, std::int64_t off) noexcept {
    const auto v = (static_cast<std::uint32_t>(at(d, off)) << 24) |
                   (static_cast<std::uint32_t>(at(d, off + 1)) << 16) |
                   (static_cast<std::uint32_t>(at(d, off + 2)) << 8) |
                   static_cast<std::uint32_t>(at(d, off + 3));
    return static_cast<std::int32_t>(v);
}

// Variable-length quantity: up to four bytes, 7 bits each.
std::int32_t read_vlq(const Bytes& d, std::int64_t& pos, std::int64_t end) noexcept {
    std::uint32_t val = 0;
    for (int i = 0; i < 4 && pos < end; ++i) {
        const std::uint8_t b = at(d, pos++);
        val = (val << 7) | (b & 0x7Fu);
        if ((b & 0x80) == 0) break;
    }
    return static_cast<std::int32_t>(val);
}

detail::MidiEv make_event(std::int64_t tick, int& order, detail::MidiEvKind kind) {
    detail::MidiEv ev;
    ev.tick = tick;
    ev.order = order++;
    ev.kind = kind;
    return ev;
}

void parse_track(const Bytes& data, std::int64_t pos, std::int64_t end,
                 std::vector<detail::MidiEv>& events, int& order) {
    using detail::MidiEvKind;
    std::int64_t tick = 0;
    int running_status = 0;
    while (pos < end) {
        tick += read_vlq(data, pos, end);
        if (pos >= end) break;

        int status = at(data, pos);
        if ((status & 0x80) != 0) {
            pos++;
            if (status < 0xF0) running_status = status;  // system messages do not set running status
        } else {
            if (running_status == 0) break;
            status = running_status;
        }

        if (status == 0xFF) {  // meta event
            if (pos >= end) break;
            const int meta_type = at(data, pos++);
            const int len = read_vlq(data, pos, end);
            if (meta_type == 0x2F) break;  // end of track
            if (meta_type == 0x51 && len >= 3 && pos + 3 <= end) {
                detail::MidiEv ev = make_event(tick, order, MidiEvKind::Tempo);
                ev.tempo_us = (at(data, pos) << 16) | (at(data, pos + 1) << 8) | at(data, pos + 2);
                events.push_back(ev);
            }
            pos = std::min(end, pos + len);
        } else if (status == 0xF0 || status == 0xF7) {  // sysex: skip the payload
            const int len = read_vlq(data, pos, end);
            pos = std::min(end, pos + len);
        } else {
            const int cmd = status & 0xF0;
            const int ch = status & 0x0F;
            if (cmd == 0xC0 || cmd == 0xD0) {  // one data byte
                if (pos < end) pos++;
            } else {
                if (pos + 1 >= end) break;
                const int d1 = at(data, pos++);
                const int d2 = at(data, pos++);
                if (cmd == 0x90) {
                    detail::MidiEv ev = make_event(tick, order,
                                                   d2 > 0 ? MidiEvKind::NoteOn : MidiEvKind::NoteOff);
                    ev.channel = ch;
                    ev.note = d1;
                    ev.velocity = d2;
                    events.push_back(ev);
                } else if (cmd == 0x80) {
                    detail::MidiEv ev = make_event(tick, order, MidiEvKind::NoteOff);
                    ev.channel = ch;
                    ev.note = d1;
                    ev.velocity = d2;
                    events.push_back(ev);
                } else if (cmd == 0xB0 && (d1 == 120 || d1 == 123)) {  // all sound / notes off
                    detail::MidiEv ev = make_event(tick, order, MidiEvKind::AllNotesOff);
                    ev.channel = ch;
                    events.push_back(ev);
                }
            }
        }
    }
}

// --- Synthesis ------------------------------------------------------------------------

std::int16_t soft_clip_sample(float mix) noexcept {
    const float clipped = mix / (1.0f + (mix >= 0.0f ? mix : -mix));
    const int out_sample = static_cast<int>(clipped * 28000.0f);
    if (out_sample > 32767) return 32767;
    if (out_sample < -32768) return -32768;
    return static_cast<std::int16_t>(out_sample);
}

void alloc_voice(std::array<detail::Voice, detail::MAX_VOICES>& voices, int channel, int note, int velocity) {
    int slot = -1;
    float min_env = std::numeric_limits<float>::max();
    for (std::size_t i = 0; i < voices.size(); ++i) {
        if (!voices[i].active) { slot = static_cast<int>(i); break; }
        if (voices[i].channel == channel && voices[i].note == note) { slot = static_cast<int>(i); break; }
        if (voices[i].env < min_env) {
            min_env = voices[i].env;
            slot = static_cast<int>(i);
        }
    }
    if (slot < 0) slot = 0;

    const bool is_drum = (channel == 9);
    const float freq = is_drum ? 110.0f : static_cast<float>(440.0 * std::pow(2.0, (note - 69) / 12.0));
    detail::Voice v;
    v.active = true;
    v.releasing = false;
    v.channel = channel;
    v.note = note;
    v.phase = 0.0f;
    v.phase_inc = static_cast<float>(2.0 * kPi) * freq / static_cast<float>(ToneSynth::SAMPLE_RATE);
    v.amp = (static_cast<float>(velocity) / 127.0f) * 0.24f;
    v.env = 1.0f;
    v.is_drum = is_drum;
    voices[static_cast<std::size_t>(slot)] = v;
}

void release_voice(std::array<detail::Voice, detail::MAX_VOICES>& voices, int channel, int note) {
    for (auto& v : voices) {
        if (v.active && v.channel == channel && v.note == note) v.releasing = true;
    }
}

// Applies the events due at the current sample (note on/off, all notes off).
void apply_event(std::array<detail::Voice, detail::MAX_VOICES>& voices, const detail::MidiEv& ev) {
    using detail::MidiEvKind;
    if (ev.kind == MidiEvKind::NoteOn && ev.velocity > 0) {
        alloc_voice(voices, ev.channel, ev.note, ev.velocity);
    } else if (ev.kind == MidiEvKind::NoteOff || (ev.kind == MidiEvKind::NoteOn && ev.velocity == 0)) {
        release_voice(voices, ev.channel, ev.note);
    } else if (ev.kind == MidiEvKind::AllNotesOff) {
        for (auto& v : voices) {
            if (v.active && v.channel == ev.channel) v.releasing = true;
        }
    }
}

// Advances every voice by one sample and returns the summed mix. The float operation
// order matches the C# so the rounding (and therefore the PCM) is identical.
float mix_voices(std::array<detail::Voice, detail::MAX_VOICES>& voices, std::uint32_t& rng) {
    float mix = 0.0f;
    for (auto& v : voices) {
        if (!v.active) continue;
        if (v.releasing) {
            v.env -= 0.0025f;
            if (v.env <= 0.0f) {
                v.active = false;
                continue;
            }
        } else {
            // Gentle decay so stuck sustained notes fade out.
            v.env *= v.is_drum ? 0.9985f : 0.99993f;
            if (v.env < 0.002f) {
                v.active = false;
                continue;
            }
        }

        float sample_val;
        if (v.is_drum) {
            rng = rng * 1664525u + 1013904223u;
            const float noise = (static_cast<float>(rng >> 16) / 32768.0f) - 1.0f;
            const float thump = static_cast<float>(std::sin(static_cast<double>(v.phase)));
            v.phase += v.phase_inc;
            sample_val = (v.note < 42 ? thump * 0.75f + noise * 0.25f : noise * 0.65f);
        } else {
            const float p = v.phase;
            v.phase += v.phase_inc;
            sample_val = static_cast<float>(std::sin(static_cast<double>(p))) * 0.72f +
                         static_cast<float>(std::sin(static_cast<double>(p * 2.0f))) * 0.20f +
                         static_cast<float>(std::sin(static_cast<double>(p * 3.0f))) * 0.08f;
        }
        mix += sample_val * v.amp * v.env;
    }
    return mix;
}

}  // namespace

// --- ToneSynth ------------------------------------------------------------------------

std::optional<Bytes> ToneSynth::build_tone_wav(int note, int duration_ms, int volume) {
    const double freq = 440.0 * std::pow(2.0, (note - 69) / 12.0);
    return build_freq_wav(freq, duration_ms, volume);
}

std::optional<Bytes> ToneSynth::build_freq_wav(double freq, int duration_ms, int volume) {
    if (duration_ms <= 0 || freq <= 0) return std::nullopt;
    const int clamped_ms = std::min(duration_ms, 10000);
    const int sample_count = samples_for_ms(clamped_ms);
    const double amp = static_cast<double>(std::max(0, std::min(100, volume))) / 100.0 * 0.45;
    const int fade_samples = std::min(sample_count / 4, SAMPLE_RATE / 200);  // ~5 ms fade

    std::vector<std::int16_t> pcm(static_cast<std::size_t>(sample_count));
    const double phase_step = 2.0 * kPi * freq / SAMPLE_RATE;
    for (int i = 0; i < sample_count; ++i) {
        double env = 1.0;
        if (fade_samples > 0) {
            if (i < fade_samples) {
                env = static_cast<double>(i) / fade_samples;
            } else if (i > sample_count - fade_samples) {
                env = static_cast<double>(sample_count - i) / fade_samples;
            }
        }
        const double s = std::sin(i * phase_step) * 0.8 + std::sin(i * phase_step * 2.0) * 0.2;
        int v = static_cast<int>(s * amp * env * 32767.0);
        if (v > 32767) {
            v = 32767;
        } else if (v < -32768) {
            v = -32768;
        }
        pcm[static_cast<std::size_t>(i)] = static_cast<std::int16_t>(v);
    }
    return wrap_pcm16_mono_wav(pcm.data(), pcm.size(), SAMPLE_RATE);
}

Bytes ToneSynth::wrap_pcm16_mono_wav(const std::int16_t* pcm, std::size_t count, std::int32_t sample_rate) {
    return build_pcm16_wav(pcm, count, sample_rate, 1);
}

// --- ToneSeqSynth ---------------------------------------------------------------------

bool ToneSeqSynth::is_tone_sequence(const Bytes& data, std::string_view content_type) {
    if (contains_ignore_case(content_type, "tone-seq")) return true;
    if (data.size() >= 2 && as_sbyte(data[0]) == VERSION && data[1] == 1) return true;
    return false;
}

std::optional<Bytes> ToneSeqSynth::convert_to_wav(const Bytes& seq, int max_seconds) {
    if (seq.size() < 2) return std::nullopt;
    int tempo = 30;       // 120 bpm (tempo * 4)
    int resolution = 64;
    int volume = 100;
    std::map<int, std::size_t> blocks;  // block id -> body start
    std::vector<ToneEvent> events;
    const int max_ms = max_seconds * 1000;
    int total_ms = 0;

    std::size_t i = 0;
    if (as_sbyte(seq[0]) == VERSION) i = 2;
    while (i + 1 < seq.size() && total_ms < max_ms) {
        const std::int8_t cmd = as_sbyte(seq[i++]);
        const std::int8_t val = as_sbyte(seq[i++]);
        // Promoted to int so the upper bound stays a real comparison (the C# sbyte check is
        // always true for 127 as well; keeping it leaves the behaviour unchanged).
        const int v = val;
        if (cmd == TEMPO) {
            if (v >= 5 && v <= 127) tempo = v;
        } else if (cmd == RESOLUTION) {
            if (v >= 1 && v <= 127) resolution = v;
        } else if (cmd == SET_VOLUME) {
            volume = std::max(0, std::min(100, static_cast<int>(val)));
        } else if (cmd == BLOCK_START) {
            blocks[val] = i;
            while (i + 1 < seq.size()) {
                const std::int8_t bc = as_sbyte(seq[i]);
                const std::int8_t bv = as_sbyte(seq[i + 1]);
                i += 2;
                if (bc == BLOCK_END && bv == val) break;
            }
        } else if (cmd == PLAY_BLOCK) {
            const auto it = blocks.find(val);
            if (it != blocks.end()) {
                emit_range(seq, it->second, val, tempo, resolution, volume, events, total_ms, max_ms);
            }
        } else if (cmd == REPEAT && i + 1 < seq.size()) {
            emit_repeat(seq, i, val, tempo, resolution, volume, events, total_ms, max_ms);
        } else if (cmd >= SILENCE) {
            const int ms = unit_ms(std::max(1, static_cast<int>(val)), tempo, resolution);
            events.push_back(ToneEvent{static_cast<int>(cmd), ms, volume});
            total_ms += ms;
        }
    }

    if (events.empty()) return std::nullopt;
    std::int64_t total_samples = 0;
    for (const ToneEvent& e : events) total_samples += samples_for_ms(e[1]);

    std::vector<std::int16_t> pcm(static_cast<std::size_t>(total_samples), 0);
    std::size_t pos = 0;
    for (const ToneEvent& e : events) {
        const int note = e[0];
        const int ms = e[1];
        const int vol = e[2];
        const int len = samples_for_ms(ms);
        if (note >= 0 && vol > 0) {
            const double freq = 440.0 * std::pow(2.0, (note - 69) / 12.0);
            const double amp = vol / 100.0 * 0.45;
            const double step = 2.0 * kPi * freq / ToneSynth::SAMPLE_RATE;
            const int fade = std::min(len / 4, ToneSynth::SAMPLE_RATE / 200);
            for (int s = 0; s < len; ++s) {
                double env = 1.0;
                if (fade > 0) {
                    if (s < fade) {
                        env = static_cast<double>(s) / fade;
                    } else if (s > len - fade) {
                        env = static_cast<double>(len - s) / fade;
                    }
                }
                const double sample = std::sin(s * step) * 0.8 + std::sin(s * step * 2.0) * 0.2;
                const int v = static_cast<int>(sample * amp * env * 32767.0);
                pcm[pos + static_cast<std::size_t>(s)] = static_cast<std::int16_t>(std::max(-32768, std::min(32767, v)));
            }
        }
        pos += static_cast<std::size_t>(len);
    }
    return ToneSynth::wrap_pcm16_mono_wav(pcm.data(), pcm.size(), ToneSynth::SAMPLE_RATE);
}

// --- MidiRenderer ---------------------------------------------------------------------

MidiRenderer::MidiRenderer(const Bytes& midi, int max_seconds) {
    if (midi.size() < 14 || !is_mthd(midi)) return;

    const std::int32_t header_len = read_be32(midi, 4);
    const auto size = static_cast<std::int64_t>(midi.size());
    if (header_len < 6 || 8 + static_cast<std::int64_t>(header_len) > size) return;
    const int num_tracks = read_be16(midi, 10);
    const int raw_div = read_be16(midi, 12);
    const int tpqn = (raw_div & 0x8000) == 0 ? std::max(1, raw_div) : 480;

    std::vector<detail::MidiEv> list;
    list.reserve(256);
    std::int64_t pos = 8 + static_cast<std::int64_t>(header_len);
    int order = 0;
    for (int t = 0; t < num_tracks && pos + 8 <= size; ++t) {
        if (!is_mtrk(midi, pos)) break;
        const std::int32_t trk_len = read_be32(midi, pos + 4);
        pos += 8;
        const std::int64_t trk_end = std::min(size, pos + std::max<std::int64_t>(0, trk_len));
        parse_track(midi, pos, trk_end, list, order);
        pos = trk_end;
    }
    if (list.empty()) return;

    std::sort(list.begin(), list.end(), [](const detail::MidiEv& a, const detail::MidiEv& b) {
        if (a.tick != b.tick) return a.tick < b.tick;
        return a.order < b.order;
    });

    // Convert tick positions to sample positions, honouring tempo changes.
    events_ = std::move(list);
    ev_sample_.assign(events_.size(), 0);
    double tempo_us = 500000.0;  // 120 BPM default
    std::int64_t prev_tick = 0;
    double cur_sample = 0.0;
    for (std::size_t i = 0; i < events_.size(); ++i) {
        const std::int64_t dt = events_[i].tick - prev_tick;
        if (dt > 0) {
            const double sec_per_tick = (tempo_us / 1000000.0) / tpqn;
            cur_sample += static_cast<double>(dt) * sec_per_tick * ToneSynth::SAMPLE_RATE;
        }
        prev_tick = events_[i].tick;
        ev_sample_[i] = static_cast<std::int64_t>(cur_sample);
        if (events_[i].kind == detail::MidiEvKind::Tempo && events_[i].tempo_us > 0) {
            tempo_us = events_[i].tempo_us;
        }
    }

    const std::int64_t max_samples = static_cast<std::int64_t>(ToneSynth::SAMPLE_RATE) * std::max(1, max_seconds);
    total_samples_ = std::min(max_samples, ev_sample_.back() + ToneSynth::SAMPLE_RATE / 2);
    if (total_samples_ < 0) total_samples_ = 0;
}

void MidiRenderer::reset() noexcept {
    voices_ = {};
    ev_idx_ = 0;
    sample_ = 0;
    rng_ = 0x12345678u;
}

std::size_t MidiRenderer::render_next(std::int16_t* dest, std::size_t count) {
    std::size_t written = 0;
    while (written < count && sample_ < total_samples_) {
        while (ev_idx_ < events_.size() && ev_sample_[ev_idx_] <= sample_) {
            apply_event(voices_, events_[ev_idx_++]);
        }
        dest[written++] = soft_clip_sample(mix_voices(voices_, rng_));
        ++sample_;
    }
    return written;
}

// --- MidiSynth ------------------------------------------------------------------------

bool MidiSynth::is_midi(const Bytes& data, std::string_view content_type) {
    if (data.size() >= 4 && is_mthd(data)) return true;
    return contains_ignore_case(content_type, "midi");
}

std::optional<Bytes> MidiSynth::convert_to_wav(const Bytes& midi, int max_seconds) {
    MidiRenderer renderer(midi, max_seconds);
    const std::int64_t total = renderer.total_samples();
    if (total <= 0) return std::nullopt;

    std::vector<std::int16_t> pcm(static_cast<std::size_t>(total));
    const std::size_t written = renderer.render_next(pcm.data(), pcm.size());
    pcm.resize(written);
    return ToneSynth::wrap_pcm16_mono_wav(pcm.data(), pcm.size(), ToneSynth::SAMPLE_RATE);
}

std::optional<Bytes> MidiSynth::wrap_headless_smf(const Bytes& events, std::int64_t offset) {
    if (offset < 0 || offset >= static_cast<std::int64_t>(events.size())) return std::nullopt;
    const auto len = static_cast<std::int32_t>(static_cast<std::int64_t>(events.size()) - offset);
    if (len < 2) return std::nullopt;

    Bytes smf;
    smf.reserve(static_cast<std::size_t>(14 + len + 4));
    {
        BeWriter w(smf);
        w.put_ascii("MThd");
        w.put_i32(6);
        w.put_i16(0);   // format 0
        w.put_i16(1);   // one track
        w.put_i16(96);  // ticks per quarter note
        w.put_ascii("MTrk");
        w.put_i32(len + 4);
    }
    const auto begin = events.begin() + static_cast<std::ptrdiff_t>(offset);
    smf.insert(smf.end(), begin, events.end());
    smf.insert(smf.end(), {0x00, 0xFF, 0x2F, 0x00});  // end of track
    return smf;
}

std::optional<Bytes> MidiSynth::convert_headless_to_wav(const Bytes& events, std::int64_t offset, int max_seconds) {
    const std::optional<Bytes> smf = wrap_headless_smf(events, offset);
    if (!smf) return std::nullopt;
    return convert_to_wav(*smf, max_seconds);
}

}  // namespace microemu::media
