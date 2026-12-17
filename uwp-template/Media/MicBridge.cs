// JSR-135 microphone: capture://audio players with a RecordControl, backed by a host audio sink.
// The interpreter calls MicRecordControl through Libraries; the platform (UWP) supplies IMicSink.
using System;

namespace MicroEmu.Media
{
    /// <summary>Host side of the microphone. Implemented per platform.</summary>
    public interface IMicSink
    {
        /// <summary>Begin recording. Throws CameraException (mapped to MediaException) when no microphone is usable.</summary>
        void Start(MicRecordControl rc);

        /// <summary>Stop recording and return the recorded audio (WAV), or an empty array when nothing was recorded.</summary>
        byte[] Stop(MicRecordControl rc);
    }

    public sealed class NullMicSink : IMicSink
    {
        public void Start(MicRecordControl rc) { throw new CameraException("no microphone on this device"); }
        public byte[] Stop(MicRecordControl rc) { return new byte[0]; }
    }

    public static class MicBridge
    {
        public static IMicSink Sink = new NullMicSink();

        /// <summary>True for capture://audio and other audio capture locators.</summary>
        public static bool IsAudioLocator(string locator)
        {
            return locator != null
                && locator.StartsWith("capture://", StringComparison.OrdinalIgnoreCase)
                && locator.IndexOf("audio", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>
    /// RecordControl for a capture:// audio player. Recorded bytes are held until commit(), which the
    /// interpreter writes to the app's OutputStream (set with setRecordStream).
    /// </summary>
    public sealed class MicRecordControl : IControl
    {
        private readonly IMicSink _sink;
        private bool _recording;
        private byte[] _pending;
        private int _committedSize;

        public MicRecordControl(IMicSink sink)
        {
            _sink = sink ?? new NullMicSink();
        }

        /// <summary>The app's java.io.OutputStream, or null when not set. Held as a Java object.</summary>
        public object Stream { get; private set; }

        public bool IsRecording { get { return _recording; } }

        public int RecordedSize { get { return _committedSize; } }

        public void SetRecordStream(object javaStream)
        {
            if (_recording) throw new InvalidOperationException("recording in progress");
            Stream = javaStream;
        }

        public void StartRecord()
        {
            if (_recording) return;
            if (Stream == null) throw new InvalidOperationException("record stream is not set");
            _sink.Start(this);   // throws CameraException when there is no microphone
            _recording = true;
        }

        public void StopRecord()
        {
            if (!_recording) return;
            _recording = false;
            byte[] data = _sink.Stop(this);
            if (data != null && data.Length > 0) _pending = Append(_pending, data);
        }

        /// <summary>Stops any recording and returns the audio not yet written to the stream.</summary>
        public byte[] TakePending()
        {
            StopRecord();
            byte[] data = _pending;
            _pending = null;
            if (data != null) _committedSize += data.Length;
            return data;
        }

        public void Reset()
        {
            StopRecord();
            _pending = null;
        }

        private static byte[] Append(byte[] a, byte[] b)
        {
            if (a == null || a.Length == 0) return b;
            var joined = new byte[a.Length + b.Length];
            Buffer.BlockCopy(a, 0, joined, 0, a.Length);
            Buffer.BlockCopy(b, 0, joined, a.Length, b.Length);
            return joined;
        }
    }
}
