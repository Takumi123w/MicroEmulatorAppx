// Bridge from interpreted javax.microedition code (MIDlet, Canvas, Graphics, Display) to the C# lcdui classes.
// Interpreted classes that extend Canvas get an InterpCanvas delegate, which forwards paint and key callbacks
// into the interpreter. Calls the interpreted code makes on Graphics, Canvas and Display go to the wrappers here.
using System;
using System.Collections.Generic;
using MicroEmu.Lcdui;

namespace MicroEmu.Interp
{
    // A javax.microedition.lcdui.Graphics as seen by interpreted code.
    public sealed class JGraphics
    {
        public readonly Graphics G;
        public JGraphics(Graphics g) { G = g; }
    }

    // A javax.microedition.lcdui.Display as seen by interpreted code (the single session display).
    public sealed class JDisplay { }

    // The MIDlet part of an interpreted MIDlet object.
    public sealed class MidletState
    {
        public bool Destroyed;
    }

    // The Canvas part of an interpreted Canvas object: a real lcdui Canvas whose callbacks run interpreted code.
    public sealed class InterpCanvas : GameCanvas
    {
        private readonly Vm _vm;
        private readonly JObject _self;

        public InterpCanvas(Vm vm, JObject self) : base(false)
        {
            _vm = vm;
            _self = self;
        }

        public JObject Self { get { return _self; } }

        private void Call(string name, string desc, params object[] args)
        {
            _vm.InvokeVirtualInternal(182, _self, "javax/microedition/lcdui/Canvas", name, desc, args);
        }

        protected internal override void Paint(Graphics g)
        {
            Call("paint", "(Ljavax/microedition/lcdui/Graphics;)V", new JGraphics(g));
        }

        protected override void KeyPressed(int keyCode) { Call("keyPressed", "(I)V", keyCode); }
        protected override void KeyReleased(int keyCode) { Call("keyReleased", "(I)V", keyCode); }
        protected override void KeyRepeated(int keyCode) { Call("keyRepeated", "(I)V", keyCode); }
        protected override void PointerPressed(int x, int y) { Call("pointerPressed", "(II)V", x, y); }
        protected override void PointerReleased(int x, int y) { Call("pointerReleased", "(II)V", x, y); }
        protected override void PointerDragged(int x, int y) { Call("pointerDragged", "(II)V", x, y); }
    }

    public static class Javax
    {
        // The one lcdui display the session shows; the app paints its bitmap from this.
        public static readonly MicroEmu.Lcdui.Display LcduiDisplay = new MicroEmu.Lcdui.Display();

        private static readonly Dictionary<string, object> Constants = new Dictionary<string, object>
        {
            { "javax/microedition/lcdui/Graphics.SOLID", 0 },
            { "javax/microedition/lcdui/Graphics.DOTTED", 1 },
            { "javax/microedition/lcdui/Graphics.HCENTER", 1 },
            { "javax/microedition/lcdui/Graphics.VCENTER", 2 },
            { "javax/microedition/lcdui/Graphics.LEFT", 4 },
            { "javax/microedition/lcdui/Graphics.RIGHT", 8 },
            { "javax/microedition/lcdui/Graphics.TOP", 16 },
            { "javax/microedition/lcdui/Graphics.BOTTOM", 32 },
            { "javax/microedition/lcdui/Graphics.BASELINE", 64 },
            { "javax/microedition/lcdui/Canvas.UP", GameAction.UP },
            { "javax/microedition/lcdui/Canvas.DOWN", GameAction.DOWN },
            { "javax/microedition/lcdui/Canvas.LEFT", GameAction.LEFT },
            { "javax/microedition/lcdui/Canvas.RIGHT", GameAction.RIGHT },
            { "javax/microedition/lcdui/Canvas.FIRE", GameAction.FIRE },
            { "javax/microedition/lcdui/Canvas.GAME_A", GameAction.GAME_A },
            { "javax/microedition/lcdui/Canvas.GAME_B", GameAction.GAME_B },
            { "javax/microedition/lcdui/Canvas.GAME_C", GameAction.GAME_C },
            { "javax/microedition/lcdui/Canvas.GAME_D", GameAction.GAME_D },
            { "javax/microedition/lcdui/Canvas.KEY_NUM0", GameAction.KEY_NUM0 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM5", GameAction.KEY_NUM5 },
            { "javax/microedition/lcdui/Canvas.KEY_STAR", GameAction.KEY_STAR },
            { "javax/microedition/lcdui/Canvas.KEY_POUND", GameAction.KEY_POUND },
            { "javax/microedition/lcdui/Font.STYLE_PLAIN", 0 },
            { "javax/microedition/lcdui/Font.STYLE_BOLD", 1 },
            { "javax/microedition/lcdui/Font.FACE_SYSTEM", 0 },
            { "javax/microedition/lcdui/Font.SIZE_MEDIUM", 0 },
            { "javax/microedition/lcdui/game/GameCanvas.UP", 1 },
            { "javax/microedition/lcdui/game/GameCanvas.DOWN", 2 },
            { "javax/microedition/lcdui/game/GameCanvas.LEFT", 4 },
            { "javax/microedition/lcdui/game/GameCanvas.RIGHT", 8 },
            { "javax/microedition/lcdui/game/GameCanvas.FIRE", 16 },
            { "javax/microedition/lcdui/game/GameCanvas.GAME_A", 32 },
            { "javax/microedition/lcdui/game/GameCanvas.GAME_B", 64 },
            { "javax/microedition/lcdui/game/GameCanvas.GAME_C", 128 },
            { "javax/microedition/lcdui/game/GameCanvas.GAME_D", 256 },
        };

        public static object GetStatic(string owner, string name)
        {
            object v;
            if (Constants.TryGetValue(owner + "." + name, out v)) return v;
            throw new MissingFieldException(owner + "." + name + " is not supported yet");
        }

        public static bool IsHost(object o)
        {
            return o is JGraphics || o is JDisplay || o is InterpCanvas || o is MidletState
                   || o is MicroEmu.Lcdui.Image;
        }

        public static object InvokeStatic(Vm vm, string owner, string name, string desc, object[] args)
        {
            if (owner == "javax/microedition/lcdui/Display" && name == "getDisplay" && desc == "(Ljavax/microedition/midlet/MIDlet;)Ljavax/microedition/lcdui/Display;")
            {
                return new JDisplay();
            }
            if (owner == "javax/microedition/lcdui/Image" && name == "createImage")
            {
                switch (desc)
                {
                    case "([B)Ljavax/microedition/lcdui/Image;":
                        return MicroEmu.Lcdui.Image.CreateImage((byte[])args[0]);
                    case "([BII)Ljavax/microedition/lcdui/Image;":
                        return MicroEmu.Lcdui.Image.CreateImage((byte[])args[0], (int)args[1], (int)args[2]);
                    case "(Ljava/lang/String;)Ljavax/microedition/lcdui/Image;":
                        return MicroEmu.Lcdui.Image.CreateImage((string)args[0]);
                    case "(II)Ljavax/microedition/lcdui/Image;":
                        return MicroEmu.Lcdui.Image.CreateImage((int)args[0], (int)args[1]);
                    case "(Ljavax/microedition/lcdui/Image;)Ljavax/microedition/lcdui/Image;":
                        return MicroEmu.Lcdui.Image.CreateImage((MicroEmu.Lcdui.Image)args[0]);
                }
            }
            throw new MissingMethodException(owner + "." + name + desc + " is not supported yet");
        }

        public static object InvokeOnHost(Vm vm, object host, string owner, string name, string desc, object[] a)
        {
            var g = host as JGraphics;
            if (g != null) return GraphicsCall(g.G, name, desc, a);

            var image = host as MicroEmu.Lcdui.Image;
            if (image != null)
            {
                switch (name + desc)
                {
                    case "getWidth()I": return image.Width;
                    case "getHeight()I": return image.Height;
                    case "isMutable()Z": return image.IsMutable ? 1 : 0;
                    case "getGraphics()Ljavax/microedition/lcdui/Graphics;":
                        return new JGraphics(image.GetGraphics());
                }
                throw new MissingMethodException("Image." + name + desc + " is not supported yet");
            }

            var c = host as InterpCanvas;
            if (c != null) return CanvasCall(c, name, desc, a);

            var m = host as MidletState;
            if (m != null) return MidletCall(m, name, desc, a);

            if (host is JDisplay) return DisplayCall(name, desc, a);

            throw new MissingMethodException(owner + "." + name + desc);
        }

        private static object GraphicsCall(Graphics g, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "setColor(I)V": g.SetColor((int)a[0]); return null;
                case "setColor(III)V": g.SetColor((int)a[0], (int)a[1], (int)a[2]); return null;
                case "setGrayScale(I)V": g.SetGrayScale((int)a[0]); return null;
                case "getColor()I": return g.Color;
                case "fillRect(IIII)V": g.FillRect((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawRect(IIII)V": g.DrawRect((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawLine(IIII)V": g.DrawLine((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawString(Ljava/lang/String;III)V": g.DrawString((string)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawChar(CIII)V": g.DrawChar((char)(int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "translate(II)V": g.Translate((int)a[0], (int)a[1]); return null;
                case "setClip(IIII)V": g.SetClip((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "clipRect(IIII)V": g.ClipRect((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "getClipX()I": return g.ClipX;
                case "getClipY()I": return g.ClipY;
                case "getClipWidth()I": return g.ClipWidth;
                case "getClipHeight()I": return g.ClipHeight;
                case "getFont()Ljavax/microedition/lcdui/Font;": return g.GetFont();
                case "setFont(Ljavax/microedition/lcdui/Font;)V": g.SetFont((Font)a[0]); return null;
                case "drawImage(Ljavax/microedition/lcdui/Image;III)V":
                    g.DrawImage((MicroEmu.Lcdui.Image)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawRegion(Ljavax/microedition/lcdui/Image;IIIIIIII)V":
                    g.DrawRegion((MicroEmu.Lcdui.Image)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4],
                                 (int)a[5], (int)a[6], (int)a[7], (int)a[8]); return null;
            }
            throw new MissingMethodException("Graphics." + name + desc + " is not supported yet");
        }

        private static object CanvasCall(InterpCanvas c, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getWidth()I": return c.Width;
                case "getHeight()I": return c.Height;
                case "repaint()V": c.Repaint(); return null;
                case "serviceRepaints()V": return null;
                case "setFullScreenMode(Z)V": c.SetFullScreenMode((int)a[0] != 0); return null;
                case "getGameAction(I)I": return c.GetGameAction((int)a[0]);
                case "getKeyCode(I)I": return c.GetKeyCode((int)a[0]);
                case "isDoubleBuffered()Z": return 1;
                case "getGraphics()Ljavax/microedition/lcdui/Graphics;": return new JGraphics(c.GetGraphics());
                case "flushGraphics()V": c.FlushGraphics(); return null;
                case "flushGraphics(IIII)V": c.FlushGraphics((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "getKeyStates()I": return c.GetKeyStates();
            }
            // The default Canvas callbacks do nothing, so an interpreted subclass that does not override them is fine.
            switch (name)
            {
                case "keyPressed":
                case "keyReleased":
                case "keyRepeated":
                case "pointerPressed":
                case "pointerReleased":
                case "pointerDragged":
                case "showNotify":
                case "hideNotify":
                case "sizeChanged":
                    return null;
            }
            throw new MissingMethodException("Canvas." + name + desc + " is not supported yet");
        }

        private static object MidletCall(MidletState m, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "notifyDestroyed()V": m.Destroyed = true; return null;
                case "getAppProperty(Ljava/lang/String;)Ljava/lang/String;": return null;
                case "notifyPaused()V": return null;
                case "resumeRequest()V": return null;
            }
            throw new MissingMethodException("MIDlet." + name + desc + " is not supported yet");
        }

        private static object DisplayCall(string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "setCurrent(Ljavax/microedition/lcdui/Displayable;)V":
                {
                    InterpCanvas target = null;
                    var jo = a[0] as JObject;
                    if (jo != null) target = jo.Host as InterpCanvas;
                    else if (a[0] is InterpCanvas) target = (InterpCanvas)a[0];
                    if (a[0] != null && target == null) throw new NotSupportedException("only Canvas screens are supported yet");
                    LcduiDisplay.SetCurrent(target);
                    return null;
                }
            }
            throw new MissingMethodException("Display." + name + desc + " is not supported yet");
        }

        // Runs a MIDlet from a manifest class name (dotted), as the app does for MIDlet-1. Returns the VM.
        public static Vm StartMidlet(ClassTable table, string dottedClassName)
        {
            var vm = new Vm(table);
            string internalName = dottedClassName.Trim().Replace('.', '/');
            var midlet = vm.NewInstance(internalName, "()V");
            vm.InvokeVirtualInternal(182, midlet, "javax/microedition/midlet/MIDlet", "startApp", "()V", new object[0]);
            return vm;
        }

        // Same, with jar resources wired for Image.createImage(String).
        public static Vm StartMidlet(ClassTable table, string dottedClassName, Func<string, byte[]> resourceLoader)
        {
            MicroEmu.Lcdui.Image.ResourceLoader = resourceLoader;
            return StartMidlet(table, dottedClassName);
        }
    }
}
