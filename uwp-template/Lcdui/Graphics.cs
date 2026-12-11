// Software renderer that stands in for javax.microedition.lcdui.Graphics.
// Draws into a 32-bit ARGB buffer (0xAARRGGBB). Only the operations the first port needs
// are implemented; drawString/drawImage/arcs are TODO (they need a font and image backend).
using System;

namespace MicroEmu.Lcdui
{
    public class Graphics
    {
        public const int SOLID = 0;
        public const int DOTTED = 1;
        public const int LEFT = 4;
        public const int RIGHT = 8;
        public const int TOP = 16;
        public const int BOTTOM = 32;
        public const int BASELINE = 64;
        public const int HCENTER = 1;
        public const int VCENTER = 2;

        private readonly int[] _buffer;
        private readonly int _bufferWidth;
        private readonly int _bufferHeight;

        private int _color = unchecked((int)0xFF000000);
        private int _translateX;
        private int _translateY;
        private int _clipX, _clipY, _clipW, _clipH;
        private Font _font = Font.DefaultFont;

        public Graphics(int[] buffer, int width, int height)
        {
            _buffer = buffer;
            _bufferWidth = width;
            _bufferHeight = height;
            ResetClip();
        }

        public void ResetClip()
        {
            _clipX = 0;
            _clipY = 0;
            _clipW = _bufferWidth;
            _clipH = _bufferHeight;
        }

        public void SetClip(int x, int y, int width, int height)
        {
            // The MIDP clip is relative to the current translation.
            _clipX = x + _translateX;
            _clipY = y + _translateY;
            _clipW = width;
            _clipH = height;
            ClampClip();
        }

        public void ClipRect(int x, int y, int width, int height)
        {
            int nx = x + _translateX;
            int ny = y + _translateY;
            int x0 = Math.Max(_clipX, nx);
            int y0 = Math.Max(_clipY, ny);
            int x1 = Math.Min(_clipX + _clipW, nx + width);
            int y1 = Math.Min(_clipY + _clipH, ny + height);
            _clipX = x0;
            _clipY = y0;
            _clipW = Math.Max(0, x1 - x0);
            _clipH = Math.Max(0, y1 - y0);
        }

        private void ClampClip()
        {
            int x0 = Math.Max(0, _clipX);
            int y0 = Math.Max(0, _clipY);
            int x1 = Math.Min(_bufferWidth, _clipX + _clipW);
            int y1 = Math.Min(_bufferHeight, _clipY + _clipH);
            _clipX = x0;
            _clipY = y0;
            _clipW = Math.Max(0, x1 - x0);
            _clipH = Math.Max(0, y1 - y0);
        }

        public int ClipX { get { return _clipX - _translateX; } }
        public int ClipY { get { return _clipY - _translateY; } }
        public int ClipWidth { get { return _clipW; } }
        public int ClipHeight { get { return _clipH; } }

        public int Color
        {
            get { return _color & 0x00FFFFFF; }
        }

        public void SetColor(int rgb)
        {
            _color = unchecked((int)0xFF000000) | (rgb & 0x00FFFFFF);
        }

        public void SetColor(int red, int green, int blue)
        {
            SetColor((red << 16) | (green << 8) | blue);
        }

        public void SetGrayScale(int grey)
        {
            if (grey < 0 || grey > 255) throw new ArgumentException("grey must be 0..255");
            SetColor(grey, grey, grey);
        }

        public int RedComponent { get { return (_color >> 16) & 0xFF; } }
        public int GreenComponent { get { return (_color >> 8) & 0xFF; } }
        public int BlueComponent { get { return _color & 0xFF; } }
        public int GrayScale { get { return (RedComponent + GreenComponent + BlueComponent) / 3; } }

        public int TranslateX { get { return _translateX; } }
        public int TranslateY { get { return _translateY; } }

        public void Translate(int x, int y)
        {
            _translateX += x;
            _translateY += y;
        }

        private void Plot(int x, int y)
        {
            if (x < _clipX || y < _clipY || x >= _clipX + _clipW || y >= _clipY + _clipH) return;
            _buffer[y * _bufferWidth + x] = _color;
        }

        public void FillRect(int x, int y, int width, int height)
        {
            if (width <= 0 || height <= 0) return;
            int x0 = Math.Max(_clipX, x + _translateX);
            int y0 = Math.Max(_clipY, y + _translateY);
            int x1 = Math.Min(_clipX + _clipW, x + _translateX + width);
            int y1 = Math.Min(_clipY + _clipH, y + _translateY + height);
            for (int py = y0; py < y1; py++)
            {
                int row = py * _bufferWidth;
                for (int px = x0; px < x1; px++)
                {
                    _buffer[row + px] = _color;
                }
            }
        }

        public void DrawRect(int x, int y, int width, int height)
        {
            if (width < 0 || height < 0) return;
            DrawLine(x, y, x + width, y);
            DrawLine(x, y + height, x + width, y + height);
            DrawLine(x, y, x, y + height);
            DrawLine(x + width, y, x + width, y + height);
        }

        // Bresenham line in device space after translation.
        public void DrawLine(int x1, int y1, int x2, int y2)
        {
            x1 += _translateX; y1 += _translateY;
            x2 += _translateX; y2 += _translateY;
            int dx = Math.Abs(x2 - x1), sx = x1 < x2 ? 1 : -1;
            int dy = -Math.Abs(y2 - y1), sy = y1 < y2 ? 1 : -1;
            int err = dx + dy;
            while (true)
            {
                Plot(x1, y1);
                if (x1 == x2 && y1 == y2) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x1 += sx; }
                if (e2 <= dx) { err += dx; y1 += sy; }
            }
        }

        // Copies ARGB pixels into the target (MIDP drawRGB). processAlpha=false ignores alpha.
        public void DrawRGB(int[] rgbData, int offset, int scanlength, int x, int y, int width, int height, bool processAlpha)
        {
            for (int row = 0; row < height; row++)
            {
                for (int col = 0; col < width; col++)
                {
                    int src = rgbData[offset + row * scanlength + col];
                    int px = x + col + _translateX;
                    int py = y + row + _translateY;
                    if (px < _clipX || py < _clipY || px >= _clipX + _clipW || py >= _clipY + _clipH) continue;
                    int alpha = (src >> 24) & 0xFF;
                    if (processAlpha && alpha == 0) continue;
                    _buffer[py * _bufferWidth + px] = processAlpha ? src : (unchecked((int)0xFF000000) | (src & 0x00FFFFFF));
                }
            }
        }

        public Font GetFont() { return _font; }

        public void SetFont(Font font)
        {
            if (font == null) throw new ArgumentNullException("font");
            _font = font;
        }

        // MIDP anchor: horizontal LEFT/HCENTER/RIGHT, vertical TOP/BASELINE/BOTTOM/VCENTER.
        // A zero anchor is treated as LEFT|TOP's default for drawString (LEFT|BASELINE per spec).
        public void DrawString(string str, int x, int y, int anchor)
        {
            if (str == null) throw new ArgumentNullException("str");
            DrawSubstring(str, 0, str.Length, x, y, anchor);
        }

        public void DrawSubstring(string str, int offset, int len, int x, int y, int anchor)
        {
            if (str == null) throw new ArgumentNullException("str");
            int width = _font.SubstringWidth(str, offset, len);
            int left = x;
            if ((anchor & HCENTER) != 0) left = x - width / 2;
            else if ((anchor & RIGHT) != 0) left = x - width;
            int top = y;
            if ((anchor & BASELINE) != 0) top = y - _font.BaselinePosition;
            else if ((anchor & BOTTOM) != 0) top = y - _font.Height;
            else if ((anchor & VCENTER) != 0) top = y - _font.Height / 2;

            int dx = left;
            for (int i = 0; i < len; i++)
            {
                char ch = str[offset + i];
                DrawGlyph(ch, dx + _translateX, top + _translateY);
                dx += _font.CharWidth(ch);
            }
        }

        public void DrawChar(char ch, int x, int y, int anchor)
        {
            DrawSubstring(ch.ToString(), 0, 1, x, y, anchor);
        }

        private void DrawGlyph(char ch, int x, int y)
        {
            Font.Renderer.DrawChar(_buffer, _bufferWidth, _bufferHeight, _font, ch, x, y, unchecked((int)0xFF000000) | (_color & 0x00FFFFFF), _clipX, _clipY, _clipW, _clipH);
        }

        // TODO: drawImage, drawArc/fillArc and drawRoundRect need an image backend and are not in this slice.
    }
}
