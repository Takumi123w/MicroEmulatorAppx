// Checks for the media ports (audio scanner, MP4/3GP muxers, MIDI parsing and streaming).
#include "media/adts_mp4_muxer.hpp"
#include "media/amr_3gp_muxer.hpp"
#include "media/audio_format_scanner.hpp"
#include "media/midi_stream.hpp"
#include "media/midi_synth.hpp"

#include <cstdio>
#include <string_view>

using namespace microemu::media;

static int failures = 0;
#define CHECK(cond)                                                                 \
    do {                                                                            \
        if (!(cond)) {                                                              \
            std::fprintf(stderr, "FAILED %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                             \
        }                                                                           \
    } while (0)

namespace {

Bytes bytes_of(std::string_view s) { return Bytes(s.begin(), s.end()); }

// True when b[at..] starts with the ASCII text s.
bool has_text_at(const Bytes& b, std::size_t at, std::string_view s) {
    if (at + s.size() > b.size()) return false;
    for (std::size_t i = 0; i < s.size(); ++i) {
        if (b[at + i] != static_cast<std::uint8_t>(s[i])) return false;
    }
    return true;
}

// Checks the start of an MP4/3GP file: a 28-byte ftyp box, then an mdat box header.
void check_mp4_prefix(const Bytes& out, std::uint32_t mdat_payload_len) {
    CHECK(out.size() >= 40);
    CHECK(out[0] == 0x00 && out[1] == 0x00 && out[2] == 0x00 && out[3] == 0x1C);  // ftyp size 28
    CHECK(has_text_at(out, 4, "ftyp"));
    const std::uint32_t mdat_size = 8 + mdat_payload_len;
    CHECK(out[28] == static_cast<std::uint8_t>(mdat_size >> 24));
    CHECK(out[29] == static_cast<std::uint8_t>(mdat_size >> 16));
    CHECK(out[30] == static_cast<std::uint8_t>(mdat_size >> 8));
    CHECK(out[31] == static_cast<std::uint8_t>(mdat_size));
    CHECK(has_text_at(out, 32, "mdat"));
}

}  // namespace

int main() {
    // AudioFormatScanner: a RIFF/WAVE header at offset 0.
    const Bytes wav = {'R', 'I', 'F', 'F', 0x24, 0, 0, 0, 'W', 'A', 'V', 'E',
                       'f', 'm', 't', ' ', 0x10, 0, 0, 0, 1, 0, 1, 0,
                       0x22, 0x56, 0, 0, 0x44, 0xAC, 0, 0, 2, 0, 16, 0,
                       'd', 'a', 't', 'a', 0, 0, 0, 0};
    const ScanResult wav_scan = AudioFormatScanner::scan(wav, "");
    CHECK(wav_scan.kind == AudioKind::Wav);
    CHECK(wav_scan.offset == 0);

    // AudioFormatScanner: an ADTS header (sync 0xFFF1) at offset 0.
    const Bytes adts_header = {0xFF, 0xF1, 0x50, 0x80, 0x02, 0x1F, 0xFC, 0x00, 0x00, 0x00, 0x00, 0x00};
    const ScanResult adts_scan = AudioFormatScanner::scan(adts_header, "audio/aac");
    CHECK(adts_scan.kind == AudioKind::Adts);
    CHECK(adts_scan.offset == 0);
    CHECK(AudioFormatScanner::name(adts_scan.kind) == "aac");

    // One ADTS frame: 7-byte header (no CRC, 44.1 kHz, stereo, frame length 16) + 9 payload bytes.
    Bytes adts_frame = {0xFF, 0xF1, 0x50, 0x80, 0x02, 0x1F, 0xFC};
    adts_frame.insert(adts_frame.end(), 9, 0x00);
    CHECK(AdtsMp4Muxer::is_adts(adts_frame, ""));
    const std::optional<Bytes> mp4 = AdtsMp4Muxer::wrap(adts_frame);
    CHECK(mp4.has_value());
    if (mp4) check_mp4_prefix(*mp4, 9);

    // AMR-NB: "#!AMR\n" magic + one mode-7 frame (ToC 0x38, 32 bytes total).
    Bytes amr = bytes_of("#!AMR\n");
    amr.push_back(0x38);
    amr.insert(amr.end(), 31, 0x00);
    CHECK(Amr3gpMuxer::is_amr(amr, ""));
    const AudioKind amr_kind = AudioFormatScanner::scan(amr, "").kind;
    CHECK(amr_kind == AudioKind::Amr);
    const std::optional<Bytes> threegp = Amr3gpMuxer::wrap(amr);
    CHECK(threegp.has_value());
    if (threegp) check_mp4_prefix(*threegp, 32);

    // MIDI parsing rejects bytes that are not MThd.
    const Bytes not_midi = bytes_of("RIFF0000WAVEfmt ");
    CHECK(!MidiSynth::is_midi(not_midi, ""));
    CHECK(!MidiSynth::convert_to_wav(not_midi).has_value());
    CHECK(!MidiSynth::convert_to_wav(bytes_of("XXXXYYYYZZZZWWWW")).has_value());

    // A small valid format-1 SMF (one track, one note on and off) converts to WAV.
    const Bytes smf = {'M', 'T', 'h', 'd', 0, 0, 0, 6, 0, 0, 0, 1, 0, 96,
                       'M', 'T', 'r', 'k', 0, 0, 0, 12,
                       0x00, 0x90, 0x40, 0x7F,
                       0x60, 0x80, 0x40, 0x00,
                       0x00, 0xFF, 0x2F, 0x00};
    CHECK(MidiSynth::is_midi(smf, ""));
    const std::optional<Bytes> smf_wav = MidiSynth::convert_to_wav(smf);
    CHECK(smf_wav.has_value());
    if (smf_wav) {
        CHECK(has_text_at(*smf_wav, 0, "RIFF"));
        CHECK(smf_wav->size() > 44);
        CHECK((smf_wav->size() - 44) % 2 == 0);
    }

    // MidiPcmStream: the first bytes are the WAV header and reads advance the position.
    MidiPcmStream stream(smf, 90);
    CHECK(stream.size() > 44);
    const Bytes head = stream.read(4);
    CHECK(head.size() == 4);
    CHECK(has_text_at(head, 0, "RIFF"));
    CHECK(stream.position() == 4);

    if (failures == 0) {
        std::printf("media_test: all checks passed\n");
        return 0;
    }
    std::fprintf(stderr, "media_test: %d check(s) failed\n", failures);
    return 1;
}
