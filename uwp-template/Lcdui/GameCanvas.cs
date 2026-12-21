// Port of javax.microedition.lcdui.game.GameCanvas. Drawing goes to an offscreen buffer
// (getGraphics) and is shown when flushGraphics is called. Key states are one bit per game action
// (1 << gameAction), latched between calls to getKeyStates.
using System;

namespace MicroEmu.Lcdui
{
    // Guards the shared back buffer and front buffer. With dual-core execution, the game thread
    // draws (Graphics calls, M3G rendering) while the UI thread copies the front buffer to the
    // screen, so every draw, flush copy and screen copy takes this lock. Never call Repaint or
    // interpreted callbacks while holding it.
    public static class FrameLock
    {
        public static readonly object Sync = new object();
    }

    public abstract class GameCanvas : Canvas
    {
        // True when the screen shows the flushed back buffer; false lets a subclass paint normally.
        public virtual bool ShowsFrontBuffer { get { return true; } }

        public const int UP_PRESSED = 1 << Canvas.UP;
        public const int DOWN_PRESSED = 1 << Canvas.DOWN;
        public const int LEFT_PRESSED = 1 << Canvas.LEFT;
        public const int RIGHT_PRESSED = 1 << Canvas.RIGHT;
        public const int FIRE_PRESSED = 1 << Canvas.FIRE;
        public const int GAME_A_PRESSED = 1 << Canvas.GAME_A;
        public const int GAME_B_PRESSED = 1 << Canvas.GAME_B;
        public const int GAME_C_PRESSED = 1 << Canvas.GAME_C;
        public const int GAME_D_PRESSED = 1 << Canvas.GAME_D;

        private readonly Image _buffer;
        private readonly Image _front;
        private readonly Graphics _graphics;
        private readonly bool _suppressKeyEvents;
        private int _latchedKeyState;
        private int _actualKeyState;

        protected GameCanvas(bool suppressKeyEvents) : base()
        {
            _suppressKeyEvents = suppressKeyEvents;
            _buffer = Image.CreateImage(ScreenWidth, ScreenHeight);
            _front = Image.CreateImage(ScreenWidth, ScreenHeight);
            _graphics = _buffer.GetGraphics();
            // Both buffers start white, the same background the display clears to.
            for (int i = 0; i < _buffer.Pixels.Length; i++) _buffer.Pixels[i] = unchecked((int)0xFFFFFFFF);
            for (int i = 0; i < _front.Pixels.Length; i++) _front.Pixels[i] = unchecked((int)0xFFFFFFFF);
        }

        internal bool SuppressKeyEvents { get { return _suppressKeyEvents; } }

        // The image the host shows for this canvas: the last flushed frame.
        internal Image FrontBuffer { get { return _front; } }

        protected internal Graphics GetGraphics() { return _graphics; }

        public void FlushGraphics(int x, int y, int width, int height)
        {
            int x0 = Math.Max(0, x), y0 = Math.Max(0, y);
            int x1 = Math.Min(ScreenWidth, x + width), y1 = Math.Min(ScreenHeight, y + height);
            if (x0 >= x1 || y0 >= y1) return;
            lock (FrameLock.Sync)
            {
                if (x0 == 0 && x1 == ScreenWidth)
                {
                    int start = y0 * ScreenWidth;
                    Array.Copy(_buffer.Pixels, start, _front.Pixels, start, (y1 - y0) * ScreenWidth);
                }
                else
                {
                    int span = x1 - x0;
                    for (int row = y0; row < y1; row++)
                        Array.Copy(_buffer.Pixels, row * ScreenWidth + x0, _front.Pixels, row * ScreenWidth + x0, span);
                }
            }
            Repaint();
        }

        public void FlushGraphics()
        {
            FlushGraphics(0, 0, ScreenWidth, ScreenHeight);
        }

        // Key states: keys pressed since the last call, plus keys still held.
        public int GetKeyStates()
        {
            lock (this)
            {
                // Keys pressed since the last call (even if already released) plus keys still down.
                int ret = _latchedKeyState | _actualKeyState;
                _latchedKeyState = 0;
                return ret;
            }
        }

        internal void SetKeyState(int keyCode, bool down)
        {
            int action = GetGameAction(keyCode);
            if (action == 0) return;
            int bit = 1 << action;
            lock (this)
            {
                if (down)
                {
                    _latchedKeyState |= bit;
                    _actualKeyState |= bit;
                }
                else
                {
                    _actualKeyState &= ~bit;
                }
            }
        }
    }
}
