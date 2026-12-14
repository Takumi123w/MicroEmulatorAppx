// Port of javax.microedition.lcdui.Font: style/size/face and MIDP metrics.
// Metrics come from an IFontRenderer, so the host can supply real glyph metrics later.
using System;
using System.Collections.Generic;

namespace MicroEmu.Lcdui
{
    public interface IFontRenderer
    {
        int GetHeight(Font font);
        int GetBaseline(Font font);
        int CharWidth(Font font, char ch);
        // Draws one character with its top-left at (x, y) in device pixels, into an ARGB buffer.
        void DrawChar(int[] buffer, int bufferWidth, int bufferHeight, Font font, char ch, int x, int y, int argb, int clipX, int clipY, int clipW, int clipH);
    }

    // Fallback renderer: fixed cells sized from the font metrics. Text layout is correct but
    // glyphs are drawn as solid blocks until a real glyph renderer is supplied.
    public class BlockFontRenderer : IFontRenderer
    {
        public int GetHeight(Font font)
        {
            switch (font.Size)
            {
                case Font.SIZE_SMALL: return 12;
                case Font.SIZE_LARGE: return 20;
                default: return 16;
            }
        }

        public int GetBaseline(Font font)
        {
            return (GetHeight(font) * 4) / 5;
        }

        public int CharWidth(Font font, char ch)
        {
            int h = GetHeight(font);
            int w = font.Face == Font.FACE_MONOSPACE ? (h * 3) / 5 : (h * 1) / 2;
            if (font.IsBold) w += 1;
            if (ch == '\t') return w * 4;
            return w;
        }

        public void DrawChar(int[] buffer, int bufferWidth, int bufferHeight, Font font, char ch, int x, int y, int argb, int clipX, int clipY, int clipW, int clipH)
        {
            int w = CharWidth(font, ch) - 1;
            int h = GetHeight(font) - 2;
            if (ch == ' ' || ch == '\t') return;
            int x0 = Math.Max(clipX, x), y0 = Math.Max(clipY, y);
            int x1 = Math.Min(clipX + clipW, x + w), y1 = Math.Min(clipY + clipH, y + h);
            for (int py = y0; py < y1; py++)
            {
                for (int px = x0; px < x1; px++)
                {
                    buffer[py * bufferWidth + px] = argb;
                }
            }
        }
    }

    public sealed class Font
    {
        public const int STYLE_PLAIN = 0;
        public const int STYLE_BOLD = 1;
        public const int STYLE_ITALIC = 2;
        public const int STYLE_UNDERLINED = 4;
        public const int SIZE_SMALL = 8;
        public const int SIZE_MEDIUM = 0;
        public const int SIZE_LARGE = 16;
        public const int FACE_SYSTEM = 0;
        public const int FACE_MONOSPACE = 32;
        public const int FACE_PROPORTIONAL = 64;
        public const int FONT_STATIC_TEXT = 0;
        public const int FONT_INPUT_TEXT = 1;

        public static IFontRenderer Renderer = new GlyphFontRenderer();

        private static readonly Font DefaultFontInstance = new Font(FACE_SYSTEM, STYLE_PLAIN, SIZE_MEDIUM);
        private static readonly Font[] FontsBySpecifier = { DefaultFontInstance, DefaultFontInstance };
        private static readonly Dictionary<int, Font> Cache = new Dictionary<int, Font>();

        public int Face { get; private set; }
        public int Style { get; private set; }
        public int Size { get; private set; }

        private int _height = -1;
        private int _baseline = -1;

        private Font(int face, int style, int size)
        {
            if (face != FACE_SYSTEM && face != FACE_MONOSPACE && face != FACE_PROPORTIONAL)
                throw new ArgumentException("bad face");
            if (size != SIZE_SMALL && size != SIZE_MEDIUM && size != SIZE_LARGE)
                throw new ArgumentException("bad size");
            Face = face;
            Style = style;
            Size = size;
        }

        public static Font DefaultFont { get { return DefaultFontInstance; } }

        public static Font GetFont(int specifier)
        {
            if (specifier != FONT_INPUT_TEXT && specifier != FONT_STATIC_TEXT)
                throw new ArgumentException("Bad specifier");
            return FontsBySpecifier[specifier];
        }

        public static Font GetFont(int face, int style, int size)
        {
            int key = style + size + face;
            Font result;
            if (!Cache.TryGetValue(key, out result))
            {
                result = new Font(face, style, size);
                Cache[key] = result;
            }
            return result;
        }

        public bool IsPlain { get { return Style == STYLE_PLAIN; } }
        public bool IsBold { get { return (Style & STYLE_BOLD) != 0; } }
        public bool IsItalic { get { return (Style & STYLE_ITALIC) != 0; } }
        public bool IsUnderlined { get { return (Style & STYLE_UNDERLINED) != 0; } }

        public int Height
        {
            get
            {
                if (_height == -1) _height = Renderer.GetHeight(this);
                return _height;
            }
        }

        public int BaselinePosition
        {
            get
            {
                if (_baseline == -1) _baseline = Renderer.GetBaseline(this);
                return _baseline;
            }
        }

        public int CharWidth(char ch) { return Renderer.CharWidth(this, ch); }

        public int CharsWidth(char[] ch, int offset, int length)
        {
            int total = 0;
            for (int i = 0; i < length; i++) total += CharWidth(ch[offset + i]);
            return total;
        }

        public int StringWidth(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            return SubstringWidth(str, 0, str.Length);
        }

        public int SubstringWidth(string str, int offset, int len)
        {
            int total = 0;
            for (int i = 0; i < len; i++) total += CharWidth(str[offset + i]);
            return total;
        }
    }
}
