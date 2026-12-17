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

    public interface IToneControl : IControl
    {
        byte[] Sequence { get; }
        void SetSequence(byte[] sequence);
    }

    public sealed class DefaultToneControl : IToneControl
    {
        public byte[] Sequence { get; private set; }
        internal Action<byte[]> OnChanged;

        public void SetSequence(byte[] sequence)
        {
            Sequence = sequence != null ? (byte[])sequence.Clone() : null;
            if (OnChanged != null) OnChanged(Sequence);
        }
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
        private readonly DefaultToneControl _toneControl = new DefaultToneControl();
        private byte[] _cachedData;
        private readonly System.Collections.Generic.List<System.Action<string>> _listeners =
            new System.Collections.Generic.List<System.Action<string>>();

        public int State { get; private set; }
        public long MediaTimeMicros { get; private set; }
        public int LoopCount { get; private set; }

        // Set for capture:// players. Their media is the camera, not a stream.
        private CameraVideoControl _camera;

        // Set for capture://audio players. Their media is the microphone, through RecordControl.
        private MicRecordControl _mic;

        internal Player(string locator, MicRecordControl mic)
            : this(null, locator, "audio/x-wav")
        {
            _mic = mic;
        }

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
            _toneControl.OnChanged = seq =>
            {
                _cachedData = seq;
            };
        }

        public string ContentType { get { return _contentType; } }

        /// <summary>Registers a host callback for JSR-135 PlayerListener events.</summary>
        public void AddEventListener(System.Action<string> listener)
        {
            if (listener == null) return;
            lock (_listeners)
            {
                if (!_listeners.Contains(listener)) _listeners.Add(listener);
            }
        }

        public void RaiseEvent(string eventName)
        {
            System.Action<string>[] snapshot;
            lock (_listeners) snapshot = _listeners.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                try { snapshot[i](eventName); }
                catch { } // a broken listener must not break playback
            }
        }

        private byte[] EnsureStreamData()
        {
            if (_toneControl.Sequence != null) return _toneControl.Sequence;
            if (_cachedData != null) return _cachedData;
            if (_stream != null && _stream != Stream.Null)
            {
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
            if (!string.IsNullOrEmpty(_locator) && MicroEmu.Lcdui.Image.ResourceLoader != null)
            {
                string resPath = _locator;
                if (resPath.StartsWith("resource://", StringComparison.OrdinalIgnoreCase))
                    resPath = resPath.Substring("resource://".Length);
                if (resPath.StartsWith("/", StringComparison.Ordinal) ||
                    resPath.IndexOf("://", StringComparison.Ordinal) < 0)
                {
                    try { _cachedData = MicroEmu.Lcdui.Image.ResourceLoader(resPath); }
                    catch { _cachedData = null; }
                }
            }
            return _cachedData;
        }

        public void Realize()
        {
            if (State == CLOSED) throw new InvalidOperationException("Player is closed");
            if (State < REALIZED)
            {
                State = REALIZED;
                RaiseEvent("opened");
            }
        }

        public void Prefetch()
        {
            if (State == CLOSED) throw new InvalidOperationException("Player is closed");
            if (State < REALIZED) Realize();
            if (_mic != null || _camera != null)
            {
                // Capture players have no stream to load.
                if (State < PREFETCHED) State = PREFETCHED;
                return;
            }
            if (State < PREFETCHED)
            {
                EnsureStreamData();
                State = PREFETCHED;
                RaiseEvent("prefetched");
            }
        }

        internal Player(string locator, CameraVideoControl camera)
            : this(null, locator, locator.IndexOf("image", StringComparison.OrdinalIgnoreCase) >= 0 ? "image/jpeg" : "video/mp4")
        {
            _camera = camera;
        }

        public void Start()
        {
            if (State == CLOSED) throw new InvalidOperationException("Player is closed");
            if (_mic != null)
            {
                // Recording is started with RecordControl.startRecord; the player itself has nothing to play.
                State = STARTED;
                RaiseEvent("started");
                return;
            }
            if (_camera != null)
            {
                _camera.Open();   // throws CameraException when there is no usable camera
                _camera.HostClosed = OnCameraClosedByHost;
                State = STARTED;
                RaiseEvent("started");
                return;
            }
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
            RaiseEvent("started");
        }

        // The emulator's Back button closed the preview. The player is stopped, as if the game called stop().
        private void OnCameraClosedByHost()
        {
            if (State == STARTED) State = PREFETCHED;
        }

        public void Stop()
        {
            if (State == CLOSED) return;
            if (_mic != null)
            {
                if (State == STARTED)
                {
                    State = PREFETCHED;
                    RaiseEvent("stopped");
                }
                return;
            }
            if (_camera != null)
            {
                if (State == STARTED)
                {
                    _camera.Close();
                    State = PREFETCHED;
                    RaiseEvent("stopped");
                }
                return;
            }
            if (State == STARTED)
            {
                State = PREFETCHED;
                var ps = Manager.Sink as IPlayerMediaSink;
                if (ps != null) ps.StopPlayer(this);
                else Manager.Sink.StopStream();
                RaiseEvent("stopped");
            }
        }

        public void Close()
        {
            if (State == CLOSED) return;
            Stop();
            State = CLOSED;
            if (_mic != null)
            {
                _mic.Reset();
                return;
            }
            if (_camera != null)
            {
                _camera.Close();
                return;
            }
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
            if (controlType.IndexOf("ToneControl", StringComparison.OrdinalIgnoreCase) >= 0)
                return _toneControl;
            if (_camera != null && controlType.IndexOf("VideoControl", StringComparison.OrdinalIgnoreCase) >= 0)
                return _camera;
            if (_mic != null && controlType.IndexOf("RecordControl", StringComparison.OrdinalIgnoreCase) >= 0)
                return _mic;
            return null;
        }

        public IControl[] GetControls()
        {
            if (_camera != null) return new IControl[] { _camera };
            if (_mic != null) return new IControl[] { _mic };
            return new IControl[] { _volume, _toneControl };
        }
    }

    // Minimal com.nokia.mid.sound.Sound implementation backed by ToneSynth / IPlayerMediaSink.
    public sealed class NokiaSound
    {
        public const int SOUND_PLAYING = 0;
        public const int SOUND_STOPPED = 1;
        public const int SOUND_UNINITIALIZED = 3;
        public const int FORMAT_TONE = 1;
        public const int FORMAT_WAV = 5;

        private Player _player;
        private int _gain = 255;
        private int _state = SOUND_UNINITIALIZED;

        public NokiaSound(byte[] data, int type) { Init(data, type); }
        public NokiaSound(int freq, long duration) { Init(freq, duration); }

        public void Init(byte[] data, int type)
        {
            Release();
            if (data == null || data.Length == 0) return;
            string mime = type == FORMAT_WAV ? "audio/wav" : "audio/x-tone-seq";
            _player = Manager.CreatePlayer(new MemoryStream(data, false), mime);
            _state = SOUND_STOPPED;
            ApplyGain();
        }

        public void Init(int freq, long duration)
        {
            Release();
            byte[] wav = ToneSynth.BuildFreqWav(freq, (int)Math.Max(1, Math.Min(duration, 10000L)), GainToPercent(_gain));
            if (wav == null) return;
            _player = Manager.CreatePlayer(new MemoryStream(wav, false), "audio/wav");
            _state = SOUND_STOPPED;
            ApplyGain();
        }

        public void Play(int loop)
        {
            if (_player == null) return;
            _player.SetLoopCount(loop == 0 ? -1 : Math.Max(1, loop));
            ApplyGain();
            _player.Start();
            _state = SOUND_PLAYING;
        }

        public void Stop()
        {
            if (_player != null) _player.Stop();
            if (_state == SOUND_PLAYING) _state = SOUND_STOPPED;
        }

        public void Resume()
        {
            if (_player != null && _state == SOUND_STOPPED)
            {
                _player.Start();
                _state = SOUND_PLAYING;
            }
        }

        public void Release()
        {
            if (_player != null)
            {
                try { _player.Close(); } catch { }
                _player = null;
            }
            _state = SOUND_UNINITIALIZED;
        }

        public void SetGain(int gain)
        {
            _gain = Math.Max(0, Math.Min(255, gain));
            ApplyGain();
        }

        public int GetGain() { return _gain; }
        public int GetState() { return _state; }

        private void ApplyGain()
        {
            if (_player == null) return;
            var vc = _player.GetControl("VolumeControl") as IVolumeControl;
            if (vc != null) vc.Level = GainToPercent(_gain);
        }

        private static int GainToPercent(int gain) { return (int)Math.Round(gain * 100.0 / 255.0); }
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
            if (MicBridge.IsAudioLocator(locator))
                return new Player(locator, new MicRecordControl(MicBridge.Sink));
            if (CameraBridge.IsCaptureLocator(locator))
                return new Player(locator, new CameraVideoControl(CameraBridge.Sink));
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
