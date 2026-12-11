// Reads a MIDlet .jar: the META-INF/MANIFEST.MF attributes and the MIDlet-N entries.
// Plain C# (no UWP types) so it can be tested on any .NET host.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace MicroEmu.Jar
{
    public class MidletEntry
    {
        public string Name;
        public string Icon;
        public string ClassName;
    }

    public class JarInfo
    {
        public string Name;
        public string Vendor;
        public string Version;
        public string MidletMainClass;
        public readonly List<MidletEntry> Midlets = new List<MidletEntry>();
        public readonly List<string> Entries = new List<string>();
        public readonly Dictionary<string, string> Attributes = new Dictionary<string, string>();

        public string Describe(string fileName)
        {
            var sb = new StringBuilder();
            sb.AppendLine("File: " + fileName);
            sb.AppendLine("MIDlet-Name: " + (Name ?? "(none)"));
            sb.AppendLine("Vendor: " + (Vendor ?? "(none)"));
            sb.AppendLine("MIDlet-Version: " + (Version ?? "(none)"));
            sb.AppendLine("Entries in jar: " + Entries.Count);
            sb.AppendLine();
            if (Midlets.Count == 0) sb.AppendLine("No MIDlet-1 entry found in the manifest.");
            foreach (var m in Midlets)
            {
                sb.AppendLine("MIDlet: " + m.Name + "  class " + m.ClassName);
            }
            sb.AppendLine();
            sb.AppendLine("Bytecode is not run yet: the interpreter is still to be ported.");
            return sb.ToString();
        }
    }

    public static class JarReader
    {
        public static JarInfo Read(Stream jarStream)
        {
            var info = new JarInfo();
            using (var zip = new ZipArchive(jarStream, ZipArchiveMode.Read, false))
            {
                ZipArchiveEntry manifest = null;
                foreach (var entry in zip.Entries)
                {
                    info.Entries.Add(entry.FullName);
                    if (string.Equals(entry.FullName, "META-INF/MANIFEST.MF", StringComparison.OrdinalIgnoreCase))
                    {
                        manifest = entry;
                    }
                }
                if (manifest != null)
                {
                    string text;
                    using (var s = manifest.Open())
                    using (var reader = new StreamReader(s, Encoding.UTF8))
                    {
                        text = reader.ReadToEnd();
                    }
                    Fill(info, ParseManifest(text));
                }
            }
            return info;
        }

        // Manifest lines are "Key: value". A line starting with a space continues the previous value.
        public static Dictionary<string, string> ParseManifest(string text)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string currentKey = null;
            foreach (var raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                if (raw.Length == 0) { currentKey = null; continue; }
                if (raw[0] == ' ' && currentKey != null)
                {
                    result[currentKey] += raw.Substring(1);
                    continue;
                }
                int colon = raw.IndexOf(':');
                if (colon <= 0) continue;
                currentKey = raw.Substring(0, colon).Trim();
                string value = raw.Length > colon + 1 ? raw.Substring(colon + 1).TrimStart(' ') : "";
                result[currentKey] = value;
            }
            return result;
        }

        private static void Fill(JarInfo info, Dictionary<string, string> manifest)
        {
            foreach (var kv in manifest) info.Attributes[kv.Key] = kv.Value;
            string v;
            if (manifest.TryGetValue("MIDlet-Name", out v)) info.Name = v;
            if (manifest.TryGetValue("MIDlet-Vendor", out v)) info.Vendor = v;
            if (manifest.TryGetValue("MIDlet-Version", out v)) info.Version = v;
            if (manifest.TryGetValue("MIDlet-Main-Class", out v)) info.MidletMainClass = v;

            for (int i = 1; i < 100; i++)
            {
                string value;
                if (!manifest.TryGetValue("MIDlet-" + i, out value)) continue;
                var parts = value.Split(',');
                var m = new MidletEntry();
                m.Name = parts.Length > 0 ? parts[0].Trim() : "";
                m.Icon = parts.Length > 1 ? parts[1].Trim() : "";
                m.ClassName = parts.Length > 2 ? parts[2].Trim() : "";
                info.Midlets.Add(m);
            }
        }
    }
}
