// Streams PCM synthesized from an SMF on demand, so UWP's MediaElement plays MIDI
// without first converting the whole file into a multi-megabyte WAV in memory.
#if WINDOWS_UWP || NETFX_CORE
using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Storage.Streams;
using MicroEmu.Media;

namespace LumiaApp
{
    internal sealed class MidiStream : IRandomAccessStream
    {
        private readonly MidiSynth.MidiRenderer _renderer;
        private readonly MemoryStream _cache;
        private readonly object _sync;
        private readonly bool _shared;
        private ulong _position;
        private bool _disposed;

        private const int HeaderBytes = 44;

        public MidiStream(byte[] midi, int maxSeconds)
        {
            _renderer = new MidiSynth.MidiRenderer(midi, maxSeconds);
            // Grow as MediaElement reads; don't allocate the whole rendered WAV up front.
            _cache = new MemoryStream();
            _cache.Write(Header(_renderer.TotalSamples * 2), 0, HeaderBytes);
            _sync = new object();
        }

        private MidiStream(MidiStream other, ulong position)
        {
            _renderer = other._renderer;
            _cache = other._cache;
            _sync = other._sync;
            _position = position;
            _shared = true;
        }

        private static byte[] Header(long dataBytes)
        {
            var h = new byte[HeaderBytes];
            int p = 0;
            // WAV headers use little-endian integers (unlike the big-endian MIDI file itself).
            Action<int> le32 = v => { h[p++] = (byte)v; h[p++] = (byte)(v >> 8); h[p++] = (byte)(v >> 16); h[p++] = (byte)(v >> 24); };
            Action<short> le16 = v => { h[p++] = (byte)v; h[p++] = (byte)(v >> 8); };
            h[p++] = (byte)'R'; h[p++] = (byte)'I'; h[p++] = (byte)'F'; h[p++] = (byte)'F';
            le32((int)(36 + dataBytes));
            h[p++] = (byte)'W'; h[p++] = (byte)'A'; h[p++] = (byte)'V'; h[p++] = (byte)'E';
            h[p++] = (byte)'f'; h[p++] = (byte)'m'; h[p++] = (byte)'t'; h[p++] = (byte)' ';
            le32(16); le16(1); le16(1);
            le32(ToneSynth.SampleRate);
            le32(ToneSynth.SampleRate * 2);
            le16(2); le16(16);
            h[p++] = (byte)'d'; h[p++] = (byte)'a'; h[p++] = (byte)'t'; h[p++] = (byte)'a';
            le32((int)dataBytes);
            return h;
        }

        // Fill the cache up to the requested byte position. Rendering continues
        // where the previous call stopped, so forward reads stay linear.
        private void EnsureGenerated(ulong endByte)
        {
            long targetSamples = (long)((endByte - HeaderBytes) / 2);
            if (targetSamples < 0) targetSamples = 0;
            if (targetSamples > _renderer.TotalSamples) targetSamples = _renderer.TotalSamples;
            // Derive the rendered count from the shared cache so cloned streams
            // read the same data instead of generating it twice.
            long generated = Math.Max(0, (_cache.Length - HeaderBytes) / 2);
            if (targetSamples <= generated) return;

            var chunk = new short[8192];
            while (generated < targetSamples)
            {
                int want = (int)Math.Min(chunk.Length, targetSamples - generated);
                int n = _renderer.RenderNext(chunk, 0, want);
                if (n <= 0) break;
                byte[] bytes = new byte[n * 2];
                System.Buffer.BlockCopy(chunk, 0, bytes, 0, n * 2); // qualified: Windows.Storage.Streams.Buffer clashes
                long end = _cache.Length;
                _cache.Position = end;
                _cache.Write(bytes, 0, bytes.Length);
                generated += n;
            }
        }

        public bool CanRead { get { return !_disposed; } }
        public bool CanWrite { get { return false; } }
        public bool CanSeek { get { return !_disposed; } }

        public ulong Position
        {
            get { return _position; }
            set { lock (_sync) _position = Math.Min(value, Size); }
        }

        public ulong Size
        {
            get { return (ulong)(HeaderBytes + _renderer.TotalSamples * 2); }
            set { }
        }

        public void Seek(ulong position)
        {
            lock (_sync) _position = Math.Min(position, Size);
        }

        public IAsyncOperationWithProgress<IBuffer, uint> ReadAsync(IBuffer buffer, uint count, InputStreamOptions options)
        {
            return AsyncInfo.Run<IBuffer, uint>(async (token, progress) =>
            {
                await Task.Yield();
                int want = (int)Math.Min((ulong)count, Size - _position);
                if (want <= 0)
                {
                    buffer.Length = 0;
                    return buffer;
                }
                lock (_sync)
                {
                    EnsureGenerated(_position + (ulong)want);
                    byte[] tmp = new byte[want];
                    _cache.Position = (long)_position;
                    int got = _cache.Read(tmp, 0, want);
                    using (var s = buffer.AsStream())
                    {
                        s.Position = 0;
                        s.Write(tmp, 0, got);
                    }
                    buffer.Length = (uint)got;
                    _position += (ulong)got;
                    return buffer;
                }
            });
        }

        public IAsyncOperationWithProgress<uint, uint> WriteAsync(IBuffer buffer)
        {
            return AsyncInfo.Run<uint, uint>((token, progress) => Task.FromResult(0u));
        }

        public IAsyncOperation<bool> FlushAsync()
        {
            return AsyncInfo.Run<bool>(token => Task.FromResult(true));
        }

        public IInputStream GetInputStreamAt(ulong position)
        {
            return new MidiStream(this, position);
        }

        public IOutputStream GetOutputStreamAt(ulong position)
        {
            return new MidiStream(this, position);
        }

        public IRandomAccessStream CloneStream()
        {
            return new MidiStream(this, _position);
        }

        public void Dispose()
        {
            if (_shared || _disposed) return;
            _disposed = true;
            _cache.Dispose();
        }
    }
}
#endif
