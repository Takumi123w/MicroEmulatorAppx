// Port of javax.microedition.io subset (Connector, Connection, InputConnection,
// OutputConnection, StreamConnection) with pluggable resource/storage/network providers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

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

    // JSR-75 javax.microedition.io.file.FileConnection mapped to a sandboxed local root directory.
    public sealed class JFileConnection : IStreamConnection
    {
        private string _url;
        private string _virtualPath; // normalized slash path, e.g. "C/downloads/"
        private string _localPath;
        private readonly int _mode;
        private bool _closed;

        public JFileConnection(string url, int mode)
        {
            _mode = mode;
            SetFromUrl(url);
        }

        private void SetFromUrl(string url)
        {
            string raw = url ?? "";
            if (raw.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                raw = raw.Substring("file://".Length);
            if (raw.StartsWith("localhost/", StringComparison.OrdinalIgnoreCase))
                raw = raw.Substring("localhost".Length);
            raw = raw.Replace('\\', '/');
            bool trailingSlash = raw.EndsWith("/", StringComparison.Ordinal);

            var parts = new List<string>();
            foreach (string seg in raw.Split('/'))
            {
                if (string.IsNullOrEmpty(seg) || seg == ".") continue;
                if (seg == "..")
                {
                    if (parts.Count > 0) parts.RemoveAt(parts.Count - 1);
                    continue;
                }
                string clean = seg;
                if (parts.Count == 0 && clean.Length == 2 && clean[1] == ':')
                    clean = clean[0].ToString();
                else
                    clean = clean.Replace(':', '_');
                parts.Add(clean);
            }

            if (parts.Count == 0)
            {
                parts.Add("C");
                trailingSlash = true;
            }

            _virtualPath = string.Join("/", parts.ToArray()) + (trailingSlash ? "/" : "");
            _url = "file:///" + _virtualPath;
            string root = Connector.GetFileRootDir();
            _localPath = root;
            foreach (string p in parts)
                _localPath = Path.Combine(_localPath, p);
        }

        public bool IsOpen { get { return !_closed; } }
        public string Url { get { return _url; } }
        public string VirtualPath { get { return "/" + _virtualPath; } }

        public string GetName()
        {
            string trimmed = _virtualPath.TrimEnd('/');
            int idx = trimmed.LastIndexOf('/');
            string name = idx < 0 ? trimmed : trimmed.Substring(idx + 1);
            return Directory.Exists(_localPath) || _virtualPath.EndsWith("/", StringComparison.Ordinal)
                ? name + "/"
                : name;
        }

        public bool Exists()
        {
            EnsureOpen();
            return File.Exists(_localPath) || Directory.Exists(_localPath);
        }

        public bool IsDirectory()
        {
            EnsureOpen();
            return Directory.Exists(_localPath);
        }

        public bool CanRead()
        {
            EnsureOpen();
            return Exists() && (_mode & ConnectorAccess.READ) != 0;
        }

        public bool CanWrite()
        {
            EnsureOpen();
            return Exists() && (_mode & ConnectorAccess.WRITE) != 0;
        }

        public void Create()
        {
            EnsureWritable();
            if (File.Exists(_localPath) || Directory.Exists(_localPath))
                throw new IOException("File or directory already exists: " + _url);
            string parent = Path.GetDirectoryName(_localPath);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            using (File.Create(_localPath)) { }
        }

        public void Mkdir()
        {
            EnsureWritable();
            if (File.Exists(_localPath) || Directory.Exists(_localPath))
                throw new IOException("File or directory already exists: " + _url);
            Directory.CreateDirectory(_localPath);
        }

        public void Delete()
        {
            EnsureWritable();
            if (File.Exists(_localPath)) File.Delete(_localPath);
            else if (Directory.Exists(_localPath)) Directory.Delete(_localPath, false);
            else throw new IOException("File not found: " + _url);
        }

        public void Rename(string newName)
        {
            EnsureWritable();
            if (string.IsNullOrEmpty(newName) || newName.IndexOf('/') >= 0 || newName.IndexOf('\\') >= 0)
                throw new ArgumentException("Invalid name: " + newName);
            string parent = Path.GetDirectoryName(_localPath);
            string target = Path.Combine(parent ?? Connector.GetFileRootDir(), newName);
            if (File.Exists(_localPath)) File.Move(_localPath, target);
            else if (Directory.Exists(_localPath)) Directory.Move(_localPath, target);
            else throw new IOException("File not found: " + _url);

            bool wasDir = _virtualPath.EndsWith("/", StringComparison.Ordinal);
            string trimmed = _virtualPath.TrimEnd('/');
            int slash = trimmed.LastIndexOf('/');
            string prefix = slash >= 0 ? trimmed.Substring(0, slash + 1) : "";
            SetFromUrl("file:///" + prefix + newName + (wasDir ? "/" : ""));
        }

        public void Truncate(long byteOffset)
        {
            EnsureWritable();
            if (!File.Exists(_localPath)) throw new IOException("File not found: " + _url);
            using (var fs = new FileStream(_localPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
            {
                fs.SetLength(Math.Max(0L, byteOffset));
            }
        }

        public long FileSize()
        {
            EnsureOpen();
            if (Directory.Exists(_localPath)) throw new IOException("Cannot get fileSize of directory");
            if (!File.Exists(_localPath)) return -1L;
            return new FileInfo(_localPath).Length;
        }

        public long DirectorySize(bool includeSubDirs)
        {
            EnsureOpen();
            if (!Directory.Exists(_localPath)) return -1L;
            var opt = includeSubDirs ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            long total = 0;
            foreach (string f in Directory.GetFiles(_localPath, "*", opt))
                total += new FileInfo(f).Length;
            return total;
        }

        public long LastModified()
        {
            EnsureOpen();
            if (!Exists()) return 0L;
            DateTime dt = File.Exists(_localPath) ? File.GetLastWriteTimeUtc(_localPath) : Directory.GetLastWriteTimeUtc(_localPath);
            return (long)(dt - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }

        public string[] List(string filter, bool includeHidden)
        {
            EnsureOpen();
            if (!Directory.Exists(_localPath)) throw new IOException("Not a directory: " + _url);
            Regex rx = null;
            if (!string.IsNullOrEmpty(filter) && filter != "*")
            {
                string pat = "^" + Regex.Escape(filter).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                rx = new Regex(pat, RegexOptions.IgnoreCase);
            }
            var items = new List<string>();
            foreach (string dir in Directory.GetDirectories(_localPath))
            {
                string name = Path.GetFileName(dir);
                if (rx != null && !rx.IsMatch(name)) continue;
                items.Add(name + "/");
            }
            foreach (string file in Directory.GetFiles(_localPath))
            {
                string name = Path.GetFileName(file);
                if (rx != null && !rx.IsMatch(name)) continue;
                items.Add(name);
            }
            return items.ToArray();
        }

        public void SetFileConnection(string fileName)
        {
            EnsureOpen();
            if (string.IsNullOrEmpty(fileName)) throw new ArgumentException("fileName");
            if (fileName == "..")
            {
                string trimmed = _virtualPath.TrimEnd('/');
                int slash = trimmed.LastIndexOf('/');
                if (slash < 0) throw new IOException("Already at root");
                SetFromUrl("file:///" + trimmed.Substring(0, slash + 1));
                return;
            }
            string basePath = _virtualPath.EndsWith("/", StringComparison.Ordinal) ? _virtualPath : _virtualPath + "/";
            SetFromUrl("file:///" + basePath + fileName.TrimStart('/'));
        }

        public Stream OpenInputStream()
        {
            EnsureOpen();
            if ((_mode & ConnectorAccess.READ) == 0) throw new IOException("Connection does not allow reading");
            return new FileStream(_localPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }

        public BinaryReader OpenDataInputStream()
        {
            return new BinaryReader(OpenInputStream(), Encoding.UTF8, false);
        }

        public Stream OpenOutputStream()
        {
            return OpenOutputStream(0L);
        }

        public Stream OpenOutputStream(long byteOffset)
        {
            EnsureWritable();
            string dir = Path.GetDirectoryName(_localPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var fs = new FileStream(_localPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
            if (byteOffset > 0) fs.Seek(byteOffset, SeekOrigin.Begin);
            return fs;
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

        private void EnsureWritable()
        {
            EnsureOpen();
            if ((_mode & ConnectorAccess.WRITE) == 0) throw new IOException("Connection does not allow writing");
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

        // Root directory for JSR-75 file:// connections (wired to LocalFolder\files on UWP).
        public static string FileRootDir;

        public static string GetFileRootDir()
        {
            string root = !string.IsNullOrEmpty(FileRootDir)
                ? FileRootDir
                : Path.Combine(Path.GetTempPath(), "microemu_files");
            Directory.CreateDirectory(root);
            return root;
        }

        public static void EnsureDefaultRoot()
        {
            Directory.CreateDirectory(Path.Combine(GetFileRootDir(), "C"));
        }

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
                return new JFileConnection(name, mode);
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
