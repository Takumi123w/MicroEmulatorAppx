#include "media/audio_converter.hpp"

#include "media/adts_mp4_muxer.hpp"
#include "media/amr_3gp_muxer.hpp"
#include "media/audio_format_scanner.hpp"
#include "media/midi_synth.hpp"
#include "media/wav_writer.hpp"

#include <utility>

namespace microemu::media {
namespace {

// TODO(vorbis): the Ogg branch needs the Vorbis decoder, which another agent is porting to
// cpp/include/media/vorbis/vorbis_stream_decoder.hpp. That header is not in this worktree
// yet, so this stub returns std::nullopt. The C# VorbisDecoder.DecodeToWav also returns
// null for input it cannot decode, so the caller's fallback is the same. When the header
// lands, include it here and return the decoder's 16-bit PCM WAV bytes.
std::optional<Bytes> decode_vorbis_to_wav(const Bytes& /*ogg*/) {
    return std::nullopt;
}

std::optional<AudioConversionResult> make_result(std::optional<Bytes> bytes, std::string_view mime,
                                                 std::string_view format) {
    if (!bytes) return std::nullopt;
    return AudioConversionResult{std::move(*bytes), mime, format};
}

}  // namespace

std::optional<AudioConversionResult> AudioConverter::convert(const Bytes& data, std::string_view detected_mime,
                                                             std::string_view requested_content_type) {
    if (data.empty()) return std::nullopt;

    const std::string_view hint = requested_content_type.empty() ? detected_mime : requested_content_type;
    const ScanResult scan = AudioFormatScanner::scan(data, hint);

    // Drop a vendor prefix before the detected magic.
    Bytes sliced;
    const Bytes* payload = &data;
    if (scan.offset > 0) {
        sliced.assign(data.begin() + static_cast<std::ptrdiff_t>(scan.offset), data.end());
        payload = &sliced;
    }

    switch (scan.kind) {
        case AudioKind::ToneSeq:
            return make_result(ToneSeqSynth::convert_to_wav(*payload), MIME_WAV, "tone-seq");
        case AudioKind::Midi:
            return make_result(MidiSynth::convert_to_wav(*payload), MIME_WAV, "midi");
        case AudioKind::RawMidi:
            // Declared audio/midi with no SMF header: treat as a bare event stream rather
            // than passing unplayable MIDI bytes on.
            return make_result(MidiSynth::convert_headless_to_wav(*payload, 0), MIME_WAV, "raw-midi");
        case AudioKind::Amr:
            return make_result(Amr3gpMuxer::wrap(*payload), "video/3gpp", "amr");
        case AudioKind::Vorbis:
            return make_result(decode_vorbis_to_wav(*payload), MIME_WAV, "vorbis");
        case AudioKind::Adts:
            return make_result(AdtsMp4Muxer::wrap(*payload), MIME_MP4, "aac");
        case AudioKind::Mp4:
            return AudioConversionResult{*payload, MIME_MP4, "mp4"};
        case AudioKind::Pcm: {
            // Headerless PCM: games that use it usually mean 8 kHz, 16-bit, mono.
            std::vector<std::int16_t> pcm(payload->size() / 2);
            for (std::size_t i = 0; i < pcm.size(); ++i) {
                const int lo = (*payload)[i * 2];
                const int hi = (*payload)[i * 2 + 1];
                pcm[i] = static_cast<std::int16_t>(lo | (hi << 8));
            }
            return make_result(pcm_to_wav(pcm, 8000, 1), MIME_WAV, "pcm");
        }
        case AudioKind::Wav:
            return AudioConversionResult{*payload, MIME_WAV, "wav"};
        case AudioKind::Mp3:
            return AudioConversionResult{*payload, MIME_MP3, "mp3"};
        default:
            // Unknown format: the platform gets a chance with the detected MIME.
            return std::nullopt;
    }
}

bool AudioConverter::is_wav(const Bytes& d) {
    return d.size() >= 12 && d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F' &&
           d[8] == 'W' && d[9] == 'A' && d[10] == 'V' && d[11] == 'E';
}

bool AudioConverter::is_mp3(const Bytes& d) {
    if (d.size() < 3) return false;
    if (d[0] == 'I' && d[1] == 'D' && d[2] == '3') return true;
    return d.size() >= 2 && d[0] == 0xFF && (d[1] & 0xE0) == 0xE0 && (d[1] & 0x06) != 0;
}

std::optional<Bytes> AudioConverter::pcm_to_wav(const std::vector<std::int16_t>& pcm, int sample_rate, int channels) {
    if (pcm.empty() || sample_rate <= 0 || channels <= 0) return std::nullopt;
    return build_pcm16_wav(pcm.data(), pcm.size(), sample_rate, channels);
}

}  // namespace microemu::media
