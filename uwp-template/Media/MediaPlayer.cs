// Port of javax.microedition.media subset (Manager, Player, Control, VolumeControl)
// with an injectable audio/tone/media player sink for UWP / host execution.
using System;
using System.IO;

namespace MicroEmu.Media
{
    public interface IMediaPlayerSink
    {
        void PlayTone(int note, int durationMs, int volume);
        void StartStream(Stream stream, string locator, string contentType);
        void StopStream();
    }

    public interface IPlayerMediaSink : IMediaPlayerSink
    {
        void StartPlayer(Player player, byte[] data, string locator, string contentType, int loopCount, int volume, bool muted);
        void StopPlayer(Player player);
        void UpdatePlayerVolume(Player player, int volume, bool muted);
        void ClosePlayer(Player player);
        void StopAll();
    }

    public sealed class NullMediaPlayerSink : IMediaPlayerSink
    {
        public void PlayTone(int note, int durationMs, int volume) { }
        public void StartStream(Stream stream, string locator, string contentType) { }
        public void StopStream() { }
    }

    public interface IControl { }

    public interface IVolumeControl : IControl
    {
        int Level { get; set; }
        bool Muted { get; set; }
    }

    public sealed class DefaultVolumeControl : IVolumeControl
    {
        private int _level;
        private bool _muted;
        internal Action OnChanged;

        public int Level
        {
            get { return _level; }
            set
            {
                int clamped = Math.Max(0, Math.Min(100, value));
                if (_level != clamped)
                {
                    _level = clamped;
                    if (OnChanged != null) OnChanged();
                }
            }
        }

        public bool Muted
        {
            get { return _muted; }
            set
            {
                if (_muted != value)
                {
                    _muted = value;
                    if (OnChanged != null) OnChanged();
                }
            }
        }

        public DefaultVolumeControl(int level = 80)
        {
            _level = Math.Max(0, Math.Min(100, level));
        }
    }

    public sealed class Player
    {
        public const int UNREALIZED = 100;
        public const int REALIZED = 200;
        public const int PREFETCHED = 300;
        public const int STARTED = 400;
        public const int CLOSED = 0;

        public const int TIME_UNKNOWN = -1;

        private readonly Stream _stream;
        private readonly string _locator;
        private readonly string _contentType;
        private readonly DefaultVolumeControl _volume = new DefaultVolumeControl();
        private byte[] _cachedData;

        public int State { get; private set; }
        public long MediaTimeMicros { get; private set; }
        public int LoopCount { get; private set; }

        internal Player(Stream stream, string locator, string contentType)
        {
            _stream = stream;
            _locator = locator;
            _contentType = contentType;
            State = UNREALIZED;
            LoopCount = 1;
            _volume.OnChanged = () =>
            {
                var ps = Manager.Sink as IPlayerMediaSink;
                if (ps != null && State != CLOSED)
                    ps.UpdatePlayerVolume(this, _volume.Level, _volume.Muted);
            };
        }

        public string ContentType { get { return _contentType; } }

        private byte[] EnsureStreamData()
        {
            if (_cachedData != null) return _cachedData;
            if (_stream == null || _stream == Stream.Null) return null;
            try
            {
                if (_stream.CanSeek) _stream.Position = 0;
                var ms = new MemoryStream();
                _stream.CopyTo(ms);
                _cachedData = ms.ToArray();
            }
            catch
            {
                _cachedData = null;
            }
            return _cachedData;
        }

        public void Realize()
        {
            if (State == CLOSED) throw new InvalidOperationException("Player is closed");
            if (State < REALIZED) State = REALIZED;
        }

        public void Prefetch()
        {
            if (State == CLOSED) throw new InvalidOperationException("Player is closed");
            if (State < REALIZED) Realize();
            if (State < PREFETCHED)
            {
                EnsureStreamData();
                State = PREFETCHED;
            }
        }

        public void Start()
        {
            if (State == CLOSED) throw new InvalidOperationException("Player is closed");
            if (State < PREFETCHED) Prefetch();
            byte[] data = EnsureStreamData();
            State = STARTED;
            var ps = Manager.Sink as IPlayerMediaSink;
            if (ps != null)
            {
                ps.StartPlayer(this, data, _locator, _contentType, LoopCount, _volume.Level, _volume.Muted);
            }
            else
            {
                Stream s = data != null ? new MemoryStream(data, false) : _stream;
                Manager.Sink.StartStream(s, _locator, _contentType);
            }
        }

        public void Stop()
        {
            if (State == CLOSED) return;
            if (State == STARTED)
            {
                State = PREFETCHED;
                var ps = Manager.Sink as IPlayerMediaSink;
                if (ps != null) ps.StopPlayer(this);
                else Manager.Sink.StopStream();
            }
        }

        public void Close()
        {
            if (State == CLOSED) return;
            Stop();
            State = CLOSED;
            var ps = Manager.Sink as IPlayerMediaSink;
            if (ps != null) ps.ClosePlayer(this);
            if (_stream != null)
            {
                try { _stream.Dispose(); } catch { }
            }
        }

        public void SetLoopCount(int count)
        {
            if (count == 0) throw new ArgumentException("loop count cannot be 0");
            LoopCount = count;
        }

        public long SetMediaTime(long nowMicros)
        {
            MediaTimeMicros = Math.Max(0L, nowMicros);
            return MediaTimeMicros;
        }

        public long GetMediaTime() { return MediaTimeMicros; }

        public long GetDuration() { return TIME_UNKNOWN; }

        public IControl GetControl(string controlType)
        {
            if (string.IsNullOrEmpty(controlType)) return null;
            if (controlType.IndexOf("VolumeControl", StringComparison.OrdinalIgnoreCase) >= 0)
                return _volume;
            return null;
        }
    }

    public static class MediaManager
    {
        public static IMediaPlayerSink Sink = new NullMediaPlayerSink();
    }

    public static class Manager
    {
        public static IMediaPlayerSink Sink
        {
            get { return MediaManager.Sink; }
            set { MediaManager.Sink = value ?? new NullMediaPlayerSink(); }
        }

        public static void PlayTone(int note, int durationMs, int volume)
        {
            if (durationMs <= 0) return;
            int clampedVol = Math.Max(0, Math.Min(100, volume));
            Sink.PlayTone(note, durationMs, clampedVol);
        }

        public static Player CreatePlayer(string locator)
        {
            if (string.IsNullOrEmpty(locator)) throw new ArgumentException("locator is required");
            return new Player(null, locator, GuessContentType(locator));
        }

        public static Player CreatePlayer(Stream stream, string type)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            return new Player(stream, null, type ?? "application/octet-stream");
        }

        private static string GuessContentType(string locator)
        {
            string lower = locator.ToLowerInvariant();
            if (lower.EndsWith(".wav")) return "audio/x-wav";
            if (lower.EndsWith(".mp3")) return "audio/mpeg";
            if (lower.EndsWith(".mid") || lower.EndsWith(".midi")) return "audio/midi";
            if (lower.EndsWith(".amr")) return "audio/amr";
            return "application/octet-stream";
        }
    }
}
