// Loads every .class in a jar into a class table. Port of Model.loadJar.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using MicroEmu.Media;

namespace MicroEmu.Interp
{
    public sealed class ClassTable
    {
        private readonly Dictionary<string, JClass> _classes = new Dictionary<string, JClass>();

        public JClass Get(string internalName)
        {
            JClass c;
            return _classes.TryGetValue(internalName, out c) ? c : null;
        }

        public void Add(JClass c)
        {
            _classes[c.Name] = c;
        }

        public IEnumerable<JClass> All { get { return _classes.Values; } }

        public void ResolveSupers()
        {
            foreach (var c in _classes.Values)
            {
                if (c.SuperName != null)
                {
                    c.Super = Get(c.SuperName);
                }
            }
        }
    }

    public static class JarClassLoader
    {
        /// <summary>
        /// Logs the real audio format of every resource in a jar. J2ME games often
        /// mislabel their sound streams, so this scan runs as soon as a jar opens
        /// and shows exactly what the converter will have to handle.
        /// </summary>
        public static void LogAudioResources(byte[] jarData, Action<string> log)
        {
            if (jarData == null || log == null) return;
            try
            {
                using (var ms = new MemoryStream(jarData))
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Read, false))
                {
                    foreach (var entry in zip.Entries)
                    {
                        string name = entry.FullName;
                        if (name.EndsWith("/", StringComparison.Ordinal) || entry.Length == 0) continue;
                        bool audioName = false;
                        string lower = name.ToLowerInvariant();
                        if (lower.EndsWith(".mid") || lower.EndsWith(".midi") || lower.EndsWith(".wav") ||
                            lower.EndsWith(".mp3") || lower.EndsWith(".ogg") || lower.EndsWith(".amr") ||
                            lower.EndsWith(".aac") || lower.EndsWith(".snd") || lower.EndsWith(".bin"))
                            audioName = true;
                        if (!audioName && lower.IndexOf("sound", StringComparison.Ordinal) < 0 &&
                            lower.IndexOf("music", StringComparison.Ordinal) < 0 &&
                            lower.IndexOf("audio", StringComparison.Ordinal) < 0)
                            continue;

                        byte[] data;
                        using (var s = entry.Open())
                        using (var outMs = new MemoryStream())
                        {
                            s.CopyTo(outMs);
                            data = outMs.ToArray();
                        }
                        int off;
                        AudioKind kind = AudioFormatScanner.Scan(data, null, out off);
                        if (kind == AudioKind.Unknown && !audioName) continue;
                        string hdr = data.Length > 0
                            ? BitConverter.ToString(data, 0, Math.Min(12, data.Length)) : "none";
                        log("[Scan] " + name + " -> " + AudioFormatScanner.Name(kind) +
                            "@" + off + " len=" + data.Length + " hdr=" + hdr);
                    }
                }
            }
            catch (Exception ex)
            {
                log("[Scan] failed: " + ex.Message);
            }
        }

        // Optional legacy override for loading CLDC system classes from a real rt.jar (used by
        // runtime-generation tests). The app registers them directly in memory via
        // AotSystemClasses.RegisterSystemClasses and never needs an embedded rt.jar.
        public static Func<Stream> RuntimeProvider;

        // Image.createImage(String) and Class.getResourceAsStream(String) resolve resources through this delegate.
        // Key for loose resource matching: lower case, without spaces, '_' or '-'.
        private static string LooseResourceKey(string name)
        {
            var sb = new System.Text.StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (c == ' ' || c == '_' || c == '-') continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        public static Func<string, byte[]> ResourceLoader(byte[] jarData)
        {
            Dictionary<string, byte[]> exact = null;
            Dictionary<string, byte[]> icase = null;
            Dictionary<string, byte[]> loose = null;
            object sync = new object();
            return name =>
            {
                if (name == null || jarData == null) return null;
                if (exact == null)
                {
                    lock (sync)
                    {
                        if (exact == null)
                        {
                            var map = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                            var imap = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                            var lmap = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                            using (var ms = new MemoryStream(jarData))
                            using (var zip = new ZipArchive(ms, ZipArchiveMode.Read, false))
                            {
                                foreach (var entry in zip.Entries)
                                {
                                    if (entry.Length == 0 && entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                                    string key = entry.FullName.Replace('\\', '/');
                                    using (var s = entry.Open())
                                    using (var outMs = new MemoryStream())
                                    {
                                        s.CopyTo(outMs);
                                        byte[] bytes = outMs.ToArray();
                                        map[key] = bytes;
                                        if (!imap.ContainsKey(key)) imap[key] = bytes;
                                        string lk = LooseResourceKey(key);
                                        if (!lmap.ContainsKey(lk)) lmap[lk] = bytes;
                                    }
                                }
                            }
                            icase = imap;
                            loose = lmap;
                            exact = map;
                        }
                    }
                }
                string entryName = name.Replace('\\', '/');
                while (entryName.StartsWith("/", StringComparison.Ordinal)) entryName = entryName.Substring(1);
                byte[] data;
                if (exact.TryGetValue(entryName, out data)) return data;
                if (icase.TryGetValue(entryName, out data)) return data;
                // Apps often build names from display text ("view post.png") while the jar uses
                // "view_post.png" or "viewpost.png"; match ignoring case, spaces, '_' and '-'.
                if (loose.TryGetValue(LooseResourceKey(entryName), out data)) return data;
                return null;
            };
        }

        public static ClassTable Load(Stream jarStream)
        {
            var table = new ClassTable();
            if (RuntimeProvider != null)
            {
                using (var rt = RuntimeProvider())
                {
                    if (rt != null) AddClasses(table, rt, true);
                }
            }
            else
            {
                AotSystemClasses.RegisterSystemClasses(table);
            }
            if (jarStream != null) AddJar(table, jarStream);
            return table;
        }

        // Adds another jar to an existing class table. Classes in later jars replace earlier ones of
        // the same name, so a full runtime jar can be layered under the MIDlet jar that uses it.
        public static void AddJar(ClassTable table, Stream jarStream)
        {
            AddClasses(table, jarStream, false);
            table.ResolveSupers();
        }

        private static void AddClasses(ClassTable table, Stream jarStream, bool bindAot)
        {
            using (var zip = new ZipArchive(jarStream, ZipArchiveMode.Read, false))
            {
                foreach (var entry in zip.Entries)
                {
                    string full = entry.FullName.Replace('\\', '/');
                    if (!full.EndsWith(".class", StringComparison.Ordinal)) continue;
                    if (full.StartsWith("META-INF/", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(full, "module-info.class", StringComparison.OrdinalIgnoreCase)) continue;
                    byte[] bytes;
                    using (var s = entry.Open())
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        bytes = ms.ToArray();
                    }
                    var cls = ClassParser.Parse(bytes);
                    if (bindAot) AotSystemClasses.BindClass(cls);
                    table.Add(cls);
                }
            }
        }
    }
}
