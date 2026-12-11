// Port of javax.microedition.lcdui.game.GameCanvas: an offscreen buffer, explicit flush and
// latched key states. Interpreted GameCanvas subclasses get an InterpCanvas host that derives
// from this class, so both Canvas and GameCanvas MIDlets use the same input routing.
using System;

namespace MicroEmu.Lcdui
{
    public class GameCanvas : Canvas
    {
        private readonly Image _buffer;
        private readonly Image _front;
        private readonly Graphics _graphics;
        private int _keyStates;

        public GameCanvas(bool suppressCommands) : base()
        {
            _buffer = Image.CreateImage(Width, Height);
            _front = Image.CreateImage(Width, Height);
            _graphics = _buffer.GetGraphics();
        }

        public Graphics GetGraphics() { return _graphics; }

        public void FlushGraphics()
        {
            Buffer.BlockCopy(_buffer.Pixels, 0, _front.Pixels, 0, _front.Pixels.Length * 4);
            Repaint();
        }

        public void FlushGraphics(int x, int y, int width, int height)
        {
            int w = Math.Min(width, Width - x);
            int h = Math.Min(height, Height - y);
            for (int row = 0; row < h; row++)
            {
                int src = (y + row) * Width + x;
                Buffer.BlockCopy(_buffer.Pixels, src, _front.Pixels, src, w * 4);
            }
            Repaint();
        }

        // One bit per game key (UP..GAME_D), as in MIDP.
        public int GetKeyStates() { return _keyStates; }

        internal void SetKeyState(int keyCode, bool down)
        {
            int bit;
            switch (GetGameAction(keyCode))
            {
                case UP: bit = 1; break;     // GameCanvas.UP..GAME_D are bit flags, not Canvas game actions
                case DOWN: bit = 2; break;
                case LEFT: bit = 4; break;
                case RIGHT: bit = 8; break;
                case FIRE: bit = 16; break;
                case GAME_A: bit = 32; break;
                case GAME_B: bit = 64; break;
                case GAME_C: bit = 128; break;
                case GAME_D: bit = 256; break;
                default: return;
            }
            if (down) _keyStates |= bit;
            else _keyStates &= ~bit;
        }

        protected internal override void Paint(Graphics g)
        {
            g.DrawImage(_front, 0, 0, 0);
        }
    }
}
