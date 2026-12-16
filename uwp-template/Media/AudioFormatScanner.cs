// J2ME games frequently label their streams "audio/midi" regardless of what is
// actually inside them (Gameloft titles in particular). Sniff the bytes instead
// of trusting the requested content type, and report where the real data starts
// so a short proprietary header can be skipped.
using System;

namespace MicroEmu.Media
{
    public enum AudioKind
    {
        Unknown,
        Wav,
        Mp3,
        Midi,       // Standard MIDI File (MThd)
        RawMidi,    // bare MIDI event stream, no MThd/MTrk header
        ToneSeq,
        Vorbis,
        Amr,
        Adts,
        Mp4,        // ISO Base Media / MP4 / M4A container (ftyp)
        Pcm         // headerless 16-bit PCM
    }

    public static class AudioFormatScanner
    {
        /// <summary>
        /// Detects the real audio format. offset is the byte position where the
        /// detected payload starts (non-zero when a container/proprietary prefix
        /// precedes a known magic signature).
        /// </summary>
        public static AudioKind Scan(byte[] data, string contentType, out int offset)
        {
            offset = 0;
            if (data == null || data.Length == 0) return AudioKind.Unknown;

            // Look for well-known magic signatures, allowing a small vendor prefix.
            int limit = Math.Min(data.Length, 8192);
            for (int i = 0; i + 4 <= limit; i++)
            {
                if (data[i] == 'M' && data[i + 1] == 'T' && data[i + 2] == 'h' && data[i + 3] == 'd')
                {
                    offset = i;
                    return AudioKind.Midi;
                }
                if (data[i] == 'O' && data[i + 1] == 'g' && data[i + 2] == 'g' && data[i + 3] == 'S')
                {
                    offset = i;
                    return AudioKind.Vorbis;
                }
                if (data[i] == 'R' && data[i + 1] == 'I' && data[i + 2] == 'F' && data[i + 3] == 'F' &&
                    i + 12 <= data.Length && data[i + 8] == 'W' && data[i + 9] == 'A' &&
                    data[i + 10] == 'V' && data[i + 11] == 'E')
                {
                    offset = i;
                    return AudioKind.Wav;
                }
                if (i + 6 <= data.Length && data[i] == '#' && data[i + 1] == '!' &&
                    data[i + 2] == 'A' && data[i + 3] == 'M' && data[i + 4] == 'R' && data[i + 5] == '\n')
                {
                    offset = i;
                    return AudioKind.Amr;
                }
            }

            byte b0 = data[0];
            byte b1 = data.Length > 1 ? data[1] : (byte)0;
            if (data.Length >= 8 && data[4] == 'f' && data[5] == 't' && data[6] == 'y' && data[7] == 'p')
            {
                offset = 0;
                return AudioKind.Mp4;
            }
            if (b0 == 0xFE && b1 == 0x01) { offset = 0; return AudioKind.ToneSeq; }
            if (b0 == 0xFF && (b1 & 0xF6) == 0xF0) { offset = 0; return AudioKind.Adts; }
            if (b0 == 0xFF && (b1 & 0xE0) == 0xE0 && (b1 & 0x06) != 0) { offset = 0; return AudioKind.Mp3; }
            if (data.Length >= 3 && data[0] == 'I' && data[1] == 'D' && data[2] == '3') { offset = 0; return AudioKind.Mp3; }

            // No magic found: fall back to the declared type, but mark it as
            // "raw" so callers can try headerless decoding instead of assuming
            // the data is a complete file.
            string hint = contentType ?? "";
            if (Contains(hint, "tone-seq")) return AudioKind.ToneSeq;
            if (Contains(hint, "midi") || Contains(hint, "/mid")) { offset = 0; return AudioKind.RawMidi; }
            if (Contains(hint, "wav") || Contains(hint, "wave")) { offset = 0; return AudioKind.Pcm; }
            if (Contains(hint, "amr")) { offset = 0; return AudioKind.Amr; }
            if (Contains(hint, "ogg") || Contains(hint, "vorbis")) return AudioKind.Unknown;
            if (Contains(hint, "aac") || Contains(hint, "adts")) { offset = 0; return AudioKind.Adts; }
            if (Contains(hint, "pcm")) { offset = 0; return AudioKind.Pcm; }
            return AudioKind.Unknown;
        }

        public static string Name(AudioKind kind)
        {
            switch (kind)
            {
                case AudioKind.Wav: return "wav";
                case AudioKind.Mp3: return "mp3";
                case AudioKind.Midi: return "midi";
                case AudioKind.RawMidi: return "raw-midi";
                case AudioKind.ToneSeq: return "tone-seq";
                case AudioKind.Vorbis: return "vorbis";
                case AudioKind.Amr: return "amr";
                case AudioKind.Adts: return "aac";
                case AudioKind.Mp4: return "mp4";
                case AudioKind.Pcm: return "pcm";
                default: return "unknown";
            }
        }

        private static bool Contains(string s, string what)
        {
            return !string.IsNullOrEmpty(s) && s.IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
