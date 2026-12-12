// Minimal JSR-184 (javax.microedition.m3g) shim. A full 3D pipeline is out of scope for the C#
// port, but real MIDlets construct Transforms, Worlds, Meshes and a Graphics3D before showing their
// own lcdui screens. These host objects let that setup run: constructors and calls are harmless and
// return default values, so the app's 2D UI and game loop still work.
using System;

namespace MicroEmu.Interp
{
    public sealed class JM3GObject
    {
        public readonly string ClassName;
        public JM3GObject(string className) { ClassName = className; }
    }

    public static class M3g
    {
        public const string Prefix = "javax/microedition/m3g/";

        public static bool IsM3g(string className)
        {
            return className != null && className.StartsWith(Prefix, StringComparison.Ordinal);
        }

        public static object New(string className)
        {
            return new JM3GObject(className);
        }

        // Default return value for a Java descriptor, when the method has no meaningful M3G state.
        public static object DefaultReturn(string desc)
        {
            int close = desc.IndexOf(')');
            if (close < 0 || close + 1 >= desc.Length) return null;
            switch (desc[close + 1])
            {
                case 'I': case 'Z': case 'B': case 'C': case 'S': return 0;
                case 'J': return 0L;
                case 'F': return 0f;
                case 'D': return 0.0;
                default: return null;
            }
        }
    }
}
