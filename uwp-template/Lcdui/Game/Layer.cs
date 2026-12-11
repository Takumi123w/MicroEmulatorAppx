// Port of javax.microedition.lcdui.game.Layer: a rectangle that can be painted and moved.
using System;

namespace MicroEmu.Lcdui.Game
{
    public abstract class Layer
    {
        private int _width;
        private int _height;
        private int _x;
        private int _y;
        private bool _visible;

        internal Layer(int x, int y, int width, int height, bool visible)
        {
            SetSize(width, height);
            SetPosition(x, y);
            SetVisible(visible);
        }

        internal void SetSize(int width, int height)
        {
            if (width < 1 || height < 1) throw new ArgumentException("size must be at least 1x1");
            _width = width;
            _height = height;
        }

        public int GetWidth() { return _width; }

        public int GetHeight() { return _height; }

        public int GetX() { return _x; }

        public int GetY() { return _y; }

        public bool IsVisible() { return _visible; }

        public void Move(int dx, int dy)
        {
            _x += dx;
            _y += dy;
        }

        public void SetPosition(int x, int y)
        {
            _x = x;
            _y = y;
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
        }

        public abstract void Paint(Graphics g);
    }
}
