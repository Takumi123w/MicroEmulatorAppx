// Plays Standard MIDI Files through the operating system's MIDI synthesizer
// (Windows.Devices.Midi.MidiSynthesizer). No audio is rendered or converted by the app:
// the file's channel messages are sent to the synth at their scheduled times.
// Falls back to MidiStream (software render) when the synth is unavailable.
#if WINDOWS_UWP || NETFX_CORE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Midi;
using MicroEmu.Interp;

namespace LumiaApp
{
    internal sealed class NativeMidiPlayer : IDisposable
    {
        // One channel message from the file, timed in milliseconds from the start.
        internal struct TimedMsg
        {
            public double Ms;
            public byte Status; // full status byte (0x80..0xEF)
            public byte D1;
            public byte D2;
        }

        private static MidiSynthesizer _synth;
        private static bool _initStarted;
        private static volatile bool _available;
        private static readonly object _initGate = new object();

        private readonly List<TimedMsg> _events;
        private readonly double _lengthMs;
        private readonly Action _onEnd;
        private Task _task;
        private volatile bool _stop;
        private int _loopCount;
        private volatile int _volume = 100;
        private volatile bool _muted;

        public static bool IsAvailable { get { return _available; } }

        // Creates the system synth once. Safe to call repeatedly; failures just leave IsAvailable false.
        public static void EnsureInitialized()
        {
            lock (_initGate)
            {
                if (_initStarted) return;
                _initStarted = true;
            }
            InitializeAsync();
        }

        private static async void InitializeAsync()
        {
            try
            {
                _synth = await MidiSynthesizer.CreateAsync();
                _available = _synth != null;
                Vm.Log("[Media] native MIDI synth " + (_available ? "ready" : "unavailable"));
            }
            catch (Exception ex)
            {
                _available = false;
                Vm.Log("[Media] native MIDI synth unavailable: " + ex.Message);
            }
        }

        public NativeMidiPlayer(List<TimedMsg> events, Action onEnd)
        {
            _events = events ?? new List<TimedMsg>();
            _onEnd = onEnd;
            _lengthMs = _events.Count == 0 ? 0 : _events[_events.Count - 1].Ms;
        }

        public void Start(int loopCount, int volume, bool muted)
        {
            Stop();
            _loopCount = loopCount;
            _volume = volume;
            _muted = muted;
            _stop = false;
            ApplyChannelVolume();
            _task = Task.Run(() => Run());
        }

        public void SetVolume(int volume, bool muted)
        {
            _volume = volume;
            _muted = muted;
            ApplyChannelVolume();
        }

        public void Stop()
        {
            _stop = true;
            Task t = _task;
            _task = null;
            if (t != null)
            {
                try { t.Wait(200); } catch (Exception) { }
            }
            AllNotesOff();
        }

        public void Dispose()
        {
            Stop();
        }

        private void Run()
        {
            var clock = Stopwatch.StartNew();
            int passes = _loopCount == -1 ? int.MaxValue : Math.Max(1, _loopCount);
            double passStart = 0;
            for (int pass = 0; pass < passes && !_stop; pass++)
            {
                for (int i = 0; i < _events.Count && !_stop; i++)
                {
                    TimedMsg m = _events[i];
                    double due = passStart + m.Ms;
                    double wait = due - clock.Elapsed.TotalMilliseconds;
                    // Coarse wait for long gaps; short gaps spin until due (UWP has no Thread.Sleep).
                    if (wait > 1.5) Task.Delay((int)wait - 1).Wait();
                    if (_stop) break;
                    Send(m);
                }
                passStart += _lengthMs;
            }
            if (!_stop && _onEnd != null) _onEnd();
        }

        private void Send(TimedMsg m)
        {
            MidiSynthesizer synth = _synth;
            if (synth == null) return;
            byte ch = (byte)(m.Status & 0x0F);
            int kind = m.Status & 0xF0;
            IMidiMessage msg = null;
            switch (kind)
            {
                case 0x80:
                    msg = new MidiNoteOffMessage(ch, m.D1, m.D2);
                    break;
                case 0x90:
                    msg = m.D2 == 0
                        ? (IMidiMessage)new MidiNoteOffMessage(ch, m.D1, 0)
                        : new MidiNoteOnMessage(ch, m.D1, m.D2);
                    break;
                case 0xB0:
                    msg = new MidiControlChangeMessage(ch, m.D1, m.D2);
                    break;
                case 0xC0:
                    msg = new MidiProgramChangeMessage(ch, m.D1);
                    break;
                case 0xE0:
                    msg = new MidiPitchBendChangeMessage(ch, (ushort)(m.D1 | (m.D2 << 7)));
                    break;
            }
            if (msg != null) synth.SendMessage(msg);
        }

        // Applies this player's volume as channel volume (CC 7) on all 16 channels.
        private void ApplyChannelVolume()
        {
            MidiSynthesizer synth = _synth;
            if (synth == null) return;
            int level = _muted ? 0 : Math.Max(0, Math.Min(127, _volume * 127 / 100));
            for (byte ch = 0; ch < 16; ch++)
                synth.SendMessage(new MidiControlChangeMessage(ch, 7, (byte)level));
        }

        private void AllNotesOff()
        {
            MidiSynthesizer synth = _synth;
            if (synth == null) return;
            for (byte ch = 0; ch < 16; ch++)
            {
                synth.SendMessage(new MidiControlChangeMessage(ch, 120, 0)); // all sound off
                synth.SendMessage(new MidiControlChangeMessage(ch, 123, 0)); // all notes off
            }
        }

        // ---- Standard MIDI File parsing into timed channel messages ----

        private struct RawEv
        {
            public long Tick;
            public int Order;
            public bool IsTempo;
            public int TempoUs;
            public byte Status;
            public byte D1;
            public byte D2;
        }

        // Returns null if the bytes are not a usable SMF. Tempo changes are folded into the timing.
        public static List<TimedMsg> Parse(byte[] midi)
        {
            if (midi == null || midi.Length < 14) return null;
            if (midi[0] != 'M' || midi[1] != 'T' || midi[2] != 'h' || midi[3] != 'd') return null;

            int headerLen = ReadBe32(midi, 4);
            if (headerLen < 6 || 8 + headerLen > midi.Length) return null;
            int numTracks = ReadBe16(midi, 10);
            int division = ReadBe16(midi, 12);
            // SMPTE time divisions are not supported; use the common default instead.
            int tpqn = (division & 0x8000) == 0 ? Math.Max(1, division) : 480;

            var raw = new List<RawEv>();
            int order = 0;
            int pos = 8 + headerLen;
            for (int t = 0; t < numTracks && pos + 8 <= midi.Length; t++)
            {
                if (midi[pos] != 'M' || midi[pos + 1] != 'T' || midi[pos + 2] != 'r' || midi[pos + 3] != 'k') break;
                int len = ReadBe32(midi, pos + 4);
                int start = pos + 8;
                int end = Math.Min(midi.Length, start + Math.Max(0, len));
                ParseTrack(midi, start, end, raw, ref order);
                pos = start + Math.Max(0, len);
            }

            raw.Sort((a, b) => a.Tick != b.Tick ? a.Tick.CompareTo(b.Tick) : a.Order.CompareTo(b.Order));

            var result = new List<TimedMsg>();
            double ms = 0;
            long lastTick = 0;
            double usPerTick = 500000.0 / tpqn; // default tempo 120 BPM
            for (int i = 0; i < raw.Count; i++)
            {
                RawEv e = raw[i];
                ms += (e.Tick - lastTick) * usPerTick / 1000.0;
                lastTick = e.Tick;
                if (e.IsTempo)
                {
                    usPerTick = (double)e.TempoUs / tpqn;
                    continue;
                }
                var m = new TimedMsg { Ms = ms, Status = e.Status, D1 = e.D1, D2 = e.D2 };
                result.Add(m);
            }
            return result;
        }

        private static void ParseTrack(byte[] d, int p, int end, List<RawEv> outEvents, ref int order)
        {
            long tick = 0;
            byte running = 0;
            while (p < end)
            {
                tick += ReadVlq(d, ref p, end);
                if (p >= end) break;

                byte status;
                if (d[p] >= 0x80)
                {
                    status = d[p++];
                    if (status < 0xF0) running = status;
                }
                else
                {
                    if (running == 0) break; // corrupt: data byte with no running status
                    status = running;
                }

                if (status == 0xFF)
                {
                    if (p >= end) break;
                    byte type = d[p++];
                    int len = ReadVlq(d, ref p, end);
                    if (p + len > end) break;
                    if (type == 0x51 && len == 3)
                    {
                        int tempo = (d[p] << 16) | (d[p + 1] << 8) | d[p + 2];
                        outEvents.Add(new RawEv { Tick = tick, Order = order++, IsTempo = true, TempoUs = tempo });
                    }
                    p += len;
                    if (type == 0x2F) break; // end of track
                    running = 0;
                }
                else if (status == 0xF0 || status == 0xF7)
                {
                    int len = ReadVlq(d, ref p, end);
                    p += len;
                    running = 0;
                }
                else
                {
                    int kind = status & 0xF0;
                    int need = (kind == 0xC0 || kind == 0xD0) ? 1 : 2;
                    if (p + need > end) break;
                    byte d1 = d[p];
                    byte d2 = need == 2 ? d[p + 1] : (byte)0;
                    p += need;
                    // Channel pressure (0xD0) and aftertouch are not forwarded.
                    if (kind == 0x80 || kind == 0x90 || kind == 0xB0 || kind == 0xC0 || kind == 0xE0)
                        outEvents.Add(new RawEv { Tick = tick, Order = order++, Status = status, D1 = d1, D2 = d2 });
                }
            }
        }

        private static int ReadVlq(byte[] d, ref int p, int end)
        {
            int v = 0;
            for (int i = 0; i < 4 && p < end; i++)
            {
                byte b = d[p++];
                v = (v << 7) | (b & 0x7F);
                if ((b & 0x80) == 0) break;
            }
            return v;
        }

        private static int ReadBe16(byte[] d, int off)
        {
            return (d[off] << 8) | d[off + 1];
        }

        private static int ReadBe32(byte[] d, int off)
        {
            return (d[off] << 24) | (d[off + 1] << 16) | (d[off + 2] << 8) | d[off + 3];
        }
    }
}
#endif
