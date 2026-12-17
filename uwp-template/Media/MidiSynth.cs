// Pure-C# Standard MIDI File (SMF) & tone PCM WAV synthesizer for J2ME audio playback.
using System;
using System.Collections.Generic;
using System.IO;

namespace MicroEmu.Media
{
    public static class ToneSynth
    {
        public const int SampleRate = 22050;

        public static byte[] BuildToneWav(int note, int durationMs, int volume)
        {
            double freq = 440.0 * Math.Pow(2.0, (note - 69) / 12.0);
            return BuildFreqWav(freq, durationMs, volume);
        }

        public static byte[] BuildFreqWav(double freq, int durationMs, int volume)
        {
            if (durationMs <= 0 || freq <= 0) return null;
            int clampedMs = Math.Min(durationMs, 10000);
            int sampleCount = Math.Max(1, (int)((long)SampleRate * clampedMs / 1000L));
            double amp = Math.Max(0, Math.Min(100, volume)) / 100.0 * 0.45;
            int fadeSamples = Math.Min(sampleCount / 4, SampleRate / 200); // ~5ms fade

            short[] pcm = new short[sampleCount];
            double phaseStep = 2.0 * Math.PI * freq / SampleRate;
            for (int i = 0; i < sampleCount; i++)
            {
                double env = 1.0;
                if (fadeSamples > 0)
                {
                    if (i < fadeSamples) env = (double)i / fadeSamples;
                    else if (i > sampleCount - fadeSamples) env = (double)(sampleCount - i) / fadeSamples;
                }
                double s = Math.Sin(i * phaseStep) * 0.8 + Math.Sin(i * phaseStep * 2.0) * 0.2;
                int v = (int)(s * amp * env * 32767.0);
                if (v > 32767) v = 32767;
                else if (v < -32768) v = -32768;
                pcm[i] = (short)v;
            }
            return WrapPcm16MonoWav(pcm, SampleRate);
        }

        public static byte[] WrapPcm16MonoWav(short[] pcm, int sampleRate)
        {
            int dataBytes = pcm.Length * 2;
            var ms = new MemoryStream(44 + dataBytes);
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new byte[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });
                bw.Write(new byte[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                bw.Write(16); // PCM chunk size
                bw.Write((short)1); // PCM format
                bw.Write((short)1); // Mono
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2); // ByteRate
                bw.Write((short)2); // BlockAlign
                bw.Write((short)16); // BitsPerSample
                bw.Write(new byte[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < pcm.Length; i++)
                    bw.Write(pcm[i]);
            }
            return ms.ToArray();
        }
    }

    // Renders JSR-135 ToneControl sequences (audio/x-tone-seq) to 22050 Hz 16-bit mono WAV.
    public static class ToneSeqSynth
    {
        private const sbyte SILENCE = -1;
        private const sbyte VERSION = -2;
        private const sbyte TEMPO = -3;
        private const sbyte RESOLUTION = -4;
        private const sbyte BLOCK_START = -5;
        private const sbyte BLOCK_END = -6;
        private const sbyte PLAY_BLOCK = -7;
        private const sbyte SET_VOLUME = -8;
        private const sbyte REPEAT = -9;

        public static bool IsToneSequence(byte[] data, string contentType)
        {
            if (!string.IsNullOrEmpty(contentType) &&
                contentType.IndexOf("tone-seq", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (data != null && data.Length >= 2 && (sbyte)data[0] == VERSION && data[1] == 1)
                return true;
            return false;
        }

        public static byte[] ConvertToWav(byte[] seq, int maxSeconds = 60)
        {
            if (seq == null || seq.Length < 2) return null;
            int tempo = 30; // 120 bpm (tempo * 4)
            int resolution = 64;
            int volume = 100;
            var blocks = new Dictionary<int, int>();
            var events = new List<int[]>(); // { note (-1 = rest), durationMs, volume }
            int maxMs = maxSeconds * 1000;
            int totalMs = 0;

            int i = 0;
            if ((sbyte)seq[0] == VERSION) i = 2;
            while (i + 1 < seq.Length && totalMs < maxMs)
            {
                sbyte cmd = (sbyte)seq[i++];
                sbyte val = (sbyte)seq[i++];
                if (cmd == TEMPO)
                {
                    if (val >= 5 && val <= 127) tempo = val;
                }
                else if (cmd == RESOLUTION)
                {
                    if (val >= 1 && val <= 127) resolution = val;
                }
                else if (cmd == SET_VOLUME)
                {
                    volume = Math.Max(0, Math.Min(100, (int)val));
                }
                else if (cmd == BLOCK_START)
                {
                    blocks[val] = i;
                    while (i + 1 < seq.Length)
                    {
                        sbyte bc = (sbyte)seq[i];
                        sbyte bv = (sbyte)seq[i + 1];
                        i += 2;
                        if (bc == BLOCK_END && bv == val) break;
                    }
                }
                else if (cmd == BLOCK_END)
                {
                    // End of played block when reached inline.
                }
                else if (cmd == PLAY_BLOCK)
                {
                    int bStart;
                    if (blocks.TryGetValue(val, out bStart))
                    {
                        EmitRange(seq, bStart, val, ref tempo, ref resolution, ref volume, events, ref totalMs, maxMs);
                    }
                }
                else if (cmd == REPEAT && i + 1 < seq.Length)
                {
                    int count = Math.Max(1, Math.Min(64, (int)val));
                    sbyte rNote = (sbyte)seq[i++];
                    int rDur = Math.Max(1, (int)(sbyte)seq[i++]);
                    int ms = Math.Max(1, (60000 * rDur) / (Math.Max(1, tempo) * Math.Max(1, resolution)));
                    for (int r = 0; r < count && totalMs < maxMs; r++)
                    {
                        events.Add(new[] { (int)rNote, ms, volume });
                        totalMs += ms;
                    }
                }
                else if (cmd >= SILENCE)
                {
                    int dur = Math.Max(1, (int)val);
                    int ms = Math.Max(1, (60000 * dur) / (Math.Max(1, tempo) * Math.Max(1, resolution)));
                    events.Add(new[] { (int)cmd, ms, volume });
                    totalMs += ms;
                }
            }

            if (events.Count == 0) return null;
            int totalSamples = 0;
            for (int e = 0; e < events.Count; e++)
                totalSamples += Math.Max(1, (int)((long)ToneSynth.SampleRate * events[e][1] / 1000L));

            short[] pcm = new short[totalSamples];
            int pos = 0;
            for (int e = 0; e < events.Count; e++)
            {
                int note = events[e][0];
                int ms = events[e][1];
                int vol = events[e][2];
                int len = Math.Max(1, (int)((long)ToneSynth.SampleRate * ms / 1000L));
                if (note >= 0 && vol > 0)
                {
                    double freq = 440.0 * Math.Pow(2.0, (note - 69) / 12.0);
                    double amp = vol / 100.0 * 0.45;
                    double step = 2.0 * Math.PI * freq / ToneSynth.SampleRate;
                    int fade = Math.Min(len / 4, ToneSynth.SampleRate / 200);
                    for (int s = 0; s < len; s++)
                    {
                        double env = 1.0;
                        if (fade > 0)
                        {
                            if (s < fade) env = (double)s / fade;
                            else if (s > len - fade) env = (double)(len - s) / fade;
                        }
                        double sample = Math.Sin(s * step) * 0.8 + Math.Sin(s * step * 2.0) * 0.2;
                        int v = (int)(sample * amp * env * 32767.0);
                        pcm[pos + s] = (short)Math.Max(-32768, Math.Min(32767, v));
                    }
                }
                pos += len;
            }
            return ToneSynth.WrapPcm16MonoWav(pcm, ToneSynth.SampleRate);
        }

        private static void EmitRange(byte[] seq, int start, int blockId, ref int tempo, ref int resolution, ref int volume, List<int[]> events, ref int totalMs, int maxMs)
        {
            int i = start;
            while (i + 1 < seq.Length && totalMs < maxMs)
            {
                sbyte cmd = (sbyte)seq[i++];
                sbyte val = (sbyte)seq[i++];
                if (cmd == BLOCK_END && val == blockId) break;
                if (cmd == TEMPO && val >= 5) tempo = val;
                else if (cmd == RESOLUTION && val >= 1) resolution = val;
                else if (cmd == SET_VOLUME) volume = Math.Max(0, Math.Min(100, (int)val));
                else if (cmd == REPEAT && i + 1 < seq.Length)
                {
                    int count = Math.Max(1, Math.Min(64, (int)val));
                    sbyte rNote = (sbyte)seq[i++];
                    int rDur = Math.Max(1, (int)(sbyte)seq[i++]);
                    int ms = Math.Max(1, (60000 * rDur) / (Math.Max(1, tempo) * Math.Max(1, resolution)));
                    for (int r = 0; r < count && totalMs < maxMs; r++)
                    {
                        events.Add(new[] { (int)rNote, ms, volume });
                        totalMs += ms;
                    }
                }
                else if (cmd >= SILENCE)
                {
                    int dur = Math.Max(1, (int)val);
                    int ms = Math.Max(1, (60000 * dur) / (Math.Max(1, tempo) * Math.Max(1, resolution)));
                    events.Add(new[] { (int)cmd, ms, volume });
                    totalMs += ms;
                }
            }
        }
    }

    public static class MidiSynth
    {
        private const int SampleRate = 22050;
        private const int MaxVoices = 16;

        private enum EvKind { NoteOn, NoteOff, Tempo, AllNotesOff }

        private struct MidiEv
        {
            public long Tick;
            public int Order;
            public EvKind Kind;
            public int Channel;
            public int Note;
            public int Velocity;
            public int TempoUs;
        }

        private struct Voice
        {
            public bool Active;
            public bool Releasing;
            public int Channel;
            public int Note;
            public float Phase;
            public float PhaseInc;
            public float Amp;
            public float Env;
            public bool IsDrum;
        }

        private static short SoftClipSample(float mix)
        {
            float clipped = mix / (1f + (mix >= 0f ? mix : -mix));
            int outSample = (int)(clipped * 28000f);
            if (outSample > 32767) return 32767;
            if (outSample < -32768) return -32768;
            return (short)outSample;
        }

        public static bool IsMidi(byte[] data, string contentType)
        {
            if (data != null && data.Length >= 4 &&
                data[0] == 'M' && data[1] == 'T' && data[2] == 'h' && data[3] == 'd')
                return true;
            if (!string.IsNullOrEmpty(contentType) &&
                contentType.IndexOf("midi", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return false;
        }

        public static byte[] ConvertToWav(byte[] midi, int maxSeconds = 90)
        {
            if (midi == null || midi.Length < 14) return null;
            if (midi[0] != 'M' || midi[1] != 'T' || midi[2] != 'h' || midi[3] != 'd')
                return null;

            int headerLen = ReadBe32(midi, 4);
            if (headerLen < 6 || 8 + headerLen > midi.Length) return null;
            int numTracks = ReadBe16(midi, 10);
            int rawDiv = ReadBe16(midi, 12);
            int tpqn = (rawDiv & 0x8000) == 0 ? Math.Max(1, rawDiv) : 480;

            var events = new List<MidiEv>(256);
            int pos = 8 + headerLen;
            int order = 0;

            for (int t = 0; t < numTracks && pos + 8 <= midi.Length; t++)
            {
                if (midi[pos] != 'M' || midi[pos + 1] != 'T' || midi[pos + 2] != 'r' || midi[pos + 3] != 'k')
                    break;
                int trkLen = ReadBe32(midi, pos + 4);
                pos += 8;
                int trkEnd = Math.Min(midi.Length, pos + Math.Max(0, trkLen));
                ParseTrack(midi, pos, trkEnd, events, ref order);
                pos = trkEnd;
            }

            if (events.Count == 0) return null;

            events.Sort((a, b) =>
            {
                int cmp = a.Tick.CompareTo(b.Tick);
                return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
            });

            // Convert ticks to sample positions
            long maxSamples = (long)SampleRate * Math.Max(1, maxSeconds);
            long[] evSample = new long[events.Count];
            double tempoUs = 500000.0; // 120 BPM default
            long prevTick = 0;
            double curSample = 0.0;
            for (int i = 0; i < events.Count; i++)
            {
                long dt = events[i].Tick - prevTick;
                if (dt > 0)
                {
                    double secPerTick = (tempoUs / 1000000.0) / tpqn;
                    curSample += dt * secPerTick * SampleRate;
                }
                prevTick = events[i].Tick;
                evSample[i] = (long)curSample;
                if (events[i].Kind == EvKind.Tempo && events[i].TempoUs > 0)
                    tempoUs = events[i].TempoUs;
            }

            long totalSamples = Math.Min(maxSamples, evSample[events.Count - 1] + SampleRate / 2);
            if (totalSamples <= 0) return null;

            short[] pcm = new short[totalSamples];
            Voice[] voices = new Voice[MaxVoices];
            int evIdx = 0;
            uint rng = 0x12345678u;

            for (long s = 0; s < totalSamples; s++)
            {
                while (evIdx < events.Count && evSample[evIdx] <= s)
                {
                    MidiEv ev = events[evIdx++];
                    if (ev.Kind == EvKind.NoteOn && ev.Velocity > 0)
                    {
                        AllocVoice(voices, ev.Channel, ev.Note, ev.Velocity);
                    }
                    else if (ev.Kind == EvKind.NoteOff || (ev.Kind == EvKind.NoteOn && ev.Velocity == 0))
                    {
                        ReleaseVoice(voices, ev.Channel, ev.Note);
                    }
                    else if (ev.Kind == EvKind.AllNotesOff)
                    {
                        for (int v = 0; v < MaxVoices; v++)
                            if (voices[v].Active && voices[v].Channel == ev.Channel)
                                voices[v].Releasing = true;
                    }
                }

                float mix = 0f;
                for (int v = 0; v < MaxVoices; v++)
                {
                    if (!voices[v].Active) continue;
                    if (voices[v].Releasing)
                    {
                        voices[v].Env -= 0.0025f;
                        if (voices[v].Env <= 0f)
                        {
                            voices[v].Active = false;
                            continue;
                        }
                    }
                    else
                    {
                        // Gentle decay for sustained notes so stuck notes fade naturally
                        voices[v].Env *= voices[v].IsDrum ? 0.9985f : 0.99993f;
                        if (voices[v].Env < 0.002f)
                        {
                            voices[v].Active = false;
                            continue;
                        }
                    }

                    float sampleVal;
                    if (voices[v].IsDrum)
                    {
                        rng = rng * 1664525u + 1013904223u;
                        float noise = ((rng >> 16) / 32768f) - 1f;
                        float thump = (float)Math.Sin(voices[v].Phase);
                        voices[v].Phase += voices[v].PhaseInc;
                        sampleVal = (voices[v].Note < 42 ? thump * 0.75f + noise * 0.25f : noise * 0.65f);
                    }
                    else
                    {
                        float p = voices[v].Phase;
                        voices[v].Phase += voices[v].PhaseInc;
                        sampleVal = (float)Math.Sin(p) * 0.72f + (float)Math.Sin(p * 2f) * 0.20f + (float)Math.Sin(p * 3f) * 0.08f;
                    }
                    mix += sampleVal * voices[v].Amp * voices[v].Env;
                }

                pcm[s] = SoftClipSample(mix);
            }

            return ToneSynth.WrapPcm16MonoWav(pcm, SampleRate);
        }

        /// <summary>
        /// Some MIDlets pass a bare MIDI event stream (no MThd/MTrk) as audio/midi.
        /// Wrap it in a minimal format-0 SMF so it can go through the normal decoder.
        /// </summary>
        public static byte[] WrapHeadlessSmf(byte[] events, int offset)
        {
            if (events == null || offset < 0 || offset >= events.Length) return null;
            int len = events.Length - offset;
            if (len < 2) return null;

            var smf = new MemoryStream(14 + len + 4);
            Action<int> be32 = v =>
            {
                smf.WriteByte((byte)(v >> 24)); smf.WriteByte((byte)(v >> 16));
                smf.WriteByte((byte)(v >> 8)); smf.WriteByte((byte)v);
            };
            Action<int> be16 = v =>
            {
                smf.WriteByte((byte)(v >> 8)); smf.WriteByte((byte)v);
            };

            smf.Write(new byte[] { (byte)'M', (byte)'T', (byte)'h', (byte)'d' }, 0, 4);
            be32(6);
            be16(0);   // format 0
            be16(1);   // one track
            be16(96);  // ticks per quarter note
            smf.Write(new byte[] { (byte)'M', (byte)'T', (byte)'r', (byte)'k' }, 0, 4);
            be32(len + 4);
            smf.Write(events, offset, len);
            smf.Write(new byte[] { 0, 0xFF, 0x2F, 0 }, 0, 4); // end of track

            return smf.ToArray();
        }

        public static byte[] ConvertHeadlessToWav(byte[] events, int offset, int maxSeconds = 90)
        {
            byte[] smf = WrapHeadlessSmf(events, offset);
            return smf != null ? ConvertToWav(smf, maxSeconds) : null;
        }

        private static void AllocVoice(Voice[] voices, int channel, int note, int velocity)
        {
            int slot = -1;
            float minEnv = float.MaxValue;
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i].Active) { slot = i; break; }
                if (voices[i].Channel == channel && voices[i].Note == note) { slot = i; break; }
                if (voices[i].Env < minEnv) { minEnv = voices[i].Env; slot = i; }
            }
            if (slot < 0) slot = 0;

            bool isDrum = (channel == 9);
            float freq = isDrum ? 110f : (float)(440.0 * Math.Pow(2.0, (note - 69) / 12.0));
            voices[slot] = new Voice
            {
                Active = true,
                Releasing = false,
                Channel = channel,
                Note = note,
                Phase = 0f,
                PhaseInc = (float)(2.0 * Math.PI) * freq / SampleRate,
                Amp = (velocity / 127f) * 0.24f,
                Env = 1f,
                IsDrum = isDrum
            };
        }

        private static void ReleaseVoice(Voice[] voices, int channel, int note)
        {
            for (int i = 0; i < voices.Length; i++)
            {
                if (voices[i].Active && voices[i].Channel == channel && voices[i].Note == note)
                    voices[i].Releasing = true;
            }
        }

        private static void ParseTrack(byte[] data, int pos, int end, List<MidiEv> events, ref int order)
        {
            long tick = 0;
            int runningStatus = 0;
            while (pos < end)
            {
                int delta = ReadVlq(data, ref pos, end);
                tick += delta;
                if (pos >= end) break;

                int status = data[pos];
                if ((status & 0x80) != 0)
                {
                    pos++;
                    if (status < 0xF0) runningStatus = status;
                }
                else
                {
                    if (runningStatus == 0) break;
                    status = runningStatus;
                }

                if (status == 0xFF)
                {
                    if (pos >= end) break;
                    int metaType = data[pos++];
                    int len = ReadVlq(data, ref pos, end);
                    if (metaType == 0x2F) break; // End of track
                    if (metaType == 0x51 && len >= 3 && pos + 3 <= end)
                    {
                        int tempo = (data[pos] << 16) | (data[pos + 1] << 8) | data[pos + 2];
                        events.Add(new MidiEv { Tick = tick, Order = order++, Kind = EvKind.Tempo, TempoUs = tempo });
                    }
                    pos = Math.Min(end, pos + len);
                }
                else if (status == 0xF0 || status == 0xF7)
                {
                    int len = ReadVlq(data, ref pos, end);
                    pos = Math.Min(end, pos + len);
                }
                else
                {
                    int cmd = status & 0xF0;
                    int ch = status & 0x0F;
                    if (cmd == 0xC0 || cmd == 0xD0)
                    {
                        if (pos < end) pos++;
                    }
                    else
                    {
                        if (pos + 1 >= end) break;
                        int d1 = data[pos++];
                        int d2 = data[pos++];
                        if (cmd == 0x90)
                        {
                            events.Add(new MidiEv
                            {
                                Tick = tick,
                                Order = order++,
                                Kind = d2 > 0 ? EvKind.NoteOn : EvKind.NoteOff,
                                Channel = ch,
                                Note = d1,
                                Velocity = d2
                            });
                        }
                        else if (cmd == 0x80)
                        {
                            events.Add(new MidiEv
                            {
                                Tick = tick,
                                Order = order++,
                                Kind = EvKind.NoteOff,
                                Channel = ch,
                                Note = d1,
                                Velocity = d2
                            });
                        }
                        else if (cmd == 0xB0 && (d1 == 120 || d1 == 123))
                        {
                            events.Add(new MidiEv { Tick = tick, Order = order++, Kind = EvKind.AllNotesOff, Channel = ch });
                        }
                    }
                }
            }
        }

        private static int ReadVlq(byte[] data, ref int pos, int end)
        {
            int val = 0;
            for (int i = 0; i < 4 && pos < end; i++)
            {
                byte b = data[pos++];
                val = (val << 7) | (b & 0x7F);
                if ((b & 0x80) == 0) break;
            }
            return val;
        }

        private static int ReadBe16(byte[] data, int off)
        {
            return (data[off] << 8) | data[off + 1];
        }

        private static int ReadBe32(byte[] data, int off)
        {
            return (data[off] << 24) | (data[off + 1] << 16) | (data[off + 2] << 8) | data[off + 3];
        }

        // Incremental renderer used by the UWP host: it produces PCM on demand as
        // MediaElement reads, so a 13 KB MIDI never becomes a 1.4 MB WAV up front.
        public sealed class MidiRenderer
        {
            private readonly MidiEv[] _events;
            private readonly long[] _evSample;
            private readonly Voice[] _voices = new Voice[MaxVoices];
            private int _evIdx;
            private long _sample;
            private uint _rng = 0x12345678u;

            public long TotalSamples { get; private set; }

            public MidiRenderer(byte[] midi, int maxSeconds = 90)
            {
                _events = new MidiEv[0];
                _evSample = new long[0];
                if (midi == null || midi.Length < 14 || midi[0] != 'M' || midi[1] != 'T' || midi[2] != 'h' || midi[3] != 'd')
                    return;

                int headerLen = ReadBe32(midi, 4);
                if (headerLen < 6 || 8 + headerLen > midi.Length) return;
                int numTracks = ReadBe16(midi, 10);
                int rawDiv = ReadBe16(midi, 12);
                int tpqn = (rawDiv & 0x8000) == 0 ? Math.Max(1, rawDiv) : 480;

                var list = new List<MidiEv>(256);
                int pos = 8 + headerLen;
                int order = 0;
                for (int t = 0; t < numTracks && pos + 8 <= midi.Length; t++)
                {
                    if (midi[pos] != 'M' || midi[pos + 1] != 'T' || midi[pos + 2] != 'r' || midi[pos + 3] != 'k') break;
                    int trkLen = ReadBe32(midi, pos + 4);
                    pos += 8;
                    int trkEnd = Math.Min(midi.Length, pos + Math.Max(0, trkLen));
                    ParseTrack(midi, pos, trkEnd, list, ref order);
                    pos = trkEnd;
                }
                if (list.Count == 0) return;

                list.Sort((a, b) =>
                {
                    int cmp = a.Tick.CompareTo(b.Tick);
                    return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
                });
                _events = list.ToArray();
                _evSample = new long[_events.Length];
                double tempoUs = 500000.0;
                long prevTick = 0;
                double curSample = 0.0;
                for (int i = 0; i < _events.Length; i++)
                {
                    long dt = _events[i].Tick - prevTick;
                    if (dt > 0)
                    {
                        double secPerTick = (tempoUs / 1000000.0) / tpqn;
                        curSample += dt * secPerTick * SampleRate;
                    }
                    prevTick = _events[i].Tick;
                    _evSample[i] = (long)curSample;
                    if (_events[i].Kind == EvKind.Tempo && _events[i].TempoUs > 0) tempoUs = _events[i].TempoUs;
                }
                long maxSamples = (long)SampleRate * Math.Max(1, maxSeconds);
                TotalSamples = Math.Min(maxSamples, _evSample[_evSample.Length - 1] + SampleRate / 2);
                if (TotalSamples < 0) TotalSamples = 0;
            }

            public void Reset()
            {
                Array.Clear(_voices, 0, _voices.Length);
                _evIdx = 0;
                _sample = 0;
                _rng = 0x12345678u;
            }

            public int RenderNext(short[] dest, int offset, int count)
            {
                int written = 0;
                while (written < count && _sample < TotalSamples)
                {
                    while (_evIdx < _events.Length && _evSample[_evIdx] <= _sample)
                    {
                        MidiEv ev = _events[_evIdx++];
                        if (ev.Kind == EvKind.NoteOn && ev.Velocity > 0)
                            AllocVoice(_voices, ev.Channel, ev.Note, ev.Velocity);
                        else if (ev.Kind == EvKind.NoteOff || (ev.Kind == EvKind.NoteOn && ev.Velocity == 0))
                            ReleaseVoice(_voices, ev.Channel, ev.Note);
                        else if (ev.Kind == EvKind.AllNotesOff)
                            for (int v = 0; v < MaxVoices; v++)
                                if (_voices[v].Active && _voices[v].Channel == ev.Channel) _voices[v].Releasing = true;
                    }

                    float mix = 0f;
                    for (int v = 0; v < MaxVoices; v++)
                    {
                        if (!_voices[v].Active) continue;
                        if (_voices[v].Releasing)
                        {
                            _voices[v].Env -= 0.0025f;
                            if (_voices[v].Env <= 0f) { _voices[v].Active = false; continue; }
                        }
                        else
                        {
                            _voices[v].Env *= _voices[v].IsDrum ? 0.9985f : 0.99993f;
                            if (_voices[v].Env < 0.002f) { _voices[v].Active = false; continue; }
                        }

                        float sampleVal;
                        if (_voices[v].IsDrum)
                        {
                            _rng = _rng * 1664525u + 1013904223u;
                            float noise = ((_rng >> 16) / 32768f) - 1f;
                            float thump = (float)Math.Sin(_voices[v].Phase);
                            _voices[v].Phase += _voices[v].PhaseInc;
                            sampleVal = (_voices[v].Note < 42 ? thump * 0.75f + noise * 0.25f : noise * 0.65f);
                        }
                        else
                        {
                            float ph = _voices[v].Phase;
                            _voices[v].Phase += _voices[v].PhaseInc;
                            sampleVal = (float)Math.Sin(ph) * 0.72f + (float)Math.Sin(ph * 2f) * 0.20f + (float)Math.Sin(ph * 3f) * 0.08f;
                        }
                        mix += sampleVal * _voices[v].Amp * _voices[v].Env;
                    }
                    dest[offset + written++] = SoftClipSample(mix);
                    _sample++;
                }
                return written;
            }
        }
    }
}
