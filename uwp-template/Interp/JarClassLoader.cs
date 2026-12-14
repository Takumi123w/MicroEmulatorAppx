// Loads every .class in a jar into a class table. Port of Model.loadJar.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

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
        // Supplies rt.jar, the CLDC runtime written in Java (uwp-template/Runtime). Every loaded jar gets
        // these classes unless it defines the same name. Returns null when no runtime is available.
        public static Func<Stream> RuntimeProvider;

        // Image.createImage(String) and Class.getResourceAsStream(String) resolve resources through this delegate.
        public static Func<string, byte[]> ResourceLoader(byte[] jarData)
        {
            Dictionary<string, byte[]> exact = null;
            Dictionary<string, byte[]> icase = null;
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
                                    }
                                }
                            }
                            icase = imap;
                            exact = map;
                        }
                    }
                }
                string entryName = name.Replace('\\', '/');
                while (entryName.StartsWith("/", StringComparison.Ordinal)) entryName = entryName.Substring(1);
                byte[] data;
                if (exact.TryGetValue(entryName, out data)) return data;
                if (icase.TryGetValue(entryName, out data)) return data;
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
                    if (rt != null) AddClasses(table, rt);
                }
            }
            AddJar(table, jarStream);
            return table;
        }

        // Adds another jar to an existing class table. Classes in later jars replace earlier ones of
        // the same name, so a full runtime jar can be layered under the MIDlet jar that uses it.
        public static void AddJar(ClassTable table, Stream jarStream)
        {
            AddClasses(table, jarStream);
            table.ResolveSupers();
        }

        private static void AddClasses(ClassTable table, Stream jarStream)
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
                    table.Add(ClassParser.Parse(bytes));
                }
            }
        }
    }
}
