// Bridge from interpreted javax.microedition code (MIDlet, Canvas, Graphics, Display) to the C# lcdui classes.
// Interpreted classes that extend Canvas get an InterpCanvas delegate, which forwards paint and key callbacks
// into the interpreter. Calls the interpreted code makes on Graphics, Canvas and Display go to the wrappers here.
using System;
using System.Collections.Generic;
using MicroEmu.Lcdui;
using MicroEmu.Lcdui.Game;

namespace MicroEmu.Interp
{
    // A javax.microedition.lcdui.Graphics as seen by interpreted code.
    public sealed class JGraphics
    {
        public readonly Graphics G;
        public JGraphics(Graphics g) { G = g; }
    }

    // A com.nokia.mid.ui.DirectGraphics wrapper around Graphics.
    public sealed class JDirectGraphics
    {
        public readonly Graphics G;
        public JDirectGraphics(Graphics g) { G = g; }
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
        private readonly bool _game;
        private readonly bool _overridesPaint;
        private bool _hasFlushed;

        // game: the interpreted class extends javax.microedition.lcdui.game.GameCanvas (front-buffer
        // display, key states) rather than a plain Canvas (paint callback).
        public InterpCanvas(Vm vm, JObject self, bool game) : base(false)
        {
            _vm = vm;
            _self = self;
            _game = game;
            if (game && vm != null && self != null)
            {
                var pm = vm.FindMethod(self.Cls, "paint", "(Ljavax/microedition/lcdui/Graphics;)V");
                _overridesPaint = pm != null && pm.Owner != null &&
                    pm.Owner.Name != "javax/microedition/lcdui/game/GameCanvas" &&
                    pm.Owner.Name != "javax/microedition/lcdui/Canvas";
            }
        }

        public override bool ShowsFrontBuffer { get { return _game && (_hasFlushed || !_overridesPaint); } }

        internal void MarkFlushed() { _hasFlushed = true; }

        public JObject Self { get { return _self; } }

        private void Call(string name, string desc, params object[] args)
        {
            _vm.InvokeVirtualInternal(182, _self, "javax/microedition/lcdui/Canvas", name, desc, args);
        }

        protected internal override void Paint(Graphics g)
        {
            bool prev = Vm.SuppressYield;
            Vm.SuppressYield = true;
            try
            {
                Call("paint", "(Ljavax/microedition/lcdui/Graphics;)V", new JGraphics(g));
            }
            finally
            {
                Vm.SuppressYield = prev;
            }
        }

        private bool _loggedTornPaint;
        private int _dbgPaintFrames;
        private int _dbgSkippedFrames;
        private long _dbgLastLogTicks;
        private long _dbgPaintTicksTotal;

        private void Log2DStats(bool ok, bool skipped, long elapsedTicks)
        {
            if (ok) { _dbgPaintFrames++; _dbgPaintTicksTotal += elapsedTicks; }
            if (skipped) _dbgSkippedFrames++;
            long now = DateTime.UtcNow.Ticks;
            long prev = _dbgLastLogTicks;
            if (prev == 0) { _dbgLastLogTicks = now; Javax._dbgGfxTicks = 0; Javax._dbgGfxCalls = 0; return; }
            if (now - prev < TimeSpan.TicksPerSecond) return;
            _dbgLastLogTicks = now;
            long avgMs = _dbgPaintFrames > 0 ? (_dbgPaintTicksTotal / _dbgPaintFrames) / TimeSpan.TicksPerMillisecond : 0;
            long avgGfxMs = _dbgPaintFrames > 0 ? (Javax._dbgGfxTicks / _dbgPaintFrames) / TimeSpan.TicksPerMillisecond : 0;
            int avgGfxCalls = _dbgPaintFrames > 0 ? Javax._dbgGfxCalls / _dbgPaintFrames : 0;
            string cls = _self != null && _self.Cls != null ? _self.Cls.Name : "?";
            Vm.Log("[Gameplay 2D] screen=" + cls +
                   " mode=" + (ShowsFrontBuffer ? "GameCanvas" : "Canvas") +
                   " fps=" + _dbgPaintFrames +
                   " skipped=" + _dbgSkippedFrames +
                   " paintMs=" + avgMs +
                   " gfxMs=" + avgGfxMs +
                   " gfxCalls=" + avgGfxCalls +
                   " size=" + Displayable.ScreenWidth + "x" + Displayable.ScreenHeight);
            _dbgPaintFrames = 0;
            _dbgSkippedFrames = 0;
            _dbgPaintTicksTotal = 0;
            Javax._dbgGfxTicks = 0;
            Javax._dbgGfxCalls = 0;
        }

        protected internal override bool TryPaint(Graphics g)
        {
            bool prev = Vm.SuppressYield;
            Vm.SuppressYield = true;
            long t0 = DateTime.UtcNow.Ticks;
            try
            {
                object unused;
                bool ok = _vm.TryInvokeVirtualInternal(12, 182, _self, "javax/microedition/lcdui/Canvas",
                    "paint", "(Ljavax/microedition/lcdui/Graphics;)V", new object[] { new JGraphics(g) }, out unused);
                Log2DStats(ok, !ok, DateTime.UtcNow.Ticks - t0);
                return ok;
            }
            catch (JavaThrow jt)
            {
                // Under true dual-core execution, classic MIDP games that iterate a Vector
                // with size()/elementAt(i) in paint() without locking can race against their
                // run() thread shrinking the Vector mid-frame. Drop that single torn frame
                // rather than killing the MIDlet.
                if (IsVectorRaceInPaint(jt))
                {
                    if (!_loggedTornPaint)
                    {
                        _loggedTornPaint = true;
                        Vm.Log("[DualCore] Skipped torn paint frame due to concurrent Vector resize: " + jt.Message);
                    }
                    Log2DStats(false, true, DateTime.UtcNow.Ticks - t0);
                    return false;
                }
                throw;
            }
            finally
            {
                Vm.SuppressYield = prev;
            }
        }

        private static bool IsVectorRaceInPaint(JavaThrow jt)
        {
            if (jt == null || jt.Message == null ||
                jt.Message.IndexOf("ArrayIndexOutOfBoundsException", StringComparison.Ordinal) < 0)
                return false;
            foreach (string fr in jt.JavaFrames)
            {
                if (fr.StartsWith("java/util/Vector.", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private bool _loggedInputRace;

        private void CallInput(string name, string desc, params object[] args)
        {
            try
            {
                Call(name, desc, args);
            }
            catch (JavaThrow jt)
            {
                // Under dual-core execution, input arriving from the UI thread while the game
                // thread is mid-transition (e.g. unloading/loading HUD bitmaps or resizing a
                // Vector) can hit a transient NullPointerException or ArrayIndexOutOfBoundsException.
                // Drop that single input event instead of killing the MIDlet.
                if (IsTransientUiRace(jt))
                {
                    if (!_loggedInputRace)
                    {
                        _loggedInputRace = true;
                        Vm.Log("[DualCore] Ignored transient " + name + " race: " + jt.Message);
                    }
                    return;
                }
                throw;
            }
        }

        private static bool IsTransientUiRace(JavaThrow jt)
        {
            if (jt == null || jt.Message == null) return false;
            return jt.Message.IndexOf("NullPointerException", StringComparison.Ordinal) >= 0 ||
                   jt.Message.IndexOf("ArrayIndexOutOfBoundsException", StringComparison.Ordinal) >= 0;
        }

        protected override void KeyPressed(int keyCode) { CallInput("keyPressed", "(I)V", keyCode); }
        protected override void KeyReleased(int keyCode) { CallInput("keyReleased", "(I)V", keyCode); }
        protected override void KeyRepeated(int keyCode) { CallInput("keyRepeated", "(I)V", keyCode); }
        protected override void PointerPressed(int x, int y) { CallInput("pointerPressed", "(II)V", x, y); }
        protected override void PointerReleased(int x, int y) { CallInput("pointerReleased", "(II)V", x, y); }
        protected override void PointerDragged(int x, int y) { CallInput("pointerDragged", "(II)V", x, y); }
    }

    public static class Javax
    {
        // The one lcdui display the session shows; the app paints its bitmap from this.
        public static readonly MicroEmu.Lcdui.Display LcduiDisplay = new MicroEmu.Lcdui.Display();

        // Manifest attributes of the running jar, for MIDlet.getAppProperty(). The host fills this
        // before starting the MIDlet, exactly as the UWP start screen does.
        public static System.Collections.Generic.Dictionary<string, string> AppProperties;

        private sealed class InterpretedCommandListener : ICommandListener
        {
            private readonly Vm _vm;
            private readonly JObject _listenerObj;
            private readonly object _commandRef;
            private readonly object _displayableRef;

            public InterpretedCommandListener(Vm vm, JObject listenerObj, object commandRef, object displayableRef)
            {
                _vm = vm;
                _listenerObj = listenerObj;
                _commandRef = commandRef;
                _displayableRef = displayableRef;
            }

            public void CommandAction(Command command, Displayable displayable)
            {
                _vm.InvokeVirtualInternal(
                    185,
                    _listenerObj,
                    "javax/microedition/lcdui/CommandListener",
                    "commandAction",
                    "(Ljavax/microedition/lcdui/Command;Ljavax/microedition/lcdui/Displayable;)V",
                    new object[] { _commandRef ?? command, _displayableRef ?? WrapDisplayable(displayable) });
            }
        }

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
            { "javax/microedition/lcdui/Canvas.KEY_NUM1", GameAction.KEY_NUM1 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM2", GameAction.KEY_NUM2 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM3", GameAction.KEY_NUM3 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM4", GameAction.KEY_NUM4 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM5", GameAction.KEY_NUM5 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM6", GameAction.KEY_NUM6 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM7", GameAction.KEY_NUM7 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM8", GameAction.KEY_NUM8 },
            { "javax/microedition/lcdui/Canvas.KEY_NUM9", GameAction.KEY_NUM9 },
            { "javax/microedition/lcdui/Canvas.KEY_STAR", GameAction.KEY_STAR },
            { "javax/microedition/lcdui/Canvas.KEY_POUND", GameAction.KEY_POUND },
            { "javax/microedition/lcdui/Font.STYLE_PLAIN", Font.STYLE_PLAIN },
            { "javax/microedition/lcdui/Font.STYLE_BOLD", Font.STYLE_BOLD },
            { "javax/microedition/lcdui/Font.STYLE_ITALIC", Font.STYLE_ITALIC },
            { "javax/microedition/lcdui/Font.STYLE_UNDERLINED", Font.STYLE_UNDERLINED },
            { "javax/microedition/lcdui/Font.FACE_SYSTEM", Font.FACE_SYSTEM },
            { "javax/microedition/lcdui/Font.FACE_MONOSPACE", Font.FACE_MONOSPACE },
            { "javax/microedition/lcdui/Font.FACE_PROPORTIONAL", Font.FACE_PROPORTIONAL },
            { "javax/microedition/lcdui/Font.SIZE_SMALL", Font.SIZE_SMALL },
            { "javax/microedition/lcdui/Font.SIZE_MEDIUM", Font.SIZE_MEDIUM },
            { "javax/microedition/lcdui/Font.SIZE_LARGE", Font.SIZE_LARGE },
            { "javax/microedition/lcdui/Font.FONT_STATIC_TEXT", Font.FONT_STATIC_TEXT },
            { "javax/microedition/lcdui/Font.FONT_INPUT_TEXT", Font.FONT_INPUT_TEXT },
            { "javax/microedition/lcdui/Display.LIST_ELEMENT", 1 },
            { "javax/microedition/lcdui/Display.CHOICE_GROUP_ELEMENT", 2 },
            { "javax/microedition/lcdui/Display.ALERT", 3 },
            { "javax/microedition/lcdui/Display.COLOR_BACKGROUND", 0 },
            { "javax/microedition/lcdui/Display.COLOR_FOREGROUND", 1 },
            { "javax/microedition/lcdui/Display.COLOR_HIGHLIGHTED_BACKGROUND", 2 },
            { "javax/microedition/lcdui/Display.COLOR_HIGHLIGHTED_FOREGROUND", 3 },
            { "javax/microedition/lcdui/Display.COLOR_BORDER", 4 },
            { "javax/microedition/lcdui/Display.COLOR_HIGHLIGHTED_BORDER", 5 },
            { "javax/microedition/lcdui/CustomItem.NONE", 0 },
            { "javax/microedition/lcdui/CustomItem.TRAVERSE_HORIZONTAL", 1 },
            { "javax/microedition/lcdui/CustomItem.TRAVERSE_VERTICAL", 2 },
            { "javax/microedition/lcdui/CustomItem.KEY_PRESS", 4 },
            { "javax/microedition/lcdui/CustomItem.KEY_RELEASE", 8 },
            { "javax/microedition/lcdui/CustomItem.KEY_REPEAT", 16 },
            { "javax/microedition/lcdui/CustomItem.POINTER_PRESS", 32 },
            { "javax/microedition/lcdui/CustomItem.POINTER_RELEASE", 64 },
            { "javax/microedition/lcdui/CustomItem.POINTER_DRAG", 128 },
            { "javax/microedition/lcdui/game/GameCanvas.UP_PRESSED", 1 << Canvas.UP },
            { "javax/microedition/lcdui/game/GameCanvas.DOWN_PRESSED", 1 << Canvas.DOWN },
            { "javax/microedition/lcdui/game/GameCanvas.LEFT_PRESSED", 1 << Canvas.LEFT },
            { "javax/microedition/lcdui/game/GameCanvas.RIGHT_PRESSED", 1 << Canvas.RIGHT },
            { "javax/microedition/lcdui/game/GameCanvas.FIRE_PRESSED", 1 << Canvas.FIRE },
            { "javax/microedition/lcdui/game/GameCanvas.GAME_A_PRESSED", 1 << Canvas.GAME_A },
            { "javax/microedition/lcdui/game/GameCanvas.GAME_B_PRESSED", 1 << Canvas.GAME_B },
            { "javax/microedition/lcdui/game/GameCanvas.GAME_C_PRESSED", 1 << Canvas.GAME_C },
            { "javax/microedition/lcdui/game/GameCanvas.GAME_D_PRESSED", 1 << Canvas.GAME_D },
            { "javax/microedition/lcdui/Gauge.INDEFINITE", Gauge.INDEFINITE },
            { "javax/microedition/lcdui/Gauge.CONTINUOUS_IDLE", Gauge.CONTINUOUS_IDLE },
            { "javax/microedition/lcdui/Gauge.INCREMENTAL_IDLE", Gauge.INCREMENTAL_IDLE },
            { "javax/microedition/lcdui/Gauge.CONTINUOUS_RUNNING", Gauge.CONTINUOUS_RUNNING },
            { "javax/microedition/lcdui/Gauge.INCREMENTAL_UPDATING", Gauge.INCREMENTAL_UPDATING },
            { "javax/microedition/lcdui/DateField.DATE", DateField.DATE },
            { "javax/microedition/lcdui/DateField.TIME", DateField.TIME },
            { "javax/microedition/lcdui/DateField.DATE_TIME", DateField.DATE_TIME },
            { "javax/microedition/lcdui/Item.LAYOUT_DEFAULT", Item.LAYOUT_DEFAULT },
            { "javax/microedition/lcdui/Item.LAYOUT_2", Item.LAYOUT_2 },
            { "javax/microedition/lcdui/Item.LAYOUT_LEFT", Item.LAYOUT_LEFT },
            { "javax/microedition/lcdui/Item.LAYOUT_RIGHT", Item.LAYOUT_RIGHT },
            { "javax/microedition/lcdui/Item.LAYOUT_CENTER", Item.LAYOUT_CENTER },
            { "javax/microedition/lcdui/Item.LAYOUT_TOP", Item.LAYOUT_TOP },
            { "javax/microedition/lcdui/Item.LAYOUT_BOTTOM", Item.LAYOUT_BOTTOM },
            { "javax/microedition/lcdui/Item.LAYOUT_VCENTER", Item.LAYOUT_VCENTER },
            { "javax/microedition/lcdui/Item.LAYOUT_NEWLINE_BEFORE", Item.LAYOUT_NEWLINE_BEFORE },
            { "javax/microedition/lcdui/Item.LAYOUT_NEWLINE_AFTER", Item.LAYOUT_NEWLINE_AFTER },
            { "javax/microedition/lcdui/Item.LAYOUT_SHRINK", Item.LAYOUT_SHRINK },
            { "javax/microedition/lcdui/Item.LAYOUT_EXPAND", Item.LAYOUT_EXPAND },
            { "javax/microedition/lcdui/Item.LAYOUT_VSHRINK", Item.LAYOUT_VSHRINK },
            { "javax/microedition/lcdui/Item.LAYOUT_VEXPAND", Item.LAYOUT_VEXPAND },
            { "javax/microedition/lcdui/StringItem.PLAIN", StringItem.PLAIN },
            { "javax/microedition/lcdui/StringItem.HYPERLINK", StringItem.HYPERLINK },
            { "javax/microedition/lcdui/StringItem.BUTTON", StringItem.BUTTON },
            { "javax/microedition/lcdui/ImageItem.PLAIN", ImageItem.PLAIN },
            { "javax/microedition/lcdui/ImageItem.HYPERLINK", ImageItem.HYPERLINK },
            { "javax/microedition/lcdui/ImageItem.BUTTON", ImageItem.BUTTON },
            { "javax/microedition/lcdui/Choice.EXCLUSIVE", ChoiceType.EXCLUSIVE },
            { "javax/microedition/lcdui/Choice.MULTIPLE", ChoiceType.MULTIPLE },
            { "javax/microedition/lcdui/Choice.IMPLICIT", ChoiceType.IMPLICIT },
            { "javax/microedition/lcdui/Choice.POPUP", ChoiceType.POPUP },
            { "javax/microedition/lcdui/Choice.TEXT_WRAP_DEFAULT", FitPolicy.TEXT_WRAP_DEFAULT },
            { "javax/microedition/lcdui/Choice.TEXT_WRAP_ON", FitPolicy.TEXT_WRAP_ON },
            { "javax/microedition/lcdui/Choice.TEXT_WRAP_OFF", FitPolicy.TEXT_WRAP_OFF },
            { "javax/microedition/lcdui/ChoiceGroup.EXCLUSIVE", ChoiceGroup.EXCLUSIVE },
            { "javax/microedition/lcdui/ChoiceGroup.MULTIPLE", ChoiceGroup.MULTIPLE },
            { "javax/microedition/lcdui/ChoiceGroup.IMPLICIT", ChoiceGroup.IMPLICIT },
            { "javax/microedition/lcdui/ChoiceGroup.POPUP", ChoiceGroup.POPUP },
            { "javax/microedition/lcdui/ChoiceGroup.TEXT_WRAP_DEFAULT", FitPolicy.TEXT_WRAP_DEFAULT },
            { "javax/microedition/lcdui/ChoiceGroup.TEXT_WRAP_ON", FitPolicy.TEXT_WRAP_ON },
            { "javax/microedition/lcdui/ChoiceGroup.TEXT_WRAP_OFF", FitPolicy.TEXT_WRAP_OFF },
            { "javax/microedition/lcdui/game/Sprite.TRANS_NONE", Sprite.TRANS_NONE },
            { "javax/microedition/lcdui/game/Sprite.TRANS_ROT90", Sprite.TRANS_ROT90 },
            { "javax/microedition/lcdui/game/Sprite.TRANS_ROT180", Sprite.TRANS_ROT180 },
            { "javax/microedition/lcdui/game/Sprite.TRANS_ROT270", Sprite.TRANS_ROT270 },
            { "javax/microedition/lcdui/game/Sprite.TRANS_MIRROR", Sprite.TRANS_MIRROR },
            { "javax/microedition/lcdui/game/Sprite.TRANS_MIRROR_ROT90", Sprite.TRANS_MIRROR_ROT90 },
            { "javax/microedition/lcdui/game/Sprite.TRANS_MIRROR_ROT180", Sprite.TRANS_MIRROR_ROT180 },
            { "javax/microedition/lcdui/game/Sprite.TRANS_MIRROR_ROT270", Sprite.TRANS_MIRROR_ROT270 },
            { "javax/microedition/lcdui/AlertType.ALARM", AlertType.ALARM },
            { "javax/microedition/lcdui/AlertType.CONFIRMATION", AlertType.CONFIRMATION },
            { "javax/microedition/lcdui/AlertType.ERROR", AlertType.ERROR },
            { "javax/microedition/lcdui/AlertType.INFO", AlertType.INFO },
            { "javax/microedition/lcdui/AlertType.WARNING", AlertType.WARNING },
            { "javax/microedition/lcdui/Alert.FOREVER", Alert.FOREVER },
            { "javax/microedition/lcdui/Alert.DEFAULT_TIMEOUT", Alert.DEFAULT_TIMEOUT },
            { "javax/microedition/lcdui/Alert.DISMISS_COMMAND", Alert.DISMISS_COMMAND },
            { "javax/microedition/lcdui/List.SELECT_COMMAND", List.SELECT_COMMAND },
            { "javax/microedition/lcdui/List.IMPLICIT", List.IMPLICIT },
            { "javax/microedition/lcdui/List.EXCLUSIVE", List.EXCLUSIVE },
            { "javax/microedition/lcdui/List.MULTIPLE", List.MULTIPLE },
            { "javax/microedition/lcdui/List.TEXT_WRAP_DEFAULT", FitPolicy.TEXT_WRAP_DEFAULT },
            { "javax/microedition/lcdui/List.TEXT_WRAP_ON", FitPolicy.TEXT_WRAP_ON },
            { "javax/microedition/lcdui/List.TEXT_WRAP_OFF", FitPolicy.TEXT_WRAP_OFF },
            { "javax/microedition/lcdui/TextField.ANY", TextBox.ANY },
            { "javax/microedition/lcdui/TextField.EMAILADDR", TextBox.EMAILADDR },
            { "javax/microedition/lcdui/TextField.NUMERIC", TextBox.NUMERIC },
            { "javax/microedition/lcdui/TextField.PHONENUMBER", TextBox.PHONENUMBER },
            { "javax/microedition/lcdui/TextField.URL", TextBox.URL },
            { "javax/microedition/lcdui/TextField.DECIMAL", TextBox.DECIMAL },
            { "javax/microedition/lcdui/TextField.PASSWORD", TextBox.PASSWORD },
            { "javax/microedition/lcdui/TextField.UNEDITABLE", TextBox.UNEDITABLE },
            { "javax/microedition/lcdui/TextField.SENSITIVE", TextBox.SENSITIVE },
            { "javax/microedition/lcdui/TextField.NON_PREDICTIVE", TextBox.NON_PREDICTIVE },
            { "javax/microedition/lcdui/TextField.INITIAL_CAPS_WORD", TextBox.INITIAL_CAPS_WORD },
            { "javax/microedition/lcdui/TextField.INITIAL_CAPS_SENTENCE", TextBox.INITIAL_CAPS_SENTENCE },
            { "javax/microedition/lcdui/TextField.CONSTRAINT_MASK", TextBox.CONSTRAINT_MASK },
            { "javax/microedition/lcdui/TextBox.ANY", TextBox.ANY },
            { "javax/microedition/lcdui/TextBox.EMAILADDR", TextBox.EMAILADDR },
            { "javax/microedition/lcdui/TextBox.NUMERIC", TextBox.NUMERIC },
            { "javax/microedition/lcdui/TextBox.PHONENUMBER", TextBox.PHONENUMBER },
            { "javax/microedition/lcdui/TextBox.URL", TextBox.URL },
            { "javax/microedition/lcdui/TextBox.DECIMAL", TextBox.DECIMAL },
            { "javax/microedition/lcdui/TextBox.PASSWORD", TextBox.PASSWORD },
            { "javax/microedition/lcdui/TextBox.UNEDITABLE", TextBox.UNEDITABLE },
            { "javax/microedition/lcdui/TextBox.SENSITIVE", TextBox.SENSITIVE },
            { "javax/microedition/lcdui/TextBox.NON_PREDICTIVE", TextBox.NON_PREDICTIVE },
            { "javax/microedition/lcdui/TextBox.INITIAL_CAPS_WORD", TextBox.INITIAL_CAPS_WORD },
            { "javax/microedition/lcdui/TextBox.INITIAL_CAPS_SENTENCE", TextBox.INITIAL_CAPS_SENTENCE },
            { "javax/microedition/lcdui/TextBox.CONSTRAINT_MASK", TextBox.CONSTRAINT_MASK },
            { "javax/microedition/lcdui/Command.SCREEN", Command.SCREEN },
            { "javax/microedition/lcdui/Command.BACK", Command.BACK },
            { "javax/microedition/lcdui/Command.CANCEL", Command.CANCEL },
            { "javax/microedition/lcdui/Command.OK", Command.OK },
            { "javax/microedition/lcdui/Command.HELP", Command.HELP },
            { "javax/microedition/lcdui/Command.STOP", Command.STOP },
            { "javax/microedition/lcdui/Command.EXIT", Command.EXIT },
            { "javax/microedition/lcdui/Command.ITEM", Command.ITEM },
            { "javax/microedition/media/Manager.TONE_DEVICE_LOCATOR", "device://tone" },
            { "javax/microedition/media/control/ToneControl.VERSION", -2 },
            { "javax/microedition/media/control/ToneControl.TEMPO", -3 },
            { "javax/microedition/media/control/ToneControl.RESOLUTION", -4 },
            { "javax/microedition/media/control/ToneControl.BLOCK_START", -5 },
            { "javax/microedition/media/control/ToneControl.BLOCK_END", -6 },
            { "javax/microedition/media/control/ToneControl.PLAY_BLOCK", -7 },
            { "javax/microedition/media/control/ToneControl.SET_VOLUME", -8 },
            { "javax/microedition/media/control/ToneControl.REPEAT", -9 },
            { "javax/microedition/media/control/ToneControl.SILENCE", -1 },
            { "javax/microedition/media/control/ToneControl.C4", 60 },
            { "com/nokia/mid/sound/Sound.SOUND_PLAYING", MicroEmu.Media.NokiaSound.SOUND_PLAYING },
            { "com/nokia/mid/sound/Sound.SOUND_STOPPED", MicroEmu.Media.NokiaSound.SOUND_STOPPED },
            { "com/nokia/mid/sound/Sound.SOUND_UNINITIALIZED", MicroEmu.Media.NokiaSound.SOUND_UNINITIALIZED },
            { "com/nokia/mid/sound/Sound.FORMAT_TONE", MicroEmu.Media.NokiaSound.FORMAT_TONE },
            { "com/nokia/mid/sound/Sound.FORMAT_WAV", MicroEmu.Media.NokiaSound.FORMAT_WAV },
            { "com/nokia/mid/ui/FullCanvas.KEY_SOFTKEY1", -6 },
            { "com/nokia/mid/ui/FullCanvas.KEY_SOFTKEY2", -7 },
            { "com/nokia/mid/ui/FullCanvas.KEY_SOFTKEY3", -5 },
            { "com/nokia/mid/ui/FullCanvas.KEY_SEND", -10 },
            { "com/nokia/mid/ui/FullCanvas.KEY_END", -11 },
            { "com/nokia/mid/ui/FullCanvas.KEY_UP_ARROW", -1 },
            { "com/nokia/mid/ui/FullCanvas.KEY_DOWN_ARROW", -2 },
            { "com/nokia/mid/ui/FullCanvas.KEY_LEFT_ARROW", -3 },
            { "com/nokia/mid/ui/FullCanvas.KEY_RIGHT_ARROW", -4 },
            { "com/nokia/mid/ui/DirectGraphics.FLIP_HORIZONTAL", 8192 },
            { "com/nokia/mid/ui/DirectGraphics.FLIP_VERTICAL", 16384 },
            { "com/nokia/mid/ui/DirectGraphics.ROTATE_90", 90 },
            { "com/nokia/mid/ui/DirectGraphics.ROTATE_180", 180 },
            { "com/nokia/mid/ui/DirectGraphics.ROTATE_270", 270 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_BYTE_1_GRAY", 1 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_BYTE_1_GRAY_VERTICAL", -1 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_BYTE_2_GRAY", 2 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_BYTE_4_GRAY", 4 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_BYTE_8_GRAY", 8 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_BYTE_332_RGB", 332 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_USHORT_4444_ARGB", 4444 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_USHORT_444_RGB", 444 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_USHORT_555_RGB", 555 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_USHORT_1555_ARGB", 1555 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_USHORT_565_RGB", 565 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_INT_888_RGB", 888 },
            { "com/nokia/mid/ui/DirectGraphics.TYPE_INT_8888_ARGB", 8888 },
        };

        public static object GetStatic(string owner, string name)
        {
            object v;
            if (Constants.TryGetValue(owner + "." + name, out v)) return v;
            if (owner == "javax/microedition/lcdui/game/GameCanvas" || owner == "com/nokia/mid/ui/FullCanvas")
            {
                if (Constants.TryGetValue("javax/microedition/lcdui/Canvas." + name, out v)) return v;
            }
            if (owner == "javax/microedition/lcdui/ChoiceGroup" || owner == "javax/microedition/lcdui/List")
            {
                if (Constants.TryGetValue("javax/microedition/lcdui/Choice." + name, out v)) return v;
            }
            if (owner == "javax/microedition/lcdui/StringItem" ||
                owner == "javax/microedition/lcdui/ImageItem" ||
                owner == "javax/microedition/lcdui/TextField" ||
                owner == "javax/microedition/lcdui/Gauge" ||
                owner == "javax/microedition/lcdui/DateField" ||
                owner == "javax/microedition/lcdui/ChoiceGroup" ||
                owner == "javax/microedition/lcdui/Spacer" ||
                owner == "javax/microedition/lcdui/CustomItem")
            {
                if (Constants.TryGetValue("javax/microedition/lcdui/Item." + name, out v)) return v;
            }
            if (M3g.IsM3g(owner)) return M3g.GetStatic(owner, name);
            throw new MissingFieldException(owner + "." + name + " is not supported yet");
        }

        public static bool IsHost(object o)
        {
            return o is JGraphics || o is JDirectGraphics || o is JDisplay || o is InterpCanvas || o is MidletState
                   || o is MicroEmu.Lcdui.Image || o is MicroEmu.Lcdui.Displayable
                   || o is MicroEmu.Lcdui.Item || o is MicroEmu.Lcdui.Command || o is MicroEmu.Lcdui.Ticker
                   || o is MicroEmu.Lcdui.AlertType
                   || o is MicroEmu.Lcdui.Font || o is Layer || o is LayerManager;
        }

        public static object InvokeStatic(Vm vm, string owner, string name, string desc, object[] args)
        {
            if (owner == "javax/microedition/lcdui/Display" && name == "getDisplay" && desc == "(Ljavax/microedition/midlet/MIDlet;)Ljavax/microedition/lcdui/Display;")
            {
                return new JDisplay();
            }
            if (owner == "javax/microedition/lcdui/Font")
            {
                switch (name + desc)
                {
                    case "getDefaultFont()Ljavax/microedition/lcdui/Font;": return Font.DefaultFont;
                    case "getFont(I)Ljavax/microedition/lcdui/Font;": return Font.GetFont((int)args[0]);
                    case "getFont(III)Ljavax/microedition/lcdui/Font;":
                        return Font.GetFont((int)args[0], (int)args[1], (int)args[2]);
                }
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
                    case "(Ljavax/microedition/lcdui/Image;IIIII)Ljavax/microedition/lcdui/Image;":
                        return MicroEmu.Lcdui.Image.CreateImage((MicroEmu.Lcdui.Image)args[0],
                            (int)args[1], (int)args[2], (int)args[3], (int)args[4], (int)args[5]);
                    case "(Ljava/io/InputStream;)Ljavax/microedition/lcdui/Image;":
                    {
                        if (args[0] == null) throw new NullReferenceException("Image.createImage(InputStream)");
                        byte[] data = Libraries.ReadInputStream(args[0]);
                        if (data == null || data.Length == 0)
                            throw new System.IO.IOException("Image.createImage: empty or unreadable stream");
                        return MicroEmu.Lcdui.Image.CreateImage(data);
                    }
                }
            }
            if (owner == "javax/microedition/lcdui/Image" && name == "createRGBImage"
                && desc == "([IIIZ)Ljavax/microedition/lcdui/Image;")
            {
                return MicroEmu.Lcdui.Image.CreateRGBImage((int[])args[0], (int)args[1], (int)args[2], (int)args[3] != 0);
            }
            if (owner == "javax/microedition/media/Manager" || owner == "javax/microedition/io/Connector" || owner == "javax/microedition/io/file/FileSystemRegistry" || owner == "javax/microedition/rms/RecordStore")
            {
                object libResult;
                if (Libraries.TryInvokeStatic(owner, name, desc, args, out libResult))
                {
                    return libResult;
                }
            }
            if (owner == "com/nokia/mid/ui/DeviceControl")
            {
                switch (name + desc)
                {
                    case "setLights(II)V":
                    case "flashLights(J)V":
                    case "startVibra(IJ)V":
                    case "stopVibra()V":
                        return null;
                }
            }
            if (owner == "com/nokia/mid/ui/DirectUtils")
            {
                switch (name + desc)
                {
                    case "getDirectGraphics(Ljavax/microedition/lcdui/Graphics;)Lcom/nokia/mid/ui/DirectGraphics;":
                    {
                        var jg = args[0] as JGraphics;
                        if (jg == null) throw new ArgumentNullException("g");
                        return new JDirectGraphics(jg.G);
                    }
                    case "createImage(III)Ljavax/microedition/lcdui/Image;":
                    {
                        int w = (int)args[0], h = (int)args[1], argb = (int)args[2];
                        var img = MicroEmu.Lcdui.Image.CreateImage(w, h);
                        for (int i = 0; i < img.Pixels.Length; i++) img.Pixels[i] = argb;
                        return img;
                    }
                    case "createImage([BII)Ljavax/microedition/lcdui/Image;":
                        return MicroEmu.Lcdui.Image.CreateImage((byte[])args[0], (int)args[1], (int)args[2]);
                }
            }
            if (M3g.IsM3g(owner))
            {
                return M3g.InvokeStatic(vm, owner, name, desc, args);
            }
            throw new MissingMethodException(owner + "." + name + desc + " is not supported yet");
        }

        // Interpreted code creates arrays as object[]; host constructors want string[].
        private static string[] StrArray(object o)
        {
            if (o == null) return null;
            var src = (object[])o;
            var r = new string[src.Length];
            for (int i = 0; i < src.Length; i++) r[i] = (string)src[i];
            return r;
        }

        public static object NewLcdui(Vm vm, string cls, string desc, object[] a)
        {
            switch (cls)
            {
                case "javax/microedition/lcdui/Command":
                    if (desc == "(Ljava/lang/String;II)V")
                        return new Command((string)a[0], (int)a[1], (int)a[2]);
                    if (desc == "(Ljava/lang/String;Ljava/lang/String;II)V")
                        return new Command((string)a[0], (string)a[1], (int)a[2], (int)a[3]);
                    break;
                case "javax/microedition/lcdui/Form":
                    if (desc == "(Ljava/lang/String;)V")
                        return new Form((string)a[0]);
                    if (desc == "(Ljava/lang/String;[Ljavax/microedition/lcdui/Item;)V")
                        return new Form((string)a[0], ToItemArray(a[1]));
                    break;
                case "javax/microedition/lcdui/StringItem":
                    if (desc == "(Ljava/lang/String;Ljava/lang/String;)V")
                        return new StringItem((string)a[0], (string)a[1]);
                    if (desc == "(Ljava/lang/String;Ljava/lang/String;I)V")
                        return new StringItem((string)a[0], (string)a[1], (int)a[2]);
                    break;
                case "javax/microedition/lcdui/ImageItem":
                    if (desc == "(Ljava/lang/String;Ljavax/microedition/lcdui/Image;ILjava/lang/String;)V")
                        return new ImageItem((string)a[0], a[1] as MicroEmu.Lcdui.Image, (int)a[2], (string)a[3]);
                    if (desc == "(Ljava/lang/String;Ljavax/microedition/lcdui/Image;ILjava/lang/String;I)V")
                        return new ImageItem((string)a[0], a[1] as MicroEmu.Lcdui.Image, (int)a[2], (string)a[3], (int)a[4]);
                    break;
                case "javax/microedition/lcdui/game/Sprite":
                    if (desc == "(Ljavax/microedition/lcdui/Image;)V")
                        return new Sprite(a[0] as MicroEmu.Lcdui.Image);
                    if (desc == "(Ljavax/microedition/lcdui/Image;II)V")
                        return new Sprite(a[0] as MicroEmu.Lcdui.Image, (int)a[1], (int)a[2]);
                    if (desc == "(Ljavax/microedition/lcdui/game/Sprite;)V")
                        return new Sprite((Sprite)a[0]);
                    break;
                case "javax/microedition/lcdui/game/TiledLayer":
                    if (desc == "(IILjavax/microedition/lcdui/Image;II)V")
                        return new TiledLayer((int)a[0], (int)a[1], a[2] as MicroEmu.Lcdui.Image, (int)a[3], (int)a[4]);
                    break;
                case "javax/microedition/lcdui/game/LayerManager":
                    if (desc == "()V")
                        return new LayerManager();
                    break;
                case "javax/microedition/lcdui/List":
                    if (desc == "(Ljava/lang/String;I)V")
                        return new List((string)a[0], (int)a[1]);
                    if (desc == "(Ljava/lang/String;I[Ljava/lang/String;[Ljavax/microedition/lcdui/Image;)V")
                        return new List((string)a[0], (int)a[1], StrArray(a[2]), null);
                    break;
                case "javax/microedition/lcdui/TextBox":
                    if (desc == "(Ljava/lang/String;Ljava/lang/String;II)V")
                        return new TextBox((string)a[0], (string)a[1], (int)a[2], (int)a[3]);
                    break;
                case "javax/microedition/lcdui/Gauge":
                    if (desc == "(Ljava/lang/String;ZII)V")
                        return new Gauge((string)a[0], (int)a[1] != 0, (int)a[2], (int)a[3]);
                    break;
                case "javax/microedition/lcdui/Spacer":
                    if (desc == "(II)V")
                        return new Spacer((int)a[0], (int)a[1]);
                    break;
                case "javax/microedition/lcdui/TextField":
                    if (desc == "(Ljava/lang/String;Ljava/lang/String;II)V")
                        return new TextField((string)a[0], (string)a[1], (int)a[2], (int)a[3]);
                    break;
                case "javax/microedition/lcdui/ChoiceGroup":
                    if (desc == "(Ljava/lang/String;I)V")
                        return new ChoiceGroup((string)a[0], (int)a[1]);
                    if (desc == "(Ljava/lang/String;I[Ljava/lang/String;[Ljavax/microedition/lcdui/Image;)V")
                        return new ChoiceGroup((string)a[0], (int)a[1], StrArray(a[2]), null);
                    break;
                case "javax/microedition/lcdui/DateField":
                    if (desc == "(Ljava/lang/String;I)V")
                        return new DateField((string)a[0], (int)a[1]);
                    break;
                case "javax/microedition/lcdui/Ticker":
                    if (desc == "(Ljava/lang/String;)V")
                        return new Ticker((string)a[0]);
                    break;
                case "javax/microedition/lcdui/Alert":
                    if (desc == "(Ljava/lang/String;)V")
                        return new Alert((string)a[0]);
                    if (desc == "(Ljava/lang/String;Ljava/lang/String;Ljavax/microedition/lcdui/Image;Ljavax/microedition/lcdui/AlertType;)V")
                    {
                        var al = new Alert((string)a[0]);
                        al.SetString((string)a[1]);
                        if (a[2] is MicroEmu.Lcdui.Image) al.SetImage((MicroEmu.Lcdui.Image)a[2]);
                        if (a[3] != null) al.SetType(ToAlertType(a[3]));
                        return al;
                    }
                    break;
            }
            throw new NotSupportedException("LCDUI class not supported yet: " + cls + desc);
        }

        private static AlertType ToAlertType(object raw)
        {
            if (raw == null) return AlertType.INFO;
            var at = raw as AlertType;
            if (at == null) throw new ArgumentException("not an AlertType");
            return at;
        }

        private static Item[] ToItemArray(object raw)
        {
            if (raw == null) return null;
            var arr = raw as object[];
            if (arr == null) return raw as Item[];
            var items = new Item[arr.Length];
            for (int i = 0; i < arr.Length; i++) items[i] = (Item)arr[i];
            return items;
        }

        public static object InvokeOnHost(Vm vm, object host, string owner, string name, string desc, object[] a)
        {
            // Checked without building name+desc: this runs on every host call.
            if (desc != null && desc.Length > 0 && desc[0] == '(')
            {
                if (name == "hashCode" && desc == "()I") return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(host);
                if (name == "equals" && desc == "(Ljava/lang/Object;)Z") return ReferenceEquals(host, a[0]) ? 1 : 0;
                if (name == "toString" && desc == "()Ljava/lang/String;") return host.ToString();
            }
            var g = host as JGraphics;
            // Draws write the shared back buffer, so they hold the frame lock (see FrameLock).
            if (g != null) { lock (FrameLock.Sync) return GraphicsCall(g.G, name, desc, a); }

            var image = host as MicroEmu.Lcdui.Image;
            if (image != null)
            {
                switch (HostSig.Resolve(HostSig.Image, name, desc))
                {
                    case (int)HostOp.Img_GetWidth: return image.Width;
                    case (int)HostOp.Img_GetHeight: return image.Height;
                    case (int)HostOp.Img_IsMutable: return image.IsMutable ? 1 : 0;
                    case (int)HostOp.Img_GetGraphics: return new JGraphics(image.GetGraphics());
                    case (int)HostOp.Img_GetRGB:
                    {
                        int[] rgb = (int[])a[0];
                        int offset = (int)a[1], scan = (int)a[2];
                        int x = (int)a[3], y = (int)a[4], w = (int)a[5], h = (int)a[6];
                        // Row-wise block copy: games read whole frames with this, so avoid a per-pixel loop.
                        for (int row = 0; row < h; row++)
                            Array.Copy(image.Pixels, (y + row) * image.Width + x, rgb, offset + row * scan, w);
                        return null;
                    }
                }
                switch (name + desc)
                {
                    case "getWidth()I": return image.Width;
                    case "getHeight()I": return image.Height;
                    case "isMutable()Z": return image.IsMutable ? 1 : 0;
                    case "getGraphics()Ljavax/microedition/lcdui/Graphics;":
                        return new JGraphics(image.GetGraphics());
                    case "getRGB([IIIIIII)V":
                    {
                        int[] rgb = (int[])a[0];
                        int offset = (int)a[1], scan = (int)a[2];
                        int x = (int)a[3], y = (int)a[4], w = (int)a[5], h = (int)a[6];
                        for (int row = 0; row < h; row++)
                            for (int col = 0; col < w; col++)
                                rgb[offset + row * scan + col] = image.Pixels[(y + row) * image.Width + (x + col)];
                        return null;
                    }
                }
                throw new MissingMethodException("Image." + name + desc + " is not supported yet");
            }

            var font = host as Font;
            if (font != null) return FontCall(font, name, desc, a);

            var c = host as InterpCanvas;
            if (c != null) return CanvasCall(vm, c, name, desc, a);

            var m = host as MidletState;
            if (m != null) return MidletCall(m, name, desc, a);

            if (host is JDisplay) return DisplayCall(vm, name, desc, a);

            var cmd = host as Command;
            if (cmd != null) return CommandCall(cmd, name, desc);

            var ticker = host as Ticker;
            if (ticker != null) return TickerCall(ticker, name, desc, a);

            var alertType = host as AlertType;
            if (alertType != null)
            {
                if (name == "playSound" && desc == "(Ljavax/microedition/lcdui/Display;)Z")
                    return alertType.PlaySound(null) ? 1 : 0;
                throw new MissingMethodException("AlertType." + name + desc + " is not supported yet");
            }

            var si = host as StringItem;
            if (si != null) return StringItemCall(vm, si, name, desc, a);
            var gauge = host as Gauge;
            if (gauge != null) return GaugeCall(vm, gauge, name, desc, a);
            var choice = host as ChoiceGroup;
            if (choice != null) return ChoiceGroupCall(vm, choice, name, desc, a);
            var textField = host as TextField;
            if (textField != null) return TextFieldCall(vm, textField, name, desc, a);
            var imageItem = host as ImageItem;
            if (imageItem != null) return ImageItemCall(vm, imageItem, name, desc, a);
            var dateField = host as DateField;
            if (dateField != null) return DateFieldCall(vm, dateField, name, desc, a);
            var spacer = host as Spacer;
            if (spacer != null) return SpacerCall(vm, spacer, name, desc, a);
            var item = host as Item;
            if (item != null) return ItemCall(vm, item, name, desc, a);
            var sprite = host as Sprite;
            if (sprite != null) return SpriteCall(vm, sprite, name, desc, a);
            var tiled = host as TiledLayer;
            if (tiled != null) return TiledLayerCall(vm, tiled, name, desc, a);
            var manager = host as LayerManager;
            if (manager != null) return LayerManagerCall(vm, manager, name, desc, a);
            var layer = host as Layer;
            if (layer != null) return LayerCall(vm, layer, name, desc, a);

            var form = host as Form;
            if (form != null) return FormCall(vm, form, name, desc, a);

            var list = host as List;
            if (list != null) return ListCall(vm, list, name, desc, a);

            var tb = host as TextBox;
            if (tb != null) return TextBoxCall(vm, tb, name, desc, a);

            var alert = host as Alert;
            if (alert != null) return AlertCall(vm, alert, name, desc, a);

            var disp = host as Displayable;
            if (disp != null) return DisplayableCall(vm, disp, name, desc, a);

            throw new MissingMethodException(owner + "." + name + desc);
        }

        // javax.microedition.lcdui.Font: metrics a game uses for layout and text positioning.
        private static object FontCall(Font f, string name, string desc, object[] a)
        {
            switch (HostSig.Resolve(HostSig.Font, name, desc))
            {
                case (int)HostOp.F_GetHeight: return f.Height;
                case (int)HostOp.F_GetBaseline: return f.BaselinePosition;
                case (int)HostOp.F_CharWidth: return f.CharWidth((char)(int)a[0]);
                case (int)HostOp.F_CharsWidth: return f.CharsWidth((char[])a[0], (int)a[1], (int)a[2]);
                case (int)HostOp.F_StringWidth: return f.StringWidth((string)a[0]);
                case (int)HostOp.F_SubstringWidth: return f.SubstringWidth((string)a[0], (int)a[1], (int)a[2]);
            }
            switch (name + desc)
            {
                case "getHeight()I": return f.Height;
                case "getBaselinePosition()I": return f.BaselinePosition;
                case "charWidth(C)I": return f.CharWidth((char)(int)a[0]);
                case "charsWidth([CII)I": return f.CharsWidth((char[])a[0], (int)a[1], (int)a[2]);
                case "stringWidth(Ljava/lang/String;)I": return f.StringWidth((string)a[0]);
                case "substringWidth(Ljava/lang/String;II)I": return f.SubstringWidth((string)a[0], (int)a[1], (int)a[2]);
                case "getFace()I": return f.Face;
                case "getStyle()I": return f.Style;
                case "getSize()I": return f.Size;
                case "isPlain()Z": return f.IsPlain ? 1 : 0;
                case "isBold()Z": return f.IsBold ? 1 : 0;
                case "isItalic()Z": return f.IsItalic ? 1 : 0;
                case "isUnderlined()Z": return f.IsUnderlined ? 1 : 0;
            }
            throw new MissingMethodException("Font." + name + desc + " is not supported yet");
        }

        [ThreadStatic] internal static long _dbgGfxTicks;
        [ThreadStatic] internal static int _dbgGfxCalls;

        private static object GraphicsCall(Graphics g, string name, string desc, object[] a)
        {
            long t0 = DateTime.UtcNow.Ticks;
            try
            {
                return GraphicsCallCore(g, name, desc, a);
            }
            finally
            {
                _dbgGfxTicks += DateTime.UtcNow.Ticks - t0;
                _dbgGfxCalls++;
            }
        }

        private static object GraphicsCallCore(Graphics g, string name, string desc, object[] a)
        {
            // Fast path: integer opcode resolved once per call site, no string built
            // or hashed on the per-pixel/per-sprite hot path. The old string switch
            // below stays as a fallback for any signature not in the table.
            switch (HostSig.Resolve(HostSig.Graphics, name, desc))
            {
                case (int)HostOp.G_SetColor_I: g.SetColor((int)a[0]); return null;
                case (int)HostOp.G_SetColor_III: g.SetColor((int)a[0], (int)a[1], (int)a[2]); return null;
                case (int)HostOp.G_SetGrayScale: g.SetGrayScale((int)a[0]); return null;
                case (int)HostOp.G_GetColor: return g.Color;
                case (int)HostOp.G_GetDisplayColor: return (int)a[0] & 0x00FFFFFF;
                case (int)HostOp.G_GetRed: return g.RedComponent;
                case (int)HostOp.G_GetGreen: return g.GreenComponent;
                case (int)HostOp.G_GetBlue: return g.BlueComponent;
                case (int)HostOp.G_GetGrayScale: return g.GrayScale;
                case (int)HostOp.G_SetStrokeStyle: g.SetStrokeStyle((int)a[0]); return null;
                case (int)HostOp.G_GetStrokeStyle: return g.StrokeStyle;
                case (int)HostOp.G_FillRect: g.FillRect((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case (int)HostOp.G_DrawRect: g.DrawRect((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case (int)HostOp.G_DrawLine: g.DrawLine((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case (int)HostOp.G_DrawRoundRect: g.DrawRoundRect((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case (int)HostOp.G_FillRoundRect: g.FillRoundRect((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case (int)HostOp.G_DrawArc: g.DrawArc((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case (int)HostOp.G_FillArc: g.FillArc((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case (int)HostOp.G_FillTriangle: g.FillTriangle((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case (int)HostOp.G_DrawString: g.DrawString((string)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case (int)HostOp.G_DrawSubstring: g.DrawSubstring((string)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case (int)HostOp.G_DrawChar: g.DrawChar((char)(int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case (int)HostOp.G_DrawChars: g.DrawChars((char[])a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case (int)HostOp.G_Translate: g.Translate((int)a[0], (int)a[1]); return null;
                case (int)HostOp.G_GetTranslateX: return g.TranslateX;
                case (int)HostOp.G_GetTranslateY: return g.TranslateY;
                case (int)HostOp.G_SetClip: g.SetClip((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case (int)HostOp.G_ClipRect: g.ClipRect((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case (int)HostOp.G_GetClipX: return g.ClipX;
                case (int)HostOp.G_GetClipY: return g.ClipY;
                case (int)HostOp.G_GetClipWidth: return g.ClipWidth;
                case (int)HostOp.G_GetClipHeight: return g.ClipHeight;
                case (int)HostOp.G_GetFont: return g.GetFont();
                case (int)HostOp.G_SetFont: g.SetFont((Font)a[0]); return null;
                case (int)HostOp.G_DrawImage:
                    g.DrawImage((MicroEmu.Lcdui.Image)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case (int)HostOp.G_DrawRegion:
                    g.DrawRegion((MicroEmu.Lcdui.Image)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4],
                                 (int)a[5], (int)a[6], (int)a[7], (int)a[8]); return null;
                case (int)HostOp.G_DrawRGB:
                    g.DrawRGB((int[])a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5], (int)a[6], (int)a[7] != 0);
                    return null;
            }
            switch (name + desc)
            {
                case "setColor(I)V": g.SetColor((int)a[0]); return null;
                case "setColor(III)V": g.SetColor((int)a[0], (int)a[1], (int)a[2]); return null;
                case "setGrayScale(I)V": g.SetGrayScale((int)a[0]); return null;
                case "getColor()I": return g.Color;
                case "getDisplayColor(I)I": return (int)a[0] & 0x00FFFFFF;
                case "getRedComponent()I": return g.RedComponent;
                case "getGreenComponent()I": return g.GreenComponent;
                case "getBlueComponent()I": return g.BlueComponent;
                case "getGrayScale()I": return g.GrayScale;
                case "setStrokeStyle(I)V": g.SetStrokeStyle((int)a[0]); return null;
                case "getStrokeStyle()I": return g.StrokeStyle;
                case "fillRect(IIII)V": g.FillRect((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawRect(IIII)V": g.DrawRect((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawLine(IIII)V": g.DrawLine((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawRoundRect(IIIIII)V": g.DrawRoundRect((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case "fillRoundRect(IIIIII)V": g.FillRoundRect((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case "drawArc(IIIIII)V": g.DrawArc((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case "fillArc(IIIIII)V": g.FillArc((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case "fillTriangle(IIIIII)V": g.FillTriangle((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case "drawString(Ljava/lang/String;III)V": g.DrawString((string)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawSubstring(Ljava/lang/String;IIIII)V": g.DrawSubstring((string)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case "drawChar(CIII)V": g.DrawChar((char)(int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "drawChars([CIIIII)V": g.DrawChars((char[])a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5]); return null;
                case "translate(II)V": g.Translate((int)a[0], (int)a[1]); return null;
                case "getTranslateX()I": return g.TranslateX;
                case "getTranslateY()I": return g.TranslateY;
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
                case "drawRGB([IIIIIIIZ)V":
                    g.DrawRGB((int[])a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4], (int)a[5], (int)a[6], (int)a[7] != 0);
                    return null;
            }
            throw new MissingMethodException("Graphics." + name + desc + " is not supported yet");
        }

        private static object CanvasCall(Vm vm, InterpCanvas c, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getWidth()I": return c.Width;
                case "getHeight()I": return c.Height;
                case "repaint()V":
                case "repaint(IIII)V":
                    c.Repaint(); return null;
                case "serviceRepaints()V":
                    // Game loops call this after repaint() to let the screen keep up.
                    // Yield the CPU even when the UI isn't waiting on the VM lock
                    // (GameCanvas paints from a snapshot and never takes that lock).
                    Vm.YieldThread();
                    return null;
                case "setFullScreenMode(Z)V": c.SetFullScreenMode((int)a[0] != 0); return null;
                case "getGameAction(I)I": return c.GetGameAction((int)a[0]);
                case "getKeyCode(I)I": return c.GetKeyCode((int)a[0]);
                case "getKeyName(I)Ljava/lang/String;":
                {
                    int action = GameAction.FromKeyCode((int)a[0]);
                    string keyName = ActionName(action);
                    return keyName ?? ((int)a[0]).ToString();
                }
                case "hasPointerEvents()Z":
                case "hasPointerMotionEvents()Z":
                case "hasRepeatEvents()Z":
                case "isDoubleBuffered()Z": return 1;
                case "getGraphics()Ljavax/microedition/lcdui/Graphics;": return new JGraphics(c.GetGraphics());
                case "flushGraphics()V": c.MarkFlushed(); c.FlushGraphics(); return null;
                case "flushGraphics(IIII)V": c.MarkFlushed(); c.FlushGraphics((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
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
            object baseResult = DisplayableCall(vm, c, name, desc, a);
            if (baseResult != null || IsDisplayableVoid(name)) return baseResult;
            throw new MissingMethodException("Canvas." + name + desc + " is not supported yet");
        }

        private static bool IsDisplayableVoid(string name)
        {
            return name == "setTitle" || name == "addCommand" || name == "removeCommand"
                || name == "setCommandListener" || name == "setTicker";
        }

        private static string ActionName(int action)
        {
            switch (action)
            {
                case GameAction.UP: return "UP";
                case GameAction.DOWN: return "DOWN";
                case GameAction.LEFT: return "LEFT";
                case GameAction.RIGHT: return "RIGHT";
                case GameAction.FIRE: return "FIRE";
                case GameAction.GAME_A: return "GAME_A";
                case GameAction.GAME_B: return "GAME_B";
                case GameAction.GAME_C: return "GAME_C";
                case GameAction.GAME_D: return "GAME_D";
                default: return null;
            }
        }

        private static object MidletCall(MidletState m, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "notifyDestroyed()V": m.Destroyed = true; return null;
                case "getAppProperty(Ljava/lang/String;)Ljava/lang/String;":
                {
                    string value;
                    return AppProperties != null && AppProperties.TryGetValue((string)a[0], out value) ? value : null;
                }
                case "notifyPaused()V": return null;
                case "resumeRequest()V": return null;
            }
            throw new MissingMethodException("MIDlet." + name + desc + " is not supported yet");
        }

        private static object DisplayCall(Vm vm, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "setCurrent(Ljavax/microedition/lcdui/Displayable;)V":
                {
                    Displayable target = ExtractDisplayable(a[0]);
                    if (a[0] != null && target == null)
                        throw new NotSupportedException("unsupported Displayable: " + DescribeTarget(a[0]));
                    Vm.Log("[LCDUI] Display.setCurrent -> " + DescribeTarget(a[0]));
                    LcduiDisplay.SetCurrent(target);
                    return null;
                }
                case "setCurrent(Ljavax/microedition/lcdui/Alert;Ljavax/microedition/lcdui/Displayable;)V":
                {
                    Alert alert = ExtractDisplayable(a[0]) as Alert;
                    Displayable next = ExtractDisplayable(a[1]);
                    if (a[0] != null && alert == null)
                        throw new NotSupportedException("unsupported Alert: " + DescribeTarget(a[0]));
                    if (a[1] != null && next == null)
                        throw new NotSupportedException("unsupported next Displayable: " + DescribeTarget(a[1]));
                    Vm.Log("[LCDUI] Display.setCurrent(Alert) -> " + DescribeTarget(a[0]) + ", next=" + DescribeTarget(a[1]));
                    LcduiDisplay.SetCurrent(alert, next);
                    return null;
                }
                case "getCurrent()Ljavax/microedition/lcdui/Displayable;":
                    return WrapDisplayable(LcduiDisplay.Current);
                case "setCurrentItem(Ljavax/microedition/lcdui/Item;)V":
                    LcduiDisplay.SetCurrentItem(ExtractItem(a[0]));
                    return null;
                case "isColor()Z": return 1;
                case "numColors()I": return 256;
                case "numAlphaLevels()I": return 256;
                case "getColor(I)I": return ((int)a[0] == 0 || (int)a[0] == 2) ? 0x00FFFFFF : 0x00000000;
                case "getBorderStyle(Z)I": return 0;
                case "getBestImageWidth(I)I":
                case "getBestImageHeight(I)I": return 32;
                case "flashBacklight(I)V":
                case "vibrate(I)V": return null;
                case "flashBacklight(I)Z":
                case "vibrate(I)Z": return 1;
                case "callSerially(Ljava/lang/Runnable;)V":
                {
                    object r = a[0];
                    if (r == null) throw new NullReferenceException("callSerially");
                    string owner = r is JObject ? ((JObject)r).Cls.Name : "java/lang/Runnable";
                    LcduiDisplay.CallSerially(() => vm.InvokeVirtualInternal(182, r, owner, "run", "()V", new object[0]));
                    return null;
                }
            }
            throw new MissingMethodException("Display." + name + desc + " is not supported yet");
        }

        private static object WrapDisplayable(Displayable d)
        {
            if (d == null) return null;
            var ic = d as InterpCanvas;
            if (ic != null) return ic.Self;
            return d.JavaWrapper ?? d;
        }

        private static object WrapItem(Item it)
        {
            return it == null ? null : (it.JavaWrapper ?? it);
        }

        private static Displayable ExtractDisplayable(object raw)
        {
            if (raw == null) return null;
            var d = raw as Displayable;
            if (d != null) return d;
            var jo = raw as JObject;
            if (jo != null) return jo.Host as Displayable;
            return null;
        }

        private static Item ExtractItem(object raw)
        {
            if (raw == null) return null;
            var item = raw as Item;
            if (item != null) return item;
            var jo = raw as JObject;
            return jo == null ? null : jo.Host as Item;
        }

        private static string DescribeTarget(object raw)
        {
            if (raw == null) return "null";
            var jo = raw as JObject;
            if (jo != null) return jo.Cls.Name;
            return raw.GetType().FullName;
        }

        private static object CommandCall(Command cmd, string name, string desc)
        {
            switch (name + desc)
            {
                case "getLabel()Ljava/lang/String;": return cmd.Label;
                case "getLongLabel()Ljava/lang/String;": return cmd.LongLabel;
                case "getCommandType()I": return cmd.CommandType;
                case "getPriority()I": return cmd.Priority;
            }
            throw new MissingMethodException("Command." + name + desc + " is not supported yet");
        }

        private static object StringItemCall(Vm vm, StringItem si, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getText()Ljava/lang/String;": return si.GetText();
                case "setText(Ljava/lang/String;)V": si.SetText((string)a[0]); return null;
                case "getAppearanceMode()I": return si.GetAppearanceMode();
                case "getFont()Ljavax/microedition/lcdui/Font;": return Font.DefaultFont;
                case "setFont(Ljavax/microedition/lcdui/Font;)V": return null;
            }
            return ItemCall(vm, si, name, desc, a);
        }

        // ---------- Item and its subclasses ----------

        private sealed class InterpretedItemCommandListener : ItemCommandListener
        {
            private readonly Vm _vm;
            private readonly JObject _listenerObj;

            public InterpretedItemCommandListener(Vm vm, JObject listenerObj)
            {
                _vm = vm;
                _listenerObj = listenerObj;
            }

            public void CommandAction(Command c, Item item)
            {
                _vm.InvokeVirtualInternal(185, _listenerObj, "javax/microedition/lcdui/ItemCommandListener", "commandAction",
                    "(Ljavax/microedition/lcdui/Command;Ljavax/microedition/lcdui/Item;)V", new object[] { c, WrapItem(item) });
            }
        }

        private sealed class InterpretedItemStateListener : ItemStateListener
        {
            private readonly Vm _vm;
            private readonly JObject _listenerObj;

            public InterpretedItemStateListener(Vm vm, JObject listenerObj)
            {
                _vm = vm;
                _listenerObj = listenerObj;
            }

            public void ItemStateChanged(Item item)
            {
                _vm.InvokeVirtualInternal(185, _listenerObj, "javax/microedition/lcdui/ItemStateListener", "itemStateChanged",
                    "(Ljavax/microedition/lcdui/Item;)V", new object[] { WrapItem(item) });
            }
        }

        // Methods every Item has (javax.microedition.lcdui.Item).
        private static object ItemCall(Vm vm, Item it, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getLabel()Ljava/lang/String;": return it.GetLabel();
                case "setLabel(Ljava/lang/String;)V": it.SetLabel((string)a[0]); return null;
                case "getLayout()I": return it.GetLayout();
                case "setLayout(I)V": it.SetLayout((int)a[0]); return null;
                case "setPreferredSize(II)V": it.SetPreferredSize((int)a[0], (int)a[1]); return null;
                case "getPreferredWidth()I": return it.GetPreferredWidth();
                case "getPreferredHeight()I": return it.GetPreferredHeight();
                case "getMinimumWidth()I": return it.GetMinimumWidth();
                case "getMinimumHeight()I": return it.GetMinimumHeight();
                case "addCommand(Ljavax/microedition/lcdui/Command;)V": it.AddCommand((Command)a[0]); return null;
                case "removeCommand(Ljavax/microedition/lcdui/Command;)V": it.RemoveCommand((Command)a[0]); return null;
                case "setDefaultCommand(Ljavax/microedition/lcdui/Command;)V": it.SetDefaultCommand((Command)a[0]); return null;
                case "notifyStateChanged()V": return null;
                case "setItemCommandListener(Ljavax/microedition/lcdui/ItemCommandListener;)V":
                {
                    var listenerObj = a[0] as JObject;
                    it.SetItemCommandListener(listenerObj == null ? null : new InterpretedItemCommandListener(vm, listenerObj));
                    return null;
                }
            }
            throw new MissingMethodException("Item." + name + desc + " is not supported yet");
        }

        private static object GaugeCall(Vm vm, Gauge g, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getValue()I": return g.GetValue();
                case "setValue(I)V": g.SetValue((int)a[0]); return null;
                case "getMaxValue()I": return g.GetMaxValue();
                case "setMaxValue(I)V": g.SetMaxValue((int)a[0]); return null;
                case "isInteractive()Z": return g.IsInteractive() ? 1 : 0;
            }
            return ItemCall(vm, g, name, desc, a);
        }

        private static object ChoiceGroupCall(Vm vm, ChoiceGroup cg, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "size()I": return cg.Size();
                case "append(Ljava/lang/String;Ljavax/microedition/lcdui/Image;)I": return cg.Append((string)a[0], a[1] as MicroEmu.Lcdui.Image);
                case "insert(ILjava/lang/String;Ljavax/microedition/lcdui/Image;)V": cg.Insert((int)a[0], (string)a[1], a[2] as MicroEmu.Lcdui.Image); return null;
                case "delete(I)V": cg.Delete((int)a[0]); return null;
                case "deleteAll()V": cg.DeleteAll(); return null;
                case "set(ILjava/lang/String;Ljavax/microedition/lcdui/Image;)V": cg.Set((int)a[0], (string)a[1], a[2] as MicroEmu.Lcdui.Image); return null;
                case "getString(I)Ljava/lang/String;": return cg.GetString((int)a[0]);
                case "getImage(I)Ljavax/microedition/lcdui/Image;": return cg.GetImage((int)a[0]);
                case "isSelected(I)Z": return cg.IsSelected((int)a[0]) ? 1 : 0;
                case "setSelectedIndex(IZ)V": cg.SetSelectedIndex((int)a[0], (int)a[1] != 0); return null;
                case "getSelectedIndex()I": return cg.GetSelectedIndex();
                case "getSelectedFlags([Z)I":
                {
                    bool[] flags = ToBoolArray(a[0]);
                    int count = cg.GetSelectedFlags(flags);
                    CopyBoolArrayBack(a[0], flags);
                    return count;
                }
                case "setSelectedFlags([Z)V": cg.SetSelectedFlags(ToBoolArray(a[0])); return null;
                case "getFitPolicy()I": return cg.GetFitPolicy();
                case "setFitPolicy(I)V": cg.SetFitPolicy((int)a[0]); return null;
                case "getFont(I)Ljavax/microedition/lcdui/Font;": return Font.DefaultFont;
                case "setFont(ILjavax/microedition/lcdui/Font;)V": return null;
            }
            return ItemCall(vm, cg, name, desc, a);
        }

        private static object TextFieldCall(Vm vm, TextField tf, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "size()I": return tf.Size();
                case "getString()Ljava/lang/String;": return tf.GetString();
                case "setString(Ljava/lang/String;)V": tf.SetString((string)a[0]); return null;
                case "insert(Ljava/lang/String;I)V": tf.Insert((string)a[0], (int)a[1]); return null;
                case "delete(II)V": tf.Delete((int)a[0], (int)a[1]); return null;
                case "getChars([C)I": return tf.GetChars((char[])a[0]);
                case "setChars([C)V":
                {
                    var data = (char[])a[0];
                    tf.SetChars(data, 0, data.Length);
                    return null;
                }
                case "setChars([CII)V": tf.SetChars((char[])a[0], (int)a[1], (int)a[2]); return null;
                case "insert([CIII)V": tf.Insert(new string((char[])a[0], (int)a[1], (int)a[2]), (int)a[3]); return null;
                case "getMaxSize()I": return tf.GetMaxSize();
                case "setMaxSize(I)I": return tf.SetMaxSize((int)a[0]);
                case "getCaretPosition()I": return tf.GetCaretPosition();
                case "getConstraints()I": return tf.GetConstraints();
                case "setConstraints(I)V": tf.SetConstraints((int)a[0]); return null;
                case "setInitialInputMode(Ljava/lang/String;)V": tf.SetInitialInputMode((string)a[0]); return null;
            }
            return ItemCall(vm, tf, name, desc, a);
        }

        private static object ImageItemCall(Vm vm, ImageItem ii, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getAltText()Ljava/lang/String;": return ii.GetAltText();
                case "setAltText(Ljava/lang/String;)V": ii.SetAltText((string)a[0]); return null;
                case "getAppearanceMode()I": return ii.GetAppearanceMode();
                case "getImage()Ljavax/microedition/lcdui/Image;": return ii.GetImage();
                case "setImage(Ljavax/microedition/lcdui/Image;)V": ii.SetImage(a[0] as MicroEmu.Lcdui.Image); return null;
            }
            return ItemCall(vm, ii, name, desc, a);
        }

        private static object DateFieldCall(Vm vm, DateField df, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getInputMode()I": return df.GetInputMode();
                case "setInputMode(I)V": df.SetInputMode((int)a[0]); return null;
                case "getDate()Ljava/util/Date;":
                    return new JDate { TimeMillis = new DateTimeOffset(df.GetDate(), TimeSpan.Zero).ToUnixTimeMilliseconds() };
                case "setDate(Ljava/util/Date;)V":
                    if (a[0] is JDate)
                        df.SetDate(DateTimeOffset.FromUnixTimeMilliseconds(((JDate)a[0]).TimeMillis).LocalDateTime);
                    return null;
            }
            return ItemCall(vm, df, name, desc, a);
        }

        private static object SpacerCall(Vm vm, Spacer sp, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "setMinimumSize(II)V": sp.SetMinimumSize((int)a[0], (int)a[1]); return null;
            }
            return ItemCall(vm, sp, name, desc, a);
        }

        // ---------- MIDP game package ----------

        private static object LayerCall(Vm vm, Layer l, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getWidth()I": return l.GetWidth();
                case "getHeight()I": return l.GetHeight();
                case "getX()I": return l.GetX();
                case "getY()I": return l.GetY();
                case "isVisible()Z": return l.IsVisible() ? 1 : 0;
                case "setVisible(Z)V": l.SetVisible((int)a[0] != 0); return null;
                case "move(II)V": l.Move((int)a[0], (int)a[1]); return null;
                case "setPosition(II)V": l.SetPosition((int)a[0], (int)a[1]); return null;
                case "paint(Ljavax/microedition/lcdui/Graphics;)V": l.Paint(((JGraphics)a[0]).G); return null;
            }
            throw new MissingMethodException("Layer." + name + desc + " is not supported yet");
        }

        private static object SpriteCall(Vm vm, Sprite sp, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "defineReferencePixel(II)V": sp.DefineReferencePixel((int)a[0], (int)a[1]); return null;
                case "getRefPixelX()I": return sp.GetRefPixelX();
                case "getRefPixelY()I": return sp.GetRefPixelY();
                case "setRefPixelPosition(II)V": sp.SetRefPixelPosition((int)a[0], (int)a[1]); return null;
                case "defineCollisionRectangle(IIII)V": sp.DefineCollisionRectangle((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "collidesWith(Ljavax/microedition/lcdui/Image;IIZ)Z":
                    return sp.CollidesWith(a[0] as MicroEmu.Lcdui.Image, (int)a[1], (int)a[2], (int)a[3] != 0) ? 1 : 0;
                case "collidesWith(Ljavax/microedition/lcdui/game/TiledLayer;Z)Z":
                    return sp.CollidesWith((TiledLayer)a[0], (int)a[1] != 0) ? 1 : 0;
                case "collidesWith(Ljavax/microedition/lcdui/game/Sprite;Z)Z":
                    return sp.CollidesWith((Sprite)a[0], (int)a[1] != 0) ? 1 : 0;
                case "setFrameSequence([I)V": sp.SetFrameSequence((int[])a[0]); return null;
                case "getFrame()I": return sp.GetFrame();
                case "setFrame(I)V": sp.SetFrame((int)a[0]); return null;
                case "nextFrame()V": sp.NextFrame(); return null;
                case "prevFrame()V": sp.PrevFrame(); return null;
                case "getFrameSequenceLength()I": return sp.GetFrameSequenceLength();
                case "getRawFrameCount()I": return sp.GetRawFrameCount();
                case "setImage(Ljavax/microedition/lcdui/Image;II)V": sp.SetImage(a[0] as MicroEmu.Lcdui.Image, (int)a[1], (int)a[2]); return null;
                case "setTransform(I)V": sp.SetTransform((int)a[0]); return null;
            }
            return LayerCall(vm, sp, name, desc, a);
        }

        private static object TiledLayerCall(Vm vm, TiledLayer tl, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "createAnimatedTile(I)I": return tl.CreateAnimatedTile((int)a[0]);
                case "getAnimatedTile(I)I": return tl.GetAnimatedTile((int)a[0]);
                case "setAnimatedTile(II)V": tl.SetAnimatedTile((int)a[0], (int)a[1]); return null;
                case "getCell(II)I": return tl.GetCell((int)a[0], (int)a[1]);
                case "setCell(III)V": tl.SetCell((int)a[0], (int)a[1], (int)a[2]); return null;
                case "fillCells(IIIII)V": tl.FillCells((int)a[0], (int)a[1], (int)a[2], (int)a[3], (int)a[4]); return null;
                case "setStaticTileSet(Ljavax/microedition/lcdui/Image;II)V": tl.SetStaticTileSet(a[0] as MicroEmu.Lcdui.Image, (int)a[1], (int)a[2]); return null;
                case "getColumns()I": return tl.GetColumns();
                case "getRows()I": return tl.GetRows();
                case "getCellWidth()I": return tl.GetCellWidth();
                case "getCellHeight()I": return tl.GetCellHeight();
            }
            return LayerCall(vm, tl, name, desc, a);
        }

        private static object LayerManagerCall(Vm vm, LayerManager lm, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "append(Ljavax/microedition/lcdui/game/Layer;)V": lm.Append((Layer)a[0]); return null;
                case "insert(Ljavax/microedition/lcdui/game/Layer;I)V": lm.Insert((Layer)a[0], (int)a[1]); return null;
                case "remove(Ljavax/microedition/lcdui/game/Layer;)V": lm.Remove((Layer)a[0]); return null;
                case "getLayerAt(I)Ljavax/microedition/lcdui/game/Layer;": return lm.GetLayerAt((int)a[0]);
                case "getSize()I": return lm.GetSize();
                case "setViewWindow(IIII)V": lm.SetViewWindow((int)a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "paint(Ljavax/microedition/lcdui/Graphics;II)V": lm.Paint(((JGraphics)a[0]).G, (int)a[1], (int)a[2]); return null;
            }
            throw new MissingMethodException("LayerManager." + name + desc + " is not supported yet");
        }

        private static object DisplayableCall(Vm vm, Displayable d, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getTitle()Ljava/lang/String;": return d.Title;
                case "setTitle(Ljava/lang/String;)V": d.Title = (string)a[0]; return null;
                case "getWidth()I": return d.Width;
                case "getHeight()I": return d.Height;
                case "isShown()Z": return LcduiDisplay.IsShown(d) ? 1 : 0;
                case "addCommand(Ljavax/microedition/lcdui/Command;)V":
                    d.AddCommand((Command)a[0]); return null;
                case "removeCommand(Ljavax/microedition/lcdui/Command;)V":
                    d.RemoveCommand((Command)a[0]); return null;
                case "setCommandListener(Ljavax/microedition/lcdui/CommandListener;)V":
                {
                    var listenerObj = a[0] as JObject;
                    if (listenerObj == null)
                    {
                        d.SetCommandListener(a[0] as ICommandListener);
                        return null;
                    }
                    object dispRef = WrapDisplayable(d);
                    d.SetCommandListener(new InterpretedCommandListener(vm, listenerObj, null, dispRef));
                    return null;
                }
                case "setTicker(Ljavax/microedition/lcdui/Ticker;)V":
                {
                    var ticker = a[0] as Ticker;
                    if (ticker == null && a[0] is string) ticker = new Ticker((string)a[0]);
                    d.Ticker = ticker;
                    return null;
                }
                case "getTicker()Ljavax/microedition/lcdui/Ticker;":
                    return d.Ticker;
            }
            return null;
        }

        private static object FormCall(Vm vm, Form form, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "size()I": return form.Size();
                case "append(Ljavax/microedition/lcdui/Item;)I": return form.Append((Item)a[0]);
                case "append(Ljava/lang/String;)I": return form.Append((string)a[0]);
                case "append(Ljavax/microedition/lcdui/Image;)I": return form.Append(a[0] as MicroEmu.Lcdui.Image);
                case "setItemStateListener(Ljavax/microedition/lcdui/ItemStateListener;)V":
                {
                    var listenerObj = a[0] as JObject;
                    form.SetItemStateListener(listenerObj == null ? null : new InterpretedItemStateListener(vm, listenerObj));
                    return null;
                }
                case "insert(ILjavax/microedition/lcdui/Item;)V": form.Insert((int)a[0], (Item)a[1]); return null;
                case "delete(I)V": form.Delete((int)a[0]); return null;
                case "deleteAll()V": form.DeleteAll(); return null;
                case "get(I)Ljavax/microedition/lcdui/Item;": return WrapItem(form.Get((int)a[0]));
                case "set(ILjavax/microedition/lcdui/Item;)V": form.Set((int)a[0], (Item)a[1]); return null;
            }
            object baseResult = DisplayableCall(vm, form, name, desc, a);
            if (baseResult != null || name == "setTitle" || name == "addCommand" || name == "removeCommand" || name == "setCommandListener" || name == "setTicker")
                return baseResult;
            throw new MissingMethodException("Form." + name + desc + " is not supported yet");
        }

        private static object ListCall(Vm vm, List list, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "size()I": return list.Size();
                case "append(Ljava/lang/String;Ljavax/microedition/lcdui/Image;)I": return list.Append((string)a[0], a[1] as MicroEmu.Lcdui.Image);
                case "insert(ILjava/lang/String;Ljavax/microedition/lcdui/Image;)V": list.Insert((int)a[0], (string)a[1], a[2] as MicroEmu.Lcdui.Image); return null;
                case "delete(I)V": list.Delete((int)a[0]); return null;
                case "deleteAll()V": list.DeleteAll(); return null;
                case "set(ILjava/lang/String;Ljavax/microedition/lcdui/Image;)V": list.Set((int)a[0], (string)a[1], a[2] as MicroEmu.Lcdui.Image); return null;
                case "getString(I)Ljava/lang/String;": return list.GetString((int)a[0]);
                case "getImage(I)Ljavax/microedition/lcdui/Image;": return list.GetImage((int)a[0]);
                case "isSelected(I)Z": return list.IsSelected((int)a[0]) ? 1 : 0;
                case "setSelectedIndex(IZ)V": list.SetSelectedIndex((int)a[0], (int)a[1] != 0); return null;
                case "getSelectedIndex()I": return list.GetSelectedIndex();
                case "getSelectedFlags([Z)I":
                {
                    bool[] flags = ToBoolArray(a[0]);
                    int count = list.GetSelectedFlags(flags);
                    CopyBoolArrayBack(a[0], flags);
                    return count;
                }
                case "setSelectedFlags([Z)V": list.SetSelectedFlags(ToBoolArray(a[0])); return null;
                case "getFitPolicy()I": return list.GetFitPolicy();
                case "setFitPolicy(I)V": list.SetFitPolicy((int)a[0]); return null;
                case "getFont(I)Ljavax/microedition/lcdui/Font;": return list.GetFont((int)a[0]);
                case "setFont(ILjavax/microedition/lcdui/Font;)V": list.SetFont((int)a[0], a[1] as Font); return null;
            }
            object baseResult = DisplayableCall(vm, list, name, desc, a);
            if (baseResult != null || name == "setTitle" || name == "addCommand" || name == "removeCommand" || name == "setCommandListener" || name == "setTicker")
                return baseResult;
            throw new MissingMethodException("List." + name + desc + " is not supported yet");
        }

        private static object TextBoxCall(Vm vm, TextBox tb, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "size()I": return tb.Size();
                case "getString()Ljava/lang/String;": return tb.GetString();
                case "setString(Ljava/lang/String;)V": tb.SetString((string)a[0]); return null;
                case "insert(Ljava/lang/String;I)V": tb.Insert((string)a[0], (int)a[1]); return null;
                case "insert([CIII)V": tb.Insert((char[])a[0], (int)a[1], (int)a[2], (int)a[3]); return null;
                case "delete(II)V": tb.Delete((int)a[0], (int)a[1]); return null;
                case "getChars([C)I":
                {
                    string s = tb.GetString();
                    var dst = (char[])a[0];
                    if (dst.Length < s.Length) throw new ArgumentException("data too small");
                    s.CopyTo(0, dst, 0, s.Length);
                    return s.Length;
                }
                case "setChars([C)V":
                {
                    var data = (char[])a[0];
                    tb.SetString(data == null ? null : new string(data));
                    return null;
                }
                case "setChars([CII)V":
                {
                    var data = (char[])a[0];
                    tb.SetString(data == null ? null : new string(data, (int)a[1], (int)a[2]));
                    return null;
                }
                case "getMaxSize()I": return tb.GetMaxSize();
                case "setMaxSize(I)I": tb.SetMaxSize((int)a[0]); return tb.GetMaxSize();
                case "setMaxSize(I)V": tb.SetMaxSize((int)a[0]); return null;
                case "getCaretPosition()I": return tb.GetCaretPosition();
                case "getConstraints()I": return tb.GetConstraints();
                case "setConstraints(I)V": tb.SetConstraints((int)a[0]); return null;
                case "setInitialInputMode(Ljava/lang/String;)V": tb.SetInitialInputMode((string)a[0]); return null;
            }
            object baseResult = DisplayableCall(vm, tb, name, desc, a);
            if (baseResult != null || name == "setTitle" || name == "addCommand" || name == "removeCommand" || name == "setCommandListener" || name == "setTicker")
                return baseResult;
            throw new MissingMethodException("TextBox." + name + desc + " is not supported yet");
        }

        private static object AlertCall(Vm vm, Alert alert, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getString()Ljava/lang/String;": return alert.GetString();
                case "setString(Ljava/lang/String;)V": alert.SetString((string)a[0]); return null;
                case "getImage()Ljavax/microedition/lcdui/Image;": return alert.GetImage();
                case "setImage(Ljavax/microedition/lcdui/Image;)V": alert.SetImage(a[0] as Image); return null;
                case "getType()Ljavax/microedition/lcdui/AlertType;": return alert.GetType();
                case "setType(Ljavax/microedition/lcdui/AlertType;)V": alert.SetType(ToAlertType(a[0])); return null;
                case "getIndicator()Ljavax/microedition/lcdui/Gauge;": return alert.GetIndicator();
                case "setIndicator(Ljavax/microedition/lcdui/Gauge;)V": alert.SetIndicator(ExtractItem(a[0]) as Gauge); return null;
                case "getTimeout()I": return alert.GetTimeout();
                case "setTimeout(I)V": alert.SetTimeout((int)a[0]); return null;
                case "getDefaultTimeout()I": return alert.GetDefaultTimeout();
            }
            object baseResult = DisplayableCall(vm, alert, name, desc, a);
            if (baseResult != null || name == "setTitle" || name == "addCommand" || name == "removeCommand" || name == "setCommandListener" || name == "setTicker")
                return baseResult;
            throw new MissingMethodException("Alert." + name + desc + " is not supported yet");
        }

        private static object TickerCall(Ticker ticker, string name, string desc, object[] a)
        {
            switch (name + desc)
            {
                case "getString()Ljava/lang/String;": return ticker.GetString();
                case "setString(Ljava/lang/String;)V": ticker.SetString((string)a[0]); return null;
            }
            throw new MissingMethodException("Ticker." + name + desc + " is not supported yet");
        }

        private static bool[] ToBoolArray(object raw)
        {
            var ba = raw as bool[];
            if (ba != null) return ba;
            var ia = raw as int[];
            if (ia != null)
            {
                var res = new bool[ia.Length];
                for (int i = 0; i < ia.Length; i++) res[i] = ia[i] != 0;
                return res;
            }
            var oa = raw as object[];
            if (oa != null)
            {
                var res = new bool[oa.Length];
                for (int i = 0; i < oa.Length; i++) res[i] = oa[i] != null && Convert.ToInt32(oa[i]) != 0;
                return res;
            }
            return null;
        }

        private static void CopyBoolArrayBack(object raw, bool[] flags)
        {
            if (flags == null) return;
            var ia = raw as int[];
            if (ia != null)
            {
                for (int i = 0; i < flags.Length; i++) ia[i] = flags[i] ? 1 : 0;
                return;
            }
            var oa = raw as object[];
            if (oa != null)
            {
                for (int i = 0; i < flags.Length; i++) oa[i] = flags[i] ? 1 : 0;
            }
        }

        private static JClass FindMainClass(ClassTable table, string className)
        {
            string name = className.Trim().Replace('\\', '.').Replace('/', '.');
            while (true)
            {
                var c = table.Get(name.Replace('.', '/'));
                if (c != null) return c;
                int dot = name.IndexOf('.');
                if (dot < 0) return null;
                name = name.Substring(dot + 1);
            }
        }

        // Runs a MIDlet from a manifest class name (dotted), as the app does for MIDlet-1. Returns the VM.
        public static Vm StartMidlet(ClassTable table, string dottedClassName)
        {
            var vm = new Vm(table);
            var cls = FindMainClass(table, dottedClassName);
            string internalName = cls != null ? cls.Name : dottedClassName.Trim().Replace('.', '/');
            Vm.Log("[VM] Instantiate " + internalName);
            var midlet = vm.NewInstance(internalName, "()V");
            Vm.Log("[VM] Calling " + internalName + ".startApp()");
            vm.InvokeVirtualInternal(182, midlet, "javax/microedition/midlet/MIDlet", "startApp", "()V", new object[0]);
            Vm.Log("[VM] startApp() returned");
            return vm;
        }

        // Same, with jar resources wired for Image.createImage(String).
        public static Vm StartMidlet(ClassTable table, string dottedClassName, Func<string, byte[]> resourceLoader)
        {
            MicroEmu.Lcdui.Image.ResourceLoader = resourceLoader;
            return StartMidlet(table, dottedClassName);
        }

        private static int NokiaManipulationToSpriteTransform(int manip)
        {
            bool flipH = (manip & 8192) != 0;
            bool flipV = (manip & 16384) != 0;
            int rot = manip & ~(8192 | 16384);
            if (flipH && flipV)
            {
                flipH = false;
                flipV = false;
                rot = (rot + 180) % 360;
            }
            if (!flipH && !flipV)
            {
                switch (rot)
                {
                    case 90: return Sprite.TRANS_ROT270;
                    case 180: return Sprite.TRANS_ROT180;
                    case 270: return Sprite.TRANS_ROT90;
                    default: return Sprite.TRANS_NONE;
                }
            }
            if (flipH)
            {
                switch (rot)
                {
                    case 90: return Sprite.TRANS_MIRROR_ROT270;
                    case 180: return Sprite.TRANS_MIRROR_ROT180;
                    case 270: return Sprite.TRANS_MIRROR_ROT90;
                    default: return Sprite.TRANS_MIRROR;
                }
            }
            // flipV
            switch (rot)
            {
                case 90: return Sprite.TRANS_MIRROR_ROT90;
                case 180: return Sprite.TRANS_MIRROR;
                case 270: return Sprite.TRANS_MIRROR_ROT270;
                default: return Sprite.TRANS_MIRROR_ROT180;
            }
        }

        private static int DecodeShortPixel(ushort v, int format, bool transparency)
        {
            switch (format)
            {
                case 4444: // TYPE_USHORT_4444_ARGB
                {
                    int a = transparency ? (((v >> 12) & 0xF) * 255 / 15) : 255;
                    int r = ((v >> 8) & 0xF) * 255 / 15;
                    int g = ((v >> 4) & 0xF) * 255 / 15;
                    int b = (v & 0xF) * 255 / 15;
                    return (a << 24) | (r << 16) | (g << 8) | b;
                }
                case 444: // TYPE_USHORT_444_RGB
                {
                    int r = ((v >> 8) & 0xF) * 255 / 15;
                    int g = ((v >> 4) & 0xF) * 255 / 15;
                    int b = (v & 0xF) * 255 / 15;
                    return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                }
                case 1555: // TYPE_USHORT_1555_ARGB
                {
                    int a = (!transparency || (v & 0x8000) != 0) ? 255 : 0;
                    int r = ((v >> 10) & 0x1F) * 255 / 31;
                    int g = ((v >> 5) & 0x1F) * 255 / 31;
                    int b = (v & 0x1F) * 255 / 31;
                    return (a << 24) | (r << 16) | (g << 8) | b;
                }
                case 555: // TYPE_USHORT_555_RGB
                {
                    int r = ((v >> 10) & 0x1F) * 255 / 31;
                    int g = ((v >> 5) & 0x1F) * 255 / 31;
                    int b = (v & 0x1F) * 255 / 31;
                    return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                }
                default: // 565 TYPE_USHORT_565_RGB
                {
                    int r = ((v >> 11) & 0x1F) * 255 / 31;
                    int g = ((v >> 5) & 0x3F) * 255 / 63;
                    int b = (v & 0x1F) * 255 / 31;
                    return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                }
            }
        }

        private static short EncodeShortPixel(int argb, int format)
        {
            int a = (argb >> 24) & 0xFF, r = (argb >> 16) & 0xFF, g = (argb >> 8) & 0xFF, b = argb & 0xFF;
            switch (format)
            {
                case 4444:
                    return unchecked((short)(((a >> 4) << 12) | ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4)));
                case 444:
                    return unchecked((short)(((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4)));
                case 1555:
                    return unchecked((short)(((a >= 128 ? 1 : 0) << 15) | ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3)));
                case 555:
                    return unchecked((short)(((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3)));
                default: // 565
                    return unchecked((short)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3)));
            }
        }

        public static object InvokeDirectGraphics(JDirectGraphics dg, string name, string desc, object[] args)
        {
            long t0 = DateTime.UtcNow.Ticks;
            try
            {
                lock (FrameLock.Sync) return InvokeDirectGraphicsCore(dg, name, desc, args);
            }
            finally
            {
                _dbgGfxTicks += DateTime.UtcNow.Ticks - t0;
                _dbgGfxCalls++;
            }
        }

        private static object InvokeDirectGraphicsCore(JDirectGraphics dg, string name, string desc, object[] args)
        {
            Graphics g = dg.G;
            switch (name + desc)
            {
                case "setARGBColor(I)V":
                    g.SetArgbColor((int)args[0]);
                    return null;
                case "getAlphaComponent()I":
                    return g.AlphaComponent;
                case "getNativePixelFormat()I":
                    return 8888;
                case "drawImage(Ljavax/microedition/lcdui/Image;IIII)V":
                {
                    var img = (MicroEmu.Lcdui.Image)args[0];
                    if (img == null) throw new NullReferenceException("img");
                    int x = (int)args[1], y = (int)args[2], anchor = (int)args[3], manip = (int)args[4];
                    int trans = NokiaManipulationToSpriteTransform(manip);
                    g.DrawRegion(img, 0, 0, img.Width, img.Height, trans, x, y, anchor);
                    return null;
                }
                case "drawTriangle(IIIIIII)V":
                    g.DrawTriangleArgb((int)args[0], (int)args[1], (int)args[2], (int)args[3], (int)args[4], (int)args[5], (int)args[6]);
                    return null;
                case "fillTriangle(IIIIIII)V":
                    g.FillTriangleArgb((int)args[0], (int)args[1], (int)args[2], (int)args[3], (int)args[4], (int)args[5], (int)args[6]);
                    return null;
                case "drawPolygon([II[IIII)V":
                    g.DrawPolygonArgb((int[])args[0], (int)args[1], (int[])args[2], (int)args[3], (int)args[4], (int)args[5]);
                    return null;
                case "fillPolygon([II[IIII)V":
                    g.FillPolygonArgb((int[])args[0], (int)args[1], (int[])args[2], (int)args[3], (int)args[4], (int)args[5]);
                    return null;
                case "drawPixels([IZIIIIIIII)V":
                {
                    var pix = (int[])args[0];
                    bool trans = (int)args[1] != 0;
                    int off = (int)args[2], scan = (int)args[3], x = (int)args[4], y = (int)args[5], w = (int)args[6], h = (int)args[7], manip = (int)args[8], fmt = (int)args[9];
                    if (pix == null || w <= 0 || h <= 0) return null;
                    var argb = new int[w * h];
                    for (int row = 0; row < h; row++)
                    {
                        for (int col = 0; col < w; col++)
                        {
                            int c = pix[off + row * scan + col];
                            if (fmt == 888 || !trans) c = unchecked((int)0xFF000000) | (c & 0x00FFFFFF);
                            argb[row * w + col] = c;
                        }
                    }
                    var tmp = MicroEmu.Lcdui.Image.CreateRGBImage(argb, w, h, trans);
                    g.DrawRegion(tmp, 0, 0, w, h, NokiaManipulationToSpriteTransform(manip), x, y, Graphics.LEFT | Graphics.TOP);
                    return null;
                }
                case "drawPixels([SZIIIIIIII)V":
                {
                    var pix = (short[])args[0];
                    bool trans = (int)args[1] != 0;
                    int off = (int)args[2], scan = (int)args[3], x = (int)args[4], y = (int)args[5], w = (int)args[6], h = (int)args[7], manip = (int)args[8], fmt = (int)args[9];
                    if (pix == null || w <= 0 || h <= 0) return null;
                    var argb = new int[w * h];
                    for (int row = 0; row < h; row++)
                    {
                        for (int col = 0; col < w; col++)
                        {
                            argb[row * w + col] = DecodeShortPixel(unchecked((ushort)pix[off + row * scan + col]), fmt, trans);
                        }
                    }
                    var tmp = MicroEmu.Lcdui.Image.CreateRGBImage(argb, w, h, trans);
                    g.DrawRegion(tmp, 0, 0, w, h, NokiaManipulationToSpriteTransform(manip), x, y, Graphics.LEFT | Graphics.TOP);
                    return null;
                }
                case "drawPixels([B[BIIIIIIII)V":
                {
                    var pix = (byte[])args[0];
                    var mask = (byte[])args[1];
                    int off = (int)args[2], scan = (int)args[3], x = (int)args[4], y = (int)args[5], w = (int)args[6], h = (int)args[7], manip = (int)args[8], fmt = (int)args[9];
                    if (pix == null || w <= 0 || h <= 0) return null;
                    var argb = new int[w * h];
                    for (int row = 0; row < h; row++)
                    {
                        for (int col = 0; col < w; col++)
                        {
                            int idx = off + row * scan + col;
                            byte bv = pix[idx];
                            int c;
                            if (fmt == 332)
                            {
                                int r = ((bv >> 5) & 0x7) * 255 / 7;
                                int gg = ((bv >> 2) & 0x7) * 255 / 7;
                                int b = (bv & 0x3) * 255 / 3;
                                c = unchecked((int)0xFF000000) | (r << 16) | (gg << 8) | b;
                            }
                            else
                            {
                                int gray = bv & 0xFF;
                                c = unchecked((int)0xFF000000) | (gray << 16) | (gray << 8) | gray;
                            }
                            if (mask != null && idx < mask.Length) c = ((mask[idx] & 0xFF) << 24) | (c & 0x00FFFFFF);
                            argb[row * w + col] = c;
                        }
                    }
                    var tmp = MicroEmu.Lcdui.Image.CreateRGBImage(argb, w, h, mask != null);
                    g.DrawRegion(tmp, 0, 0, w, h, NokiaManipulationToSpriteTransform(manip), x, y, Graphics.LEFT | Graphics.TOP);
                    return null;
                }
                case "getPixels([IIIIIIII)V":
                {
                    var pix = (int[])args[0];
                    int off = (int)args[1], scan = (int)args[2], x = (int)args[3] + g.TranslateX, y = (int)args[4] + g.TranslateY, w = (int)args[5], h = (int)args[6], fmt = (int)args[7];
                    if (pix == null || w <= 0 || h <= 0) return null;
                    int[] buf = g.BufferPixels;
                    int bw = g.BufferWidth, bh = g.BufferHeight;
                    for (int row = 0; row < h; row++)
                    {
                        int sy = y + row;
                        for (int col = 0; col < w; col++)
                        {
                            int sx = x + col;
                            int c = (sx >= 0 && sx < bw && sy >= 0 && sy < bh) ? buf[sy * bw + sx] : 0;
                            if (fmt == 888) c &= 0x00FFFFFF;
                            pix[off + row * scan + col] = c;
                        }
                    }
                    return null;
                }
                case "getPixels([SIIIIIII)V":
                {
                    var pix = (short[])args[0];
                    int off = (int)args[1], scan = (int)args[2], x = (int)args[3] + g.TranslateX, y = (int)args[4] + g.TranslateY, w = (int)args[5], h = (int)args[6], fmt = (int)args[7];
                    if (pix == null || w <= 0 || h <= 0) return null;
                    int[] buf = g.BufferPixels;
                    int bw = g.BufferWidth, bh = g.BufferHeight;
                    for (int row = 0; row < h; row++)
                    {
                        int sy = y + row;
                        for (int col = 0; col < w; col++)
                        {
                            int sx = x + col;
                            int c = (sx >= 0 && sx < bw && sy >= 0 && sy < bh) ? buf[sy * bw + sx] : 0;
                            pix[off + row * scan + col] = EncodeShortPixel(c, fmt);
                        }
                    }
                    return null;
                }
                case "getPixels([B[BIIIIIII)V":
                {
                    var pix = (byte[])args[0];
                    var mask = (byte[])args[1];
                    int off = (int)args[2], scan = (int)args[3], x = (int)args[4] + g.TranslateX, y = (int)args[5] + g.TranslateY, w = (int)args[6], h = (int)args[7], fmt = (int)args[8];
                    if (pix == null || w <= 0 || h <= 0) return null;
                    int[] buf = g.BufferPixels;
                    int bw = g.BufferWidth, bh = g.BufferHeight;
                    for (int row = 0; row < h; row++)
                    {
                        int sy = y + row;
                        for (int col = 0; col < w; col++)
                        {
                            int sx = x + col;
                            int c = (sx >= 0 && sx < bw && sy >= 0 && sy < bh) ? buf[sy * bw + sx] : 0;
                            int idx = off + row * scan + col;
                            if (fmt == 332)
                                pix[idx] = (byte)((((c >> 21) & 0x7) << 5) | (((c >> 13) & 0x7) << 2) | ((c >> 6) & 0x3));
                            else
                                pix[idx] = (byte)((((c >> 16) & 0xFF) + ((c >> 8) & 0xFF) + (c & 0xFF)) / 3);
                            if (mask != null && idx < mask.Length) mask[idx] = (byte)((c >> 24) & 0xFF);
                        }
                    }
                    return null;
                }
            }
            throw new MissingMethodException("com/nokia/mid/ui/DirectGraphics." + name + desc + " is not supported yet");
        }
    }
}
