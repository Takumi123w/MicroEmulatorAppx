// Software renderer that stands in for javax.microedition.lcdui.Graphics.
// Draws into a 32-bit ARGB buffer (0xAARRGGBB). Image drawing uses the Image/PNG backend;
// arcs, round rects, drawRegion and the SOLID/DOTTED stroke styles are in.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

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
        private int _strokeStyle = SOLID;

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

        public int ArgbColor { get { return _color; } }
        public int AlphaComponent { get { return (_color >> 24) & 0xFF; } }
        public void SetArgbColor(int argb) { _color = argb; }
        public int[] BufferPixels { get { return _buffer; } }
        public int BufferWidth { get { return _bufferWidth; } }
        public int BufferHeight { get { return _bufferHeight; } }
        internal int RawClipX { get { return _clipX; } }
        internal int RawClipY { get { return _clipY; } }
        internal int RawClipW { get { return _clipW; } }
        internal int RawClipH { get { return _clipH; } }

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

        private void BlendIdx(int idx, int argb)
        {
            int a = (int)((uint)argb >> 24);
            if (a == 0) return;
            if (a == 255) { _buffer[idx] = argb; return; }
            int dst = _buffer[idx];
            int inv = 255 - a;
            // Exact /255 (not >>8): a 50% white-over-green blend must land on exactly 255.
            int r = (((argb >> 16) & 0xFF) * a + ((dst >> 16) & 0xFF) * inv) / 255;
            int g = (((argb >> 8) & 0xFF) * a + ((dst >> 8) & 0xFF) * inv) / 255;
            int b = ((argb & 0xFF) * a + (dst & 0xFF) * inv) / 255;
            _buffer[idx] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
        }

        private void BlendSpan(int rowStart, int x0, int x1, int argb)
        {
            if (x0 >= x1) return;
            int a = (int)((uint)argb >> 24);
            if (a == 0) return;
            if (a == 255)
            {
                int first = rowStart + x0;
                int span = x1 - x0;
                for (int i = 0; i < span; i++) _buffer[first + i] = argb;
                return;
            }
            int srcR = (argb >> 16) & 0xFF;
            int srcG = (argb >> 8) & 0xFF;
            int srcB = argb & 0xFF;
            int inv = 255 - a;
            int srcRBase = srcR * a;
            int srcGBase = srcG * a;
            int srcBBase = srcB * a;
            int idx = rowStart + x0;
            for (int px = x0; px < x1; px++, idx++)
            {
                int dst = _buffer[idx];
                int r = (srcRBase + ((dst >> 16) & 0xFF) * inv) / 255;
                int g = (srcGBase + ((dst >> 8) & 0xFF) * inv) / 255;
                int b = (srcBBase + (dst & 0xFF) * inv) / 255;
                _buffer[idx] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
            }
        }

        public void PlotArgb(int x, int y, int argb)
        {
            int px = x + _translateX;
            int py = y + _translateY;
            if (px < _clipX || py < _clipY || px >= _clipX + _clipW || py >= _clipY + _clipH) return;
            BlendIdx(py * _bufferWidth + px, argb);
        }

        private void Plot(int x, int y)
        {
            if (x < _clipX || y < _clipY || x >= _clipX + _clipW || y >= _clipY + _clipH) return;
            BlendIdx(y * _bufferWidth + x, _color);
        }

        public void FillRect(int x, int y, int width, int height)
        {
            if (width <= 0 || height <= 0) return;
            int x0 = Math.Max(_clipX, x + _translateX);
            int y0 = Math.Max(_clipY, y + _translateY);
            int x1 = Math.Min(_clipX + _clipW, x + _translateX + width);
            int y1 = Math.Min(_clipY + _clipH, y + _translateY + height);
            int a = (int)((uint)_color >> 24);
            if (a == 0) return;
            if (a == 255)
            {
                if (x0 >= x1 || y0 >= y1) return;
                int firstRow = y0 * _bufferWidth;
                int span = x1 - x0;
                for (int px = x0; px < x1; px++) _buffer[firstRow + px] = _color;
                if (span >= 16)
                {
                    int srcOff = firstRow + x0;
                    for (int py = y0 + 1; py < y1; py++)
                        Array.Copy(_buffer, srcOff, _buffer, py * _bufferWidth + x0, span);
                }
                else
                {
                    for (int py = y0 + 1; py < y1; py++)
                    {
                        int row = py * _bufferWidth;
                        for (int px = x0; px < x1; px++) _buffer[row + px] = _color;
                    }
                }
            }
            else
            {
                for (int py = y0; py < y1; py++)
                {
                    BlendSpan(py * _bufferWidth, x0, x1, _color);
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

        // MIDP stroke style for draw operations (lines, rects, round rects, arcs). Fill operations
        // ignore it. DOTTED draws every other pixel along the stroke.
        public int StrokeStyle { get { return _strokeStyle; } }

        public void SetStrokeStyle(int style)
        {
            if (style != SOLID && style != DOTTED) throw new ArgumentException("bad stroke style");
            _strokeStyle = style;
        }

        // Bresenham line in device space after translation.
        public void DrawLine(int x1, int y1, int x2, int y2)
        {
            x1 += _translateX; y1 += _translateY;
            x2 += _translateX; y2 += _translateY;
            if (_strokeStyle == SOLID && (((uint)_color >> 24) == 255))
            {
                if (y1 == y2)
                {
                    if (y1 < _clipY || y1 >= _clipY + _clipH) return;
                    int x0 = Math.Max(_clipX, Math.Min(x1, x2));
                    int xe = Math.Min(_clipX + _clipW - 1, Math.Max(x1, x2));
                    int row = y1 * _bufferWidth;
                    for (int px = x0; px <= xe; px++) _buffer[row + px] = _color;
                    return;
                }
                if (x1 == x2)
                {
                    if (x1 < _clipX || x1 >= _clipX + _clipW) return;
                    int y0 = Math.Max(_clipY, Math.Min(y1, y2));
                    int ye = Math.Min(_clipY + _clipH - 1, Math.Max(y1, y2));
                    for (int py = y0; py <= ye; py++) _buffer[py * _bufferWidth + x1] = _color;
                    return;
                }
            }
            int dx = Math.Abs(x2 - x1), sx = x1 < x2 ? 1 : -1;
            int dy = -Math.Abs(y2 - y1), sy = y1 < y2 ? 1 : -1;
            int err = dx + dy;
            int step = 0;
            while (true)
            {
                if (_strokeStyle == SOLID || step % 2 == 0) Plot(x1, y1);
                step++;
                if (x1 == x2 && y1 == y2) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x1 += sx; }
                if (e2 <= dx) { err += dx; y1 += sy; }
            }
        }

        private sealed class RgbCacheEntry
        {
            public int[] Pixels;
            public int Width;
            public int Height;
        }

        private const int RgbCacheMax = 32;
        private static readonly Dictionary<long, RgbCacheEntry> _rgbCache = new Dictionary<long, RgbCacheEntry>(RgbCacheMax);
        private static readonly LinkedList<long> _rgbCacheOrder = new LinkedList<long>();
        private static readonly object _rgbCacheLock = new object();

        private static long ComputeRgbCacheKey(int[] rgbData, int offset, int scanlength, int width, int height, bool processAlpha)
        {
            unchecked
            {
                long h = unchecked((long)14695981039346656037UL);
                h = (h ^ (uint)RuntimeHelpers.GetHashCode(rgbData)) * 1099511628211L;
                h = (h ^ (uint)offset) * 1099511628211L;
                h = (h ^ (uint)scanlength) * 1099511628211L;
                h = (h ^ (uint)width) * 1099511628211L;
                h = (h ^ (uint)height) * 1099511628211L;
                h = (h ^ (processAlpha ? 1u : 0u)) * 1099511628211L;
                int step = Math.Max(1, (width * height) / 64);
                for (int r = 0; r < height; r += Math.Max(1, step / Math.Max(1, width)))
                {
                    int rowOff = offset + r * scanlength;
                    for (int c = 0; c < width; c += step)
                    {
                        int idx = rowOff + c;
                        if ((uint)idx < (uint)rgbData.Length)
                            h = (h ^ (uint)rgbData[idx]) * 1099511628211L;
                    }
                }
                return h;
            }
        }

        private static int[] GetOrBuildCachedRgb(int[] rgbData, int offset, int scanlength, int width, int height, bool processAlpha)
        {
            long key = ComputeRgbCacheKey(rgbData, offset, scanlength, width, height, processAlpha);
            lock (_rgbCacheLock)
            {
                RgbCacheEntry entry;
                if (_rgbCache.TryGetValue(key, out entry) && entry.Width == width && entry.Height == height)
                {
                    _rgbCacheOrder.Remove(key);
                    _rgbCacheOrder.AddFirst(key);
                    return entry.Pixels;
                }
            }

            int[] baked = new int[width * height];
            if (processAlpha)
            {
                for (int r = 0; r < height; r++)
                {
                    int srcBase = offset + r * scanlength;
                    int dstBase = r * width;
                    for (int c = 0; c < width; c++)
                    {
                        int src = rgbData[srcBase + c];
                        baked[dstBase + c] = ((src >> 24) & 0xFF) == 0 ? 0 : src;
                    }
                }
            }
            else
            {
                const int Opaque = unchecked((int)0xFF000000);
                for (int r = 0; r < height; r++)
                {
                    int srcBase = offset + r * scanlength;
                    int dstBase = r * width;
                    for (int c = 0; c < width; c++)
                        baked[dstBase + c] = Opaque | (rgbData[srcBase + c] & 0x00FFFFFF);
                }
            }

            lock (_rgbCacheLock)
            {
                if (_rgbCache.Count >= RgbCacheMax && _rgbCacheOrder.Last != null)
                {
                    long evict = _rgbCacheOrder.Last.Value;
                    _rgbCacheOrder.RemoveLast();
                    _rgbCache.Remove(evict);
                }
                _rgbCache[key] = new RgbCacheEntry { Pixels = baked, Width = width, Height = height };
                _rgbCacheOrder.Remove(key);
                _rgbCacheOrder.AddFirst(key);
            }
            return baked;
        }

        // Copies ARGB pixels into the target (MIDP drawRGB). processAlpha=false ignores alpha.
        public void DrawRGB(int[] rgbData, int offset, int scanlength, int x, int y, int width, int height, bool processAlpha)
        {
            if (rgbData == null || width <= 0 || height <= 0) return;
            int dstX0 = x + _translateX;
            int dstY0 = y + _translateY;
            int xStart = Math.Max(_clipX, dstX0);
            int yStart = Math.Max(_clipY, dstY0);
            int xEnd = Math.Min(_clipX + _clipW, dstX0 + width);
            int yEnd = Math.Min(_clipY + _clipH, dstY0 + height);
            if (xStart >= xEnd || yStart >= yEnd) return;
            int rowStart = yStart - dstY0;
            int rowEnd = yEnd - dstY0;
            int colStart = xStart - dstX0;
            int colEnd = xEnd - dstX0;

            int[] cached = GetOrBuildCachedRgb(rgbData, offset, scanlength, width, height, processAlpha);
            int span = colEnd - colStart;
            if (processAlpha)
            {
                for (int row = rowStart; row < rowEnd; row++)
                {
                    int srcBase = row * width + colStart;
                    int dstRow = (dstY0 + row) * _bufferWidth + xStart;
                    for (int i = 0; i < span; i++)
                    {
                        int src = cached[srcBase + i];
                        if (((src >> 24) & 0xFF) != 0) _buffer[dstRow + i] = src;
                    }
                }
            }
            else
            {
                for (int row = rowStart; row < rowEnd; row++)
                {
                    Array.Copy(cached, row * width + colStart, _buffer, (dstY0 + row) * _bufferWidth + xStart, span);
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

        public void DrawChars(char[] data, int offset, int length, int x, int y, int anchor)
        {
            DrawSubstring(new string(data, offset, length), 0, length, x, y, anchor);
        }

        // Solid triangle fill. A pixel is inside when it lies on the same side of all three edges
        // (the winding test), which handles every vertex order without special cases.
        public void FillTriangle(int x1, int y1, int x2, int y2, int x3, int y3)
        {
            x1 += _translateX; y1 += _translateY;
            x2 += _translateX; y2 += _translateY;
            x3 += _translateX; y3 += _translateY;
            int x0 = Math.Max(_clipX, Math.Min(x1, Math.Min(x2, x3)));
            int y0 = Math.Max(_clipY, Math.Min(y1, Math.Min(y2, y3)));
            int xEnd = Math.Min(_clipX + _clipW - 1, Math.Max(x1, Math.Max(x2, x3)));
            int yEnd = Math.Min(_clipY + _clipH - 1, Math.Max(y1, Math.Max(y2, y3)));
            if (x0 > xEnd || y0 > yEnd) return;
            int e12x = x2 - x1, e12y = y2 - y1;
            int e23x = x3 - x2, e23y = y3 - y2;
            int e31x = x1 - x3, e31y = y1 - y3;
            int daDx = -2 * e12y, dbDx = -2 * e23y, dcDx = -2 * e31y;
            int daDy = 2 * e12x, dbDy = 2 * e23x, dcDy = 2 * e31x;
            int dx01 = 2 * (x0 - x1) + 1, dy01 = 2 * (y0 - y1) + 1;
            int dx02 = 2 * (x0 - x2) + 1, dy02 = 2 * (y0 - y2) + 1;
            int dx03 = 2 * (x0 - x3) + 1, dy03 = 2 * (y0 - y3) + 1;
            int aRow = e12x * dy01 - e12y * dx01;
            int bRow = e23x * dy02 - e23y * dx02;
            int cRow = e31x * dy03 - e31y * dx03;
            for (int py = y0; py <= yEnd; py++)
            {
                int row = py * _bufferWidth;
                int a = aRow, b = bRow, c = cRow;
                for (int px = x0; px <= xEnd; px++)
                {
                    if ((a >= 0 && b >= 0 && c >= 0) || (a <= 0 && b <= 0 && c <= 0))
                        _buffer[row + px] = _color;
                    a += daDx;
                    b += dbDx;
                    c += dcDx;
                }
                aRow += daDy;
                bRow += dbDy;
                cRow += dcDy;
            }
        }

        private void DrawGlyph(char ch, int x, int y)
        {
            Font.Renderer.DrawChar(_buffer, _bufferWidth, _bufferHeight, _font, ch, x, y, unchecked((int)0xFF000000) | (_color & 0x00FFFFFF), _clipX, _clipY, _clipW, _clipH);
        }

        public void DrawImage(Image img, int x, int y, int anchor)
        {
            DrawRegion(img, 0, 0, img.Width, img.Height, 0, x, y, anchor);
        }

        // MIDP drawRegion with the eight Sprite transforms. The table maps a pixel of the
        // transformed region back to the source region; W/H are the source region's size.
        public void DrawRegion(Image img, int xs, int ys, int w, int h, int transform,
                               int xDest, int yDest, int anchor)
        {
            if (img == null) throw new ArgumentNullException("img");
            if (w < 0 || h < 0) throw new ArgumentException("negative region size");
            if (transform < 0 || transform > 7) throw new ArgumentException("bad transform");

            bool swapped = (transform == 4 || transform == 5 || transform == 6 || transform == 7);
            int dw = swapped ? h : w;
            int dh = swapped ? w : h;
            int left = xDest;
            int top = yDest;
            if ((anchor & HCENTER) != 0) left -= dw / 2;
            else if ((anchor & RIGHT) != 0) left -= dw;
            if ((anchor & VCENTER) != 0) top -= dh / 2;
            else if ((anchor & BOTTOM) != 0) top -= dh;

            if (transform == 0)
            {
                int dstX0 = left + _translateX;
                int dstY0 = top + _translateY;
                int xStart = Math.Max(_clipX, dstX0);
                int yStart = Math.Max(_clipY, dstY0);
                int xEnd = Math.Min(_clipX + _clipW, dstX0 + dw);
                int yEnd = Math.Min(_clipY + _clipH, dstY0 + dh);
                int sxOff = xs - dstX0;
                int syOff = ys - dstY0;
                if (xStart + sxOff < 0) xStart = -sxOff;
                if (yStart + syOff < 0) yStart = -syOff;
                if (xEnd + sxOff > img.Width) xEnd = img.Width - sxOff;
                if (yEnd + syOff > img.Height) yEnd = img.Height - syOff;
                if (xStart >= xEnd || yStart >= yEnd) return;

                int[] srcPixels = img.Pixels;
                int srcStride = img.Width;
                if (img.IsOpaque)
                {
                    int span = xEnd - xStart;
                    for (int py = yStart; py < yEnd; py++)
                    {
                        Array.Copy(srcPixels, (py + syOff) * srcStride + sxOff + xStart,
                                   _buffer, py * _bufferWidth + xStart, span);
                    }
                    return;
                }
                for (int py = yStart; py < yEnd; py++)
                {
                    int srcRow = (py + syOff) * srcStride + sxOff;
                    int dstRow = py * _bufferWidth;
                    for (int px = xStart; px < xEnd; px++)
                    {
                        int src = srcPixels[srcRow + px];
                        int sa = (src >> 24) & 0xFF;
                        if (sa == 0) continue;
                        if (sa == 255)
                        {
                            _buffer[dstRow + px] = unchecked((int)0xFF000000) | (src & 0x00FFFFFF);
                            continue;
                        }
                        Blend(src, dstRow + px);
                    }
                }
                return;
            }

            int[] rotSrc = img.Pixels;
            int rotStride = img.Width;
            int clipRight = _clipX + _clipW;
            int clipBottom = _clipY + _clipH;
            int baseDestX = left + _translateX;
            int baseDestY = top + _translateY;
            int dyStart = Math.Max(0, _clipY - baseDestY);
            int dyEnd = Math.Min(dh, clipBottom - baseDestY);
            int dxStart = Math.Max(0, _clipX - baseDestX);
            int dxEnd = Math.Min(dw, clipRight - baseDestX);
            if (dxStart >= dxEnd || dyStart >= dyEnd) return;

            // Hoist the transform mapping out of the per-pixel loop into linear index steps.
            int sx0, sy0, stepX, stepY;
            switch (transform)
            {
                case 1: sx0 = xs; sy0 = ys + h - 1; stepX = 1; stepY = -rotStride; break; // TRANS_MIRROR_ROT180
                case 2: sx0 = xs + w - 1; sy0 = ys; stepX = -1; stepY = rotStride; break; // TRANS_MIRROR
                case 3: sx0 = xs + w - 1; sy0 = ys + h - 1; stepX = -1; stepY = -rotStride; break; // TRANS_ROT180
                case 4: sx0 = xs; sy0 = ys; stepX = rotStride; stepY = 1; break; // TRANS_MIRROR_ROT270
                case 5: sx0 = xs; sy0 = ys + h - 1; stepX = -rotStride; stepY = 1; break; // TRANS_ROT90
                case 6: sx0 = xs + w - 1; sy0 = ys; stepX = rotStride; stepY = -1; break; // TRANS_ROT270
                default: sx0 = xs + w - 1; sy0 = ys + h - 1; stepX = -rotStride; stepY = -1; break; // TRANS_MIRROR_ROT90 (7)
            }
            int srcRowBase = sy0 * rotStride + sx0 + dyStart * stepY + dxStart * stepX;

            for (int dy = dyStart; dy < dyEnd; dy++)
            {
                int dstRow = (baseDestY + dy) * _bufferWidth + baseDestX;
                int srcIdx = srcRowBase;
                for (int dx = dxStart; dx < dxEnd; dx++)
                {
                    int src = rotSrc[srcIdx];
                    srcIdx += stepX;
                    int sa = (src >> 24) & 0xFF;
                    if (sa == 0) continue;
                    int idx = dstRow + dx;
                    // Rotated/mirrored sprites are almost entirely opaque; handle that
                    // case inline instead of paying a Blend() call for every pixel.
                    if (sa == 255) _buffer[idx] = unchecked((int)0xFF000000) | (src & 0x00FFFFFF);
                    else Blend(src, idx);
                }
                srcRowBase += stepY;
            }
        }

        // Source-over blending; fully transparent pixels are skipped and opaque ones are copied.
        // Uses 32-bit integer math (no 64-bit divisions) to stay fast on 32-bit ARM.
        private void Blend(int src, int index)
        {
            int sa = (src >> 24) & 0xFF;
            if (sa == 0) return;
            int dst = _buffer[index];
            int da = (dst >> 24) & 0xFF;
            if (da == 0 || sa == 255)
            {
                _buffer[index] = unchecked((int)0xFF000000) | (src & 0x00FFFFFF);
                return;
            }
            int inv = 255 - sa;
            // All divisions are exact (/255 and /na), matching the reference per-channel math.
            if (da == 255)
            {
                int r = (((src >> 16) & 0xFF) * sa + ((dst >> 16) & 0xFF) * inv) / 255;
                int g = (((src >> 8) & 0xFF) * sa + ((dst >> 8) & 0xFF) * inv) / 255;
                int b = ((src & 0xFF) * sa + (dst & 0xFF) * inv) / 255;
                _buffer[index] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                return;
            }
            int na = sa + (da * inv) / 255;
            if (na == 0) { _buffer[index] = 0; return; }
            int sr = (src >> 16) & 0xFF, sg = (src >> 8) & 0xFF, sb = src & 0xFF;
            int dr = (dst >> 16) & 0xFF, dg = (dst >> 8) & 0xFF, db = dst & 0xFF;
            int w2 = da * inv; // dst weight, scaled by 255
            int rr = (sr * sa * 255 + dr * w2) / (na * 255);
            int rg = (sg * sa * 255 + dg * w2) / (na * 255);
            int rb = (sb * sa * 255 + db * w2) / (na * 255);
            _buffer[index] = (na << 24) | (rr << 16) | (rg << 8) | rb;
        }

        // ---- Arcs and round rectangles. MIDP conventions: angles are in degrees, counter-clockwise
        // from 3 o'clock, and a positive arc angle sweeps counter-clockwise. Round-rect arc sizes are
        // diameters. Coordinates are relative to the translation, like the other primitives.

        public void DrawArc(int x, int y, int width, int height, int startAngle, int arcAngle)
        {
            if (width < 0 || height < 0 || arcAngle == 0) return;
            StrokeArc(x, y, width, height, startAngle, arcAngle);
        }

        public void FillArc(int x, int y, int width, int height, int startAngle, int arcAngle)
        {
            if (width <= 0 || height <= 0 || arcAngle == 0) return;
            FillEllipseSector(x, y, width, height, startAngle, arcAngle);
        }

        public void DrawRoundRect(int x, int y, int width, int height, int arcWidth, int arcHeight)
        {
            if (width < 0 || height < 0) return;
            int aw = Math.Min(Math.Max(arcWidth, 0), width), ah = Math.Min(Math.Max(arcHeight, 0), height);
            int rx = aw / 2, ry = ah / 2;
            DrawLine(x + rx, y, x + width - rx, y);
            DrawLine(x + rx, y + height, x + width - rx, y + height);
            DrawLine(x, y + ry, x, y + height - ry);
            DrawLine(x + width, y + ry, x + width, y + height - ry);
            StrokeArc(x, y, aw, ah, 90, 90);
            StrokeArc(x + width - aw, y, aw, ah, 0, 90);
            StrokeArc(x + width - aw, y + height - ah, aw, ah, 270, 90);
            StrokeArc(x, y + height - ah, aw, ah, 180, 90);
        }

        public void FillRoundRect(int x, int y, int width, int height, int arcWidth, int arcHeight)
        {
            if (width <= 0 || height <= 0) return;
            int aw = Math.Min(Math.Max(arcWidth, 0), width), ah = Math.Min(Math.Max(arcHeight, 0), height);
            int rx = aw / 2, ry = ah / 2;
            FillRect(x + rx, y, width - 2 * rx, height);
            FillRect(x, y + ry, width, height - 2 * ry);
            FillEllipseSector(x, y, aw, ah, 90, 90);
            FillEllipseSector(x + width - aw, y, aw, ah, 0, 90);
            FillEllipseSector(x + width - aw, y + height - ah, aw, ah, 270, 90);
            FillEllipseSector(x, y + height - ah, aw, ah, 180, 90);
        }

        // True when an angle (degrees, counter-clockwise) lies in the sweep from startDeg.
        private static bool InSweep(double thetaDeg, int startDeg, int arcDeg)
        {
            int span = Math.Abs(arcDeg);
            if (span >= 360) return true;
            double rel = arcDeg >= 0 ? thetaDeg - startDeg : startDeg - thetaDeg;
            rel %= 360.0;
            if (rel < 0) rel += 360.0;
            return rel <= span;
        }

        // Fills the pixels whose centers lie inside an ellipse sector, then clips to the clip rect.
        private void FillEllipseSector(int x, int y, int width, int height, int startDeg, int arcDeg)
        {
            double rx = width / 2.0, ry = height / 2.0;
            double cx = x + rx + _translateX, cy = y + ry + _translateY;
            int x0 = Math.Max(_clipX, (int)Math.Floor(cx - rx));
            int x1 = Math.Min(_clipX + _clipW - 1, (int)Math.Ceiling(cx + rx));
            int y0 = Math.Max(_clipY, (int)Math.Floor(cy - ry));
            int y1 = Math.Min(_clipY + _clipH - 1, (int)Math.Ceiling(cy + ry));
            for (int py = y0; py <= y1; py++)
            {
                double dy = (cy - (py + 0.5)) / ry; // y grows downward on screen, so flip it
                for (int px = x0; px <= x1; px++)
                {
                    double dx = (px + 0.5 - cx) / rx;
                    if (dx * dx + dy * dy > 1.0) continue;
                    if (!InSweep(Math.Atan2(dy, dx) * 180.0 / Math.PI, startDeg, arcDeg)) continue;
                    _buffer[py * _bufferWidth + px] = _color;
                }
            }
        }

        // Outline of an elliptical arc, drawn by sampling the sweep finely enough for no gaps.
        private void StrokeArc(int x, int y, int width, int height, int startDeg, int arcDeg)
        {
            double rx = width / 2.0, ry = height / 2.0;
            double cx = x + rx + _translateX, cy = y + ry + _translateY;
            double span = Math.Min(Math.Abs(arcDeg), 360);
            double sign = arcDeg >= 0 ? 1.0 : -1.0;
            double circumference = 2 * Math.PI * Math.Max(rx, ry);
            int steps = Math.Max(1, (int)Math.Ceiling(circumference * span / 360.0 * 2));
            for (int i = 0; i <= steps; i++)
            {
                if (_strokeStyle != SOLID && i % 2 != 0) continue;
                double rad = (startDeg + sign * span * i / steps) * Math.PI / 180.0;
                int px = (int)Math.Floor(cx + rx * Math.Cos(rad));
                int py = (int)Math.Floor(cy - ry * Math.Sin(rad));
                Plot(px, py);
            }
        }

        public void DrawTriangleArgb(int x1, int y1, int x2, int y2, int x3, int y3, int argbColor)
        {
            int prev = _color;
            _color = argbColor;
            DrawLine(x1, y1, x2, y2);
            DrawLine(x2, y2, x3, y3);
            DrawLine(x3, y3, x1, y1);
            _color = prev;
        }

        public void FillTriangleArgb(int x1, int y1, int x2, int y2, int x3, int y3, int argbColor)
        {
            int prev = _color;
            _color = argbColor;
            FillTriangle(x1, y1, x2, y2, x3, y3);
            _color = prev;
        }

        public void DrawPolygonArgb(int[] xPoints, int xOffset, int[] yPoints, int yOffset, int nPoints, int argbColor)
        {
            if (xPoints == null || yPoints == null || nPoints <= 0) return;
            int prev = _color;
            _color = argbColor;
            if (nPoints == 1)
            {
                Plot(xPoints[xOffset] + _translateX, yPoints[yOffset] + _translateY);
            }
            else
            {
                for (int i = 0; i < nPoints; i++)
                {
                    int j = (i + 1) % nPoints;
                    DrawLine(xPoints[xOffset + i], yPoints[yOffset + i], xPoints[xOffset + j], yPoints[yOffset + j]);
                }
            }
            _color = prev;
        }

        public void FillPolygonArgb(int[] xPoints, int xOffset, int[] yPoints, int yOffset, int nPoints, int argbColor)
        {
            if (xPoints == null || yPoints == null || nPoints < 3) return;
            int a = (int)((uint)argbColor >> 24);
            if (a == 0) return;
            int minY = int.MaxValue, maxY = int.MinValue;
            for (int i = 0; i < nPoints; i++)
            {
                int py = yPoints[yOffset + i] + _translateY;
                if (py < minY) minY = py;
                if (py > maxY) maxY = py;
            }
            int y0 = Math.Max(_clipY, minY);
            int y1 = Math.Min(_clipY + _clipH - 1, maxY);
            if (y0 > y1) return;
            int[] nodes = new int[nPoints];
            for (int py = y0; py <= y1; py++)
            {
                int count = 0;
                int j = nPoints - 1;
                for (int i = 0; i < nPoints; i++)
                {
                    int yi = yPoints[yOffset + i] + _translateY;
                    int yj = yPoints[yOffset + j] + _translateY;
                    if ((yi < py && yj >= py) || (yj < py && yi >= py))
                    {
                        int xi = xPoints[xOffset + i] + _translateX;
                        int xj = xPoints[xOffset + j] + _translateX;
                        nodes[count++] = xi + (py - yi) * (xj - xi) / (yj - yi);
                    }
                    j = i;
                }
                Array.Sort(nodes, 0, count);
                int row = py * _bufferWidth;
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int x0 = Math.Max(_clipX, nodes[i]);
                    int x1 = Math.Min(_clipX + _clipW, nodes[i + 1] + 1);
                    BlendSpan(row, x0, x1, argbColor);
                }
            }
        }
    }
}
