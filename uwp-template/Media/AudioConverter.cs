// Formats that J2ME apps ask for but Windows 10 Mobile's MediaElement cannot play
// are converted here into something it can play: PCM WAV (tone sequences, MIDI,
// AMR, Vorbis) or AAC inside an MP4 container (raw ADTS AAC).
//
// This file has no UWP dependencies so it also compiles in the portable test harness.
using System;
using System.IO;
using System.Text;

namespace MicroEmu.Media
{
    public sealed class AudioConversionResult
    {
        public readonly byte[] Bytes;
        public readonly string Mime;
        public readonly string Format;

        public AudioConversionResult(byte[] bytes, string mime, string format)
        {
            Bytes = bytes;
            Mime = mime;
            Format = format;
        }
    }

    public static class AudioConverter
    {
        // Windows 10 Mobile MediaElement playback formats. Everything else is converted.
        public const string MimeWav = "audio/wav";
        public const string MimeMp3 = "audio/mpeg";
        public const string MimeMp4 = "audio/mp4";

        /// <summary>
        /// Converts a J2ME audio stream to a Windows 10 Mobile playable format.
        /// Returns null when the bytes should be handed to MediaElement unchanged.
        /// </summary>
        public static AudioConversionResult Convert(byte[] data, string detectedMime, string requestedContentType)
        {
            if (data == null || data.Length == 0) return null;

            string hint = requestedContentType;
            if (string.IsNullOrEmpty(hint)) hint = detectedMime;
            if (hint == null) hint = "";

            // JSR-135 tone sequences and Standard MIDI files are synthesized to WAV.
            if (ToneSeqSynth.IsToneSequence(data, hint) || ToneSeqSynth.IsToneSequence(data, detectedMime))
            {
                byte[] wav = ToneSeqSynth.ConvertToWav(data);
                return wav != null ? new AudioConversionResult(wav, MimeWav, "tone-seq") : null;
            }
            if (MidiSynth.IsMidi(data, hint) || MidiSynth.IsMidi(data, detectedMime))
            {
                byte[] wav = MidiSynth.ConvertToWav(data);
                return wav != null ? new AudioConversionResult(wav, MimeWav, "midi") : null;
            }

            // AMR-NB voice / streaming: repackage into 3GP, which W10M decodes natively.
            if (Amr3gpMuxer.IsAmr(data, hint))
            {
                byte[] threeGp = Amr3gpMuxer.Wrap(data);
                return threeGp != null ? new AudioConversionResult(threeGp, "video/3gpp", "amr") : null;
            }
            if (VorbisDecoder.IsVorbis(data, hint))
            {
                byte[] wav = VorbisDecoder.DecodeToWav(data);
                return wav != null ? new AudioConversionResult(wav, MimeWav, "vorbis") : null;
            }

            // Raw ADTS AAC: no decoding needed, just repackage in an MP4 container
            // (AAC in MP4 is playable on Windows 10 Mobile, raw ADTS is not).
            if (AdtsMp4Muxer.IsAdts(data, hint))
            {
                byte[] mp4 = AdtsMp4Muxer.Wrap(data);
                return mp4 != null ? new AudioConversionResult(mp4, MimeMp4, "aac") : null;
            }

            // WAV and MP3 are already playable; give them a canonical MIME type.
            if (IsWav(data)) return new AudioConversionResult(data, MimeWav, "wav");
            if (IsMp3(data)) return new AudioConversionResult(data, MimeMp3, "mp3");

            // Unknown/raw data: let the platform try it with the MIME we detected.
            return null;
        }

        public static bool IsWav(byte[] d)
        {
            return d != null && d.Length >= 12 &&
                   d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F' &&
                   d[8] == 'W' && d[9] == 'A' && d[10] == 'V' && d[11] == 'E';
        }

        public static bool IsMp3(byte[] d)
        {
            if (d == null || d.Length < 3) return false;
            if (d[0] == 'I' && d[1] == 'D' && d[2] == '3') return true;
            return d.Length >= 2 && d[0] == 0xFF && (d[1] & 0xE0) == 0xE0 && (d[1] & 0x06) != 0;
        }

        /// <summary>Writes interleaved 16-bit PCM samples as a canonical WAV file.</summary>
        public static byte[] PcmToWav(short[] pcm, int sampleRate, int channels)
        {
            if (pcm == null || pcm.Length == 0 || sampleRate <= 0 || channels <= 0) return null;
            int dataBytes = pcm.Length * 2;
            var ms = new MemoryStream(44 + dataBytes);
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new byte[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
                bw.Write(new byte[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)channels);
                bw.Write(sampleRate);
                bw.Write(sampleRate * channels * 2);
                bw.Write((short)(channels * 2));
                bw.Write((short)16);
                bw.Write(new byte[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < pcm.Length; i++) bw.Write(pcm[i]);
            }
            return ms.ToArray();
        }
    }
}
