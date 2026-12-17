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
                parts.Add(Connector.AppRoot);
                trailingSlash = true;
            }
            else
            {
                parts[0] = Connector.CanonicalRootName(parts[0]);
            }

            _virtualPath = string.Join("/", parts.ToArray()) + (trailingSlash ? "/" : "");
            // Roots are shown as drive letters, e.g. file:///E:/ or file:///F:/
            var shown = new List<string>(parts);
            if (shown.Count > 0 && Connector.IsRootName(shown[0])) shown[0] = shown[0] + ":";
            _url = "file:///" + string.Join("/", shown.ToArray()) + (trailingSlash ? "/" : "");
            _localPath = Connector.ResolveLocal(parts);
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

        // Managed id of the UI thread. The MIDlet runs on it, but WinRT file APIs (System.IO on UWP)
        // refuse synchronous calls there, so file work is moved to a background thread.
        public static int UiThreadId = -1;

        public static T OffUi<T>(Func<T> work)
        {
            if (UiThreadId < 0 || System.Environment.CurrentManagedThreadId != UiThreadId) return work();
            return System.Threading.Tasks.Task.Run(work).GetAwaiter().GetResult();
        }

        public static void OffUi(Action work)
        {
            OffUi<bool>(() => { work(); return true; });
        }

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

        // J2ME file roots (FileSystemRegistry.listRoots).
        //   C: the app's own internal storage. Always available, and the default root.
        //   E: and F: folders the user sets by hand (Set E:/Set F: buttons). Until one is set,
        //      they use the app's own folders files\E and files\F.
        public const string AppRoot = "C";
        public const string ManualRootE = "E";
        public const string ManualRootF = "F";
        public static readonly string[] RootUrls = { "C:/", "E:/", "F:/" };

        // Folders the user chose for E: and F: (for example Downloads). Null means not set.
        public static string ManualRootEPath;
        public static string ManualRootFPath;

        public static void SetRootPath(string canonical, string path)
        {
            if (canonical == ManualRootE) ManualRootEPath = path;
            else if (canonical == ManualRootF) ManualRootFPath = path;
        }

        // Full local path for canonical virtual path segments.
        public static string ResolveLocal(IList<string> parts)
        {
            string first = parts.Count > 0 ? parts[0] : null;
            string basePath = null;
            if (first == ManualRootE) basePath = ManualRootEPath;
            else if (first == ManualRootF) basePath = ManualRootFPath;

            string p;
            int start;
            if (!string.IsNullOrEmpty(basePath)) { p = basePath; start = 1; }
            else { p = GetFileRootDir(); start = 0; }

            for (int i = start; i < parts.Count; i++)
            {
                string seg = (i == 0) ? PhysicalRootName(parts[i]) : parts[i];
                p = Path.Combine(p, seg);
            }
            return p;
        }

        public static bool IsRootName(string name)
        {
            return string.Equals(name, AppRoot, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, ManualRootE, StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, ManualRootF, StringComparison.OrdinalIgnoreCase);
        }

        // Matches C, E and F in any case. Other names are kept as they are.
        public static string CanonicalRootName(string name)
        {
            if (string.Equals(name, AppRoot, StringComparison.OrdinalIgnoreCase)) return AppRoot;
            if (string.Equals(name, ManualRootE, StringComparison.OrdinalIgnoreCase)) return ManualRootE;
            if (string.Equals(name, ManualRootF, StringComparison.OrdinalIgnoreCase)) return ManualRootF;
            return name;
        }

        // Folder name under the files root for a canonical root name.
        public static string PhysicalRootName(string canonical)
        {
            return canonical;
        }

        public static void EnsureDefaultRoot()
        {
            string root = GetFileRootDir();
            Directory.CreateDirectory(Path.Combine(root, PhysicalRootName(AppRoot)));
            Directory.CreateDirectory(Path.Combine(root, PhysicalRootName(ManualRootE)));
            Directory.CreateDirectory(Path.Combine(root, PhysicalRootName(ManualRootF)));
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
                return OffUi<IConnection>(() => new JFileConnection(name, mode));
            }

            if (name.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpStreamConnection(name, mode);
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
    }

    public sealed class HttpStreamConnection : IStreamConnection
    {
        private static readonly HttpClient SharedClient = CreateClient();

        private static HttpClient CreateClient()
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true
            };
            var client = new HttpClient(handler);
            client.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
            return client;
        }

        private readonly string _url;
        private readonly Uri _uri;
        private readonly int _mode;
        private string _method = "GET";
        private readonly Dictionary<string, string> _reqHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private MemoryStream _reqBody;
        private HttpResponseMessage _response;
        private Stream _respStream;
        private readonly List<KeyValuePair<string, string>> _respHeaderList = new List<KeyValuePair<string, string>>();
        private readonly Dictionary<string, string> _respHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private bool _closed;

        public HttpStreamConnection(string url, int mode)
        {
            _url = url;
            _uri = new Uri(url);
            _mode = mode;
        }

        public string Url { get { return _url; } }
        public string Protocol { get { return _uri.Scheme; } }
        public string Host { get { return _uri.Host; } }
        public int Port { get { return _uri.Port; } }
        public string File { get { return _uri.AbsolutePath; } }
        public string Ref { get { string f = _uri.Fragment; return string.IsNullOrEmpty(f) ? null : f.TrimStart('#'); } }
        public string Query { get { string q = _uri.Query; return string.IsNullOrEmpty(q) ? null : q.TrimStart('?'); } }

        public string RequestMethod
        {
            get { return _method; }
            set { if (!string.IsNullOrEmpty(value)) _method = value.ToUpperInvariant(); }
        }

        public void SetRequestProperty(string key, string value)
        {
            if (key == null) return;
            if (value == null) _reqHeaders.Remove(key);
            else _reqHeaders[key] = value;
        }

        public string GetRequestProperty(string key)
        {
            if (key == null) return null;
            string v;
            return _reqHeaders.TryGetValue(key, out v) ? v : null;
        }

        public void EnsureResponse()
        {
            if (_closed) throw new IOException("Connection is closed");
            if (_response != null) return;

            var req = new HttpRequestMessage(new HttpMethod(_method), _uri);
            string contentType = null;
            foreach (var kv in _reqHeaders)
            {
                if (string.Equals(kv.Key, "Content-Type", StringComparison.OrdinalIgnoreCase))
                {
                    contentType = kv.Value;
                    continue;
                }
                req.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
            }
            if (_reqBody != null && _reqBody.Length > 0)
            {
                var content = new ByteArrayContent(_reqBody.ToArray());
                if (!string.IsNullOrEmpty(contentType))
                    content.Headers.TryAddWithoutValidation("Content-Type", contentType);
                req.Content = content;
            }

            _response = SharedClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            foreach (var h in _response.Headers)
            {
                string val = string.Join(", ", h.Value);
                _respHeaderList.Add(new KeyValuePair<string, string>(h.Key, val));
                _respHeaders[h.Key] = val;
            }
            if (_response.Content != null)
            {
                foreach (var h in _response.Content.Headers)
                {
                    string val = string.Join(", ", h.Value);
                    _respHeaderList.Add(new KeyValuePair<string, string>(h.Key, val));
                    _respHeaders[h.Key] = val;
                }
            }
        }

        public int GetResponseCode()
        {
            EnsureResponse();
            return (int)_response.StatusCode;
        }

        public string GetResponseMessage()
        {
            EnsureResponse();
            return _response.ReasonPhrase ?? _response.StatusCode.ToString();
        }

        public string GetContentType()
        {
            EnsureResponse();
            string v;
            if (_respHeaders.TryGetValue("Content-Type", out v)) return v;
            return _response.Content != null && _response.Content.Headers.ContentType != null
                ? _response.Content.Headers.ContentType.ToString()
                : null;
        }

        public string GetEncoding()
        {
            EnsureResponse();
            string v;
            return _respHeaders.TryGetValue("Content-Encoding", out v) ? v : null;
        }

        public long GetLength()
        {
            EnsureResponse();
            return _response.Content != null && _response.Content.Headers.ContentLength.HasValue
                ? _response.Content.Headers.ContentLength.Value
                : -1L;
        }

        public string GetHeaderField(string name)
        {
            if (name == null) return null;
            EnsureResponse();
            string v;
            return _respHeaders.TryGetValue(name, out v) ? v : null;
        }

        public string GetHeaderField(int n)
        {
            EnsureResponse();
            return n >= 0 && n < _respHeaderList.Count ? _respHeaderList[n].Value : null;
        }

        public string GetHeaderFieldKey(int n)
        {
            EnsureResponse();
            return n >= 0 && n < _respHeaderList.Count ? _respHeaderList[n].Key : null;
        }

        public int GetHeaderFieldInt(string name, int def)
        {
            string v = GetHeaderField(name);
            int parsed;
            return v != null && int.TryParse(v.Trim(), out parsed) ? parsed : def;
        }

        public long GetHeaderFieldDate(string name, long def)
        {
            string v = GetHeaderField(name);
            DateTimeOffset dto;
            if (v != null && DateTimeOffset.TryParse(v, out dto))
                return dto.ToUnixTimeMilliseconds();
            return def;
        }

        public Stream OpenInputStream()
        {
            EnsureResponse();
            int code = (int)_response.StatusCode;
            if (code >= 400)
                throw new IOException("Response status code does not indicate success: " + code + " (" + _response.ReasonPhrase + ").");
            if (_respStream == null)
                _respStream = _response.Content.ReadAsStreamAsync().GetAwaiter().GetResult();
            return _respStream;
        }

        public BinaryReader OpenDataInputStream()
        {
            return new BinaryReader(OpenInputStream(), Encoding.UTF8, false);
        }

        public Stream OpenOutputStream()
        {
            if (_closed) throw new IOException("Connection is closed");
            if (_reqBody == null) _reqBody = new MemoryStream();
            return new ReqBodyStream(_reqBody);
        }

        public BinaryWriter OpenDataOutputStream()
        {
            return new BinaryWriter(OpenOutputStream(), Encoding.UTF8, true);
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            try { if (_respStream != null) _respStream.Dispose(); } catch { }
            try { if (_response != null) _response.Dispose(); } catch { }
            try { if (_reqBody != null) _reqBody.Dispose(); } catch { }
        }

        private sealed class ReqBodyStream : Stream
        {
            private readonly MemoryStream _target;
            public ReqBodyStream(MemoryStream target) { _target = target; }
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
            public override void Write(byte[] buffer, int offset, int count) { _target.Write(buffer, offset, count); }
        }
    }
}
