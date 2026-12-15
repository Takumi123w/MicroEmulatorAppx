// Minimal JSR-184 (javax.microedition.m3g) shim. A full 3D pipeline is out of scope for the C#
// port, but real MIDlets construct Transforms, Worlds, Meshes and a Graphics3D before showing their
// own lcdui screens. Tracks Graphics3D target binding and Background color so clear()/render(World)
// clear the 3D viewport to the expected background color (default black) instead of leaving white.
using System;
using MicroEmu.Lcdui;

namespace MicroEmu.Interp
{
    public sealed class JM3GObject
    {
        public readonly string ClassName;
        public JGraphics BoundTarget;
        public int BgColor;
        public bool ColorClearEnabled = true;
        public JM3GObject WorldBackground;
        public int ViewportX, ViewportY, ViewportW, ViewportH;
        public bool HasViewport;

        public JM3GObject(string className) { ClassName = className; }
    }

    public static class M3g
    {
        public const string Prefix = "javax/microedition/m3g/";
        private static readonly JM3GObject _graphics3D = new JM3GObject("javax/microedition/m3g/Graphics3D");

        public static bool IsM3g(string className)
        {
            return className != null && className.StartsWith(Prefix, StringComparison.Ordinal);
        }

        public static object New(string className)
        {
            if (className == "javax/microedition/m3g/Graphics3D") return _graphics3D;
            return new JM3GObject(className);
        }

        public static object InvokeVirtual(JM3GObject recv, string name, string desc, object[] args)
        {
            if (recv == null) return DefaultReturn(desc);
            switch (recv.ClassName)
            {
                case "javax/microedition/m3g/Graphics3D":
                    return Graphics3DCall(recv, name, desc, args);
                case "javax/microedition/m3g/Background":
                    if (name == "setColor" && desc == "(I)V" && args.Length > 0)
                    {
                        recv.BgColor = (int)args[0];
                        return null;
                    }
                    if (name == "getColor" && desc == "()I") return recv.BgColor;
                    if (name == "setColorClearEnable" && desc == "(Z)V" && args.Length > 0)
                    {
                        recv.ColorClearEnabled = (int)args[0] != 0;
                        return null;
                    }
                    if (name == "isColorClearEnabled" && desc == "()Z") return recv.ColorClearEnabled ? 1 : 0;
                    break;
                case "javax/microedition/m3g/World":
                    if (name == "setBackground" && desc == "(Ljavax/microedition/m3g/Background;)V" && args.Length > 0)
                    {
                        recv.WorldBackground = args[0] as JM3GObject;
                        return null;
                    }
                    if (name == "getBackground" && desc == "()Ljavax/microedition/m3g/Background;")
                        return recv.WorldBackground;
                    break;
            }
            return DefaultReturn(desc);
        }

        private static object Graphics3DCall(JM3GObject g3d, string name, string desc, object[] args)
        {
            switch (name)
            {
                case "bindTarget":
                    if (args != null && args.Length > 0)
                    {
                        g3d.BoundTarget = args[0] as JGraphics;
                    }
                    return null;
                case "releaseTarget":
                    g3d.BoundTarget = null;
                    return null;
                case "getTarget":
                    return g3d.BoundTarget;
                case "setViewport":
                    if (args != null && args.Length >= 4)
                    {
                        g3d.ViewportX = (int)args[0];
                        g3d.ViewportY = (int)args[1];
                        g3d.ViewportW = (int)args[2];
                        g3d.ViewportH = (int)args[3];
                        g3d.HasViewport = true;
                    }
                    return null;
                case "getViewportX": return g3d.HasViewport ? g3d.ViewportX : 0;
                case "getViewportY": return g3d.HasViewport ? g3d.ViewportY : 0;
                case "getViewportWidth": return g3d.HasViewport ? g3d.ViewportW : Displayable.ScreenWidth;
                case "getViewportHeight": return g3d.HasViewport ? g3d.ViewportH : Displayable.ScreenHeight;
                case "clear":
                {
                    var bg = (args != null && args.Length > 0) ? args[0] as JM3GObject : null;
                    if (bg == null || bg.ColorClearEnabled)
                    {
                        ClearTarget(g3d, bg != null ? bg.BgColor : 0);
                    }
                    return null;
                }
                case "render":
                    if (desc == "(Ljavax/microedition/m3g/World;)V" && args != null && args.Length > 0)
                    {
                        var world = args[0] as JM3GObject;
                        var bg = world != null ? world.WorldBackground : null;
                        if (bg == null || bg.ColorClearEnabled)
                        {
                            ClearTarget(g3d, bg != null ? bg.BgColor : 0);
                        }
                    }
                    return null;
            }
            return DefaultReturn(desc);
        }

        private static void ClearTarget(JM3GObject g3d, int argb)
        {
            if (g3d.BoundTarget == null || g3d.BoundTarget.G == null) return;
            Graphics g = g3d.BoundTarget.G;
            int prevColor = g.Color;
            g.SetColor(argb & 0x00FFFFFF);
            if (g3d.HasViewport && g3d.ViewportW > 0 && g3d.ViewportH > 0)
            {
                g.FillRect(g3d.ViewportX - g.TranslateX, g3d.ViewportY - g.TranslateY, g3d.ViewportW, g3d.ViewportH);
            }
            else
            {
                g.FillRect(g.ClipX, g.ClipY, g.ClipWidth, g.ClipHeight);
            }
            g.SetColor(prevColor);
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
