using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;
using MicroEmu.Media;

namespace LumiaApp
{
    // Host microphone for JSR-135 capture://audio players, built on Windows.Media.Capture.
    // Recording is WAV (medium quality), kept in memory and returned when recording stops.
    internal sealed class UwpMicSink : IMicSink
    {
        private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(15);

        private readonly object _gate = new object();
        private MediaCapture _capture;
        private InMemoryRandomAccessStream _buffer;
        private bool _recording;

        public void Start(MicRecordControl rc)
        {
            lock (_gate)
            {
                if (_recording) return;

                if (_capture == null)
                {
                    var mc = new MediaCapture();
                    var settings = new MediaCaptureInitializationSettings
                    {
                        StreamingCaptureMode = StreamingCaptureMode.Audio
                    };
                    Wait(mc.InitializeAsync(settings).AsTask(), "microphone init");
                    _capture = mc;
                }

                _buffer = new InMemoryRandomAccessStream();
                Wait(_capture.StartRecordToStreamAsync(
                    MediaEncodingProfile.CreateWav(AudioEncodingQuality.Medium), _buffer).AsTask(), "start recording");
                _recording = true;
            }
        }

        public byte[] Stop(MicRecordControl rc)
        {
            lock (_gate)
            {
                if (!_recording) return new byte[0];
                _recording = false;

                Wait(_capture.StopRecordAsync().AsTask(), "stop recording");

                InMemoryRandomAccessStream buffer = _buffer;
                _buffer = null;
                if (buffer == null) return new byte[0];
                try
                {
                    // Task.Run keeps the reads off the UI thread, where the MIDlet runs.
                    return WaitResult(Task.Run(() => ReadAllAsync(buffer)), "read recording");
                }
                finally
                {
                    buffer.Dispose();
                }
            }
        }

        private static async Task<byte[]> ReadAllAsync(IRandomAccessStream source)
        {
            source.Seek(0);
            using (var net = source.AsStreamForRead())
            using (var ms = new MemoryStream())
            {
                await net.CopyToAsync(ms).ConfigureAwait(false);
                return ms.ToArray();
            }
        }

        // Blocks the interpreter thread until a WinRT operation finishes, and turns failures into CameraException.
        private static void Wait(Task task, string what)
        {
            try
            {
                if (!task.Wait(WaitLimit)) throw new CameraException(what + " timed out");
            }
            catch (AggregateException ae)
            {
                Exception inner = ae.InnerException ?? ae;
                throw new CameraException(what + " failed: " + inner.Message);
            }
        }

        // Like Wait, but returns the operation's result.
        private static T WaitResult<T>(Task<T> task, string what)
        {
            Wait(task, what);
            return task.Result;
        }
    }
}
