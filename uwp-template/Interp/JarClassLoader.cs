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
        public static ClassTable Load(Stream jarStream)
        {
            var table = new ClassTable();
            using (var zip = new ZipArchive(jarStream, ZipArchiveMode.Read, false))
            {
                foreach (var entry in zip.Entries)
                {
                    if (!entry.FullName.EndsWith(".class", StringComparison.Ordinal)) continue;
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
            table.ResolveSupers();
            return table;
        }
    }
}
