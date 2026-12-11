// Port of javax.microedition.io subset (Connector, Connection, InputConnection,
// OutputConnection, StreamConnection) with pluggable resource/storage/network providers.
using System;
using System.IO;
using System.Net.Http;
using System.Text;

namespace MicroEmu.Io
{
    public class ConnectorAccess
    {
        public const int READ = 1;
        public const int WRITE = 2;
        public const int READ_WRITE = 3;
    }

    public interface IConnection
    {
        void Close();
    }

    public interface IInputConnection : IConnection
    {
        Stream OpenInputStream();
        BinaryReader OpenDataInputStream();
    }

    public interface IOutputConnection : IConnection
    {
        Stream OpenOutputStream();
        BinaryWriter OpenDataOutputStream();
    }

    public interface IStreamConnection : IInputConnection, IOutputConnection
    {
    }

    public sealed class MemoryStreamConnection : IStreamConnection
    {
        private readonly MemoryStream _stream;
        private readonly bool _writable;
        private bool _closed;

        public MemoryStreamConnection(byte[] initialData, bool writable)
        {
            _writable = writable;
            _stream = new MemoryStream();
            if (initialData != null && initialData.Length > 0)
            {
                _stream.Write(initialData, 0, initialData.Length);
                _stream.Position = 0;
            }
        }

        public byte[] ToArray()
        {
            return _stream.ToArray();
        }

        public Stream OpenInputStream()
        {
            EnsureOpen();
            return new MemoryStream(_stream.ToArray(), false);
        }

        public BinaryReader OpenDataInputStream()
        {
            return new BinaryReader(OpenInputStream(), Encoding.UTF8, false);
        }

        public Stream OpenOutputStream()
        {
            EnsureOpen();
            if (!_writable) throw new IOException("Connection is read-only");
            return new BufferWriterStream(_stream);
        }

        public BinaryWriter OpenDataOutputStream()
        {
            return new BinaryWriter(OpenOutputStream(), Encoding.UTF8, true);
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            try { _stream.Dispose(); } catch { }
        }

        private void EnsureOpen()
        {
            if (_closed) throw new IOException("Connection is closed");
        }

        private sealed class BufferWriterStream : Stream
        {
            private readonly MemoryStream _target;
            public BufferWriterStream(MemoryStream target) { _target = target; }
            public override bool CanRead { get { return false; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return true; } }
            public override long Length { get { return _target.Length; } }
            public override long Position
            {
                get { return _target.Position; }
                set { throw new NotSupportedException(); }
            }
            public override void Flush() { _target.Flush(); }
            public override int Read(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count)
            {
                _target.Write(buffer, offset, count);
            }
        }
    }

    public sealed class FileStreamConnection : IStreamConnection
    {
        private readonly string _path;
        private readonly int _mode;
        private bool _closed;

        public FileStreamConnection(string path, int mode)
        {
            _path = path;
            _mode = mode;
        }

        public Stream OpenInputStream()
        {
            EnsureOpen();
            return new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }

        public BinaryReader OpenDataInputStream()
        {
            return new BinaryReader(OpenInputStream(), Encoding.UTF8, false);
        }

        public Stream OpenOutputStream()
        {
            EnsureOpen();
            if ((_mode & ConnectorAccess.WRITE) == 0) throw new IOException("Connection does not allow writing");
            string dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            return new FileStream(_path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
        }

        public BinaryWriter OpenDataOutputStream()
        {
            return new BinaryWriter(OpenOutputStream(), Encoding.UTF8, false);
        }

        public void Close()
        {
            _closed = true;
        }

        private void EnsureOpen()
        {
            if (_closed) throw new IOException("Connection is closed");
        }
    }

    public static class Connector
    {
        public const int READ = 1;
        public const int WRITE = 2;
        public const int READ_WRITE = 3;

        // Optional resolver for resource:// paths (wired to JAR resource loader when available).
        public static Func<string, byte[]> ResourceResolver;

        // Optional resolver for file:// or local storage paths.
        public static Func<string, int, IConnection> CustomOpener;

        public static IConnection Open(string name)
        {
            return Open(name, READ_WRITE, false);
        }

        public static IConnection Open(string name, int mode)
        {
            return Open(name, mode, false);
        }

        public static IConnection Open(string name, int mode, bool timeouts)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("connection URL is required");

            if (CustomOpener != null)
            {
                IConnection custom = CustomOpener(name, mode);
                if (custom != null) return custom;
            }

            if (name.StartsWith("resource://", StringComparison.OrdinalIgnoreCase))
            {
                string resPath = name.Substring("resource://".Length);
                byte[] bytes = ResourceResolver != null ? ResourceResolver(resPath) : null;
                if (bytes == null) throw new IOException("Resource not found: " + resPath);
                return new MemoryStreamConnection(bytes, false);
            }

            if (name.StartsWith("memory://", StringComparison.OrdinalIgnoreCase))
            {
                return new MemoryStreamConnection(new byte[0], (mode & WRITE) != 0);
            }

            if (name.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                string uriPath = name.Substring("file://".Length);
                return new FileStreamConnection(uriPath, mode);
            }

            if (name.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                byte[] data = DownloadBytes(name);
                return new MemoryStreamConnection(data, false);
            }

            throw new NotSupportedException("Unsupported connection scheme: " + name);
        }

        public static Stream OpenInputStream(string name)
        {
            IConnection conn = Open(name, READ, false);
            var inp = conn as IInputConnection;
            if (inp == null)
            {
                conn.Close();
                throw new IOException("Connection does not support input: " + name);
            }
            return inp.OpenInputStream();
        }

        public static Stream OpenOutputStream(string name)
        {
            IConnection conn = Open(name, WRITE, false);
            var outp = conn as IOutputConnection;
            if (outp == null)
            {
                conn.Close();
                throw new IOException("Connection does not support output: " + name);
            }
            return outp.OpenOutputStream();
        }

        private static byte[] DownloadBytes(string url)
        {
            using (var client = new HttpClient())
            {
                return client.GetByteArrayAsync(url).GetAwaiter().GetResult();
            }
        }
    }
}
