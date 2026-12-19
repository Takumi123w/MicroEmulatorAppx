// Integer opcodes for the host methods reached most often from bytecode.
//
// Javax/Libraries used to dispatch with `switch (name + desc)`: that builds a new
// string on *every* Graphics call (fillRect, drawRegion, setColor, ...) and then
// does a string hash + comparisons. In a sprite-heavy game this happens hundreds
// of thousands of times a second. Here the pair is resolved once per call site
// (constant-pool strings are the same object every time) to a small int, and the
// bridge switches on that instead. The family separates hosts that share a
// signature (e.g. Image.getWidth and Canvas.getWidth are both "getWidth()I").
using System.Collections.Generic;

namespace MicroEmu.Interp
{
    internal enum HostOp
    {
        Unknown = 0,

        // javax.microedition.lcdui.Graphics
        G_SetColor_I, G_SetColor_III, G_SetGrayScale, G_GetColor, G_GetDisplayColor,
        G_GetRed, G_GetGreen, G_GetBlue, G_GetGrayScale, G_SetStrokeStyle, G_GetStrokeStyle,
        G_FillRect, G_DrawRect, G_DrawLine, G_DrawRoundRect, G_FillRoundRect, G_DrawArc,
        G_FillArc, G_FillTriangle, G_DrawString, G_DrawSubstring, G_DrawChar, G_DrawChars,
        G_Translate, G_GetTranslateX, G_GetTranslateY, G_SetClip, G_ClipRect,
        G_GetClipX, G_GetClipY, G_GetClipWidth, G_GetClipHeight, G_GetFont, G_SetFont,
        G_DrawImage, G_DrawRegion, G_DrawRGB,

        // javax.microedition.lcdui.Image
        Img_GetWidth, Img_GetHeight, Img_IsMutable, Img_GetGraphics, Img_GetRGB,

        // javax.microedition.lcdui.Font
        F_GetHeight, F_GetBaseline, F_CharWidth, F_CharsWidth, F_StringWidth, F_SubstringWidth,
    }

    internal static class HostSig
    {
        public const int Graphics = 0;
        public const int Image = 1;
        public const int Font = 2;

        private static readonly Dictionary<string, int>[] Maps = new Dictionary<string, int>[3];

        // Per-thread direct-mapped memo per family (256 slots). Graphics calls alternate between
        // many signatures, so the old single-entry memo missed on almost every call.
        private sealed class MemoEntry
        {
            public readonly string Name, Desc; public readonly int Op;
            public MemoEntry(string n, string d, int op) { Name = n; Desc = d; Op = op; }
        }
        [System.ThreadStatic] private static MemoEntry[][] _memo;
        // Per-thread one-entry memo per family. Constant-pool strings are interned per class,
        // so a given call site keeps passing the very same string objects; [ThreadStatic]
        // avoids both cross-core cache-line bouncing and torn (name, desc, op) reads.

        public static int Resolve(int family, string name, string desc)
        {
            if (name == null || desc == null || family < 0 || family >= Maps.Length)
                return (int)HostOp.Unknown;
            var memo = _memo;
            if (memo == null)
            {
                _memo = memo = new MemoEntry[3][];
                for (int f = 0; f < 3; f++) memo[f] = new MemoEntry[256];
            }
            var slots = memo[family];
            int idx = (System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(name) * 31
                       + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(desc)) & 255;
            var e = slots[idx];
            if (e != null && ReferenceEquals(e.Name, name) && ReferenceEquals(e.Desc, desc))
                return e.Op;
            string key = name + "\0" + desc;
            int op;
            if (!Maps[family].TryGetValue(key, out op)) op = (int)HostOp.Unknown;
            slots[idx] = new MemoEntry(name, desc, op);
            return op;
        }

        static HostSig()
        {
            var g = new Dictionary<string, int>(48);
            Add(g, HostOp.G_SetColor_I, "setColor", "(I)V");
            Add(g, HostOp.G_SetColor_III, "setColor", "(III)V");
            Add(g, HostOp.G_SetGrayScale, "setGrayScale", "(I)V");
            Add(g, HostOp.G_GetColor, "getColor", "()I");
            Add(g, HostOp.G_GetDisplayColor, "getDisplayColor", "(I)I");
            Add(g, HostOp.G_GetRed, "getRedComponent", "()I");
            Add(g, HostOp.G_GetGreen, "getGreenComponent", "()I");
            Add(g, HostOp.G_GetBlue, "getBlueComponent", "()I");
            Add(g, HostOp.G_GetGrayScale, "getGrayScale", "()I");
            Add(g, HostOp.G_SetStrokeStyle, "setStrokeStyle", "(I)V");
            Add(g, HostOp.G_GetStrokeStyle, "getStrokeStyle", "()I");
            Add(g, HostOp.G_FillRect, "fillRect", "(IIII)V");
            Add(g, HostOp.G_DrawRect, "drawRect", "(IIII)V");
            Add(g, HostOp.G_DrawLine, "drawLine", "(IIII)V");
            Add(g, HostOp.G_DrawRoundRect, "drawRoundRect", "(IIIIII)V");
            Add(g, HostOp.G_FillRoundRect, "fillRoundRect", "(IIIIII)V");
            Add(g, HostOp.G_DrawArc, "drawArc", "(IIIIII)V");
            Add(g, HostOp.G_FillArc, "fillArc", "(IIIIII)V");
            Add(g, HostOp.G_FillTriangle, "fillTriangle", "(IIIIII)V");
            Add(g, HostOp.G_DrawString, "drawString", "(Ljava/lang/String;III)V");
            Add(g, HostOp.G_DrawSubstring, "drawSubstring", "(Ljava/lang/String;IIIII)V");
            Add(g, HostOp.G_DrawChar, "drawChar", "(CIII)V");
            Add(g, HostOp.G_DrawChars, "drawChars", "([CIIIII)V");
            Add(g, HostOp.G_Translate, "translate", "(II)V");
            Add(g, HostOp.G_GetTranslateX, "getTranslateX", "()I");
            Add(g, HostOp.G_GetTranslateY, "getTranslateY", "()I");
            Add(g, HostOp.G_SetClip, "setClip", "(IIII)V");
            Add(g, HostOp.G_ClipRect, "clipRect", "(IIII)V");
            Add(g, HostOp.G_GetClipX, "getClipX", "()I");
            Add(g, HostOp.G_GetClipY, "getClipY", "()I");
            Add(g, HostOp.G_GetClipWidth, "getClipWidth", "()I");
            Add(g, HostOp.G_GetClipHeight, "getClipHeight", "()I");
            Add(g, HostOp.G_GetFont, "getFont", "()Ljavax/microedition/lcdui/Font;");
            Add(g, HostOp.G_SetFont, "setFont", "(Ljavax/microedition/lcdui/Font;)V");
            Add(g, HostOp.G_DrawImage, "drawImage", "(Ljavax/microedition/lcdui/Image;III)V");
            Add(g, HostOp.G_DrawRegion, "drawRegion", "(Ljavax/microedition/lcdui/Image;IIIIIIII)V");
            Add(g, HostOp.G_DrawRGB, "drawRGB", "([IIIIIIIZ)V");

            var im = new Dictionary<string, int>(8);
            Add(im, HostOp.Img_GetWidth, "getWidth", "()I");
            Add(im, HostOp.Img_GetHeight, "getHeight", "()I");
            Add(im, HostOp.Img_IsMutable, "isMutable", "()Z");
            Add(im, HostOp.Img_GetGraphics, "getGraphics", "()Ljavax/microedition/lcdui/Graphics;");
            Add(im, HostOp.Img_GetRGB, "getRGB", "([IIIIIII)V");

            var f = new Dictionary<string, int>(8);
            Add(f, HostOp.F_GetHeight, "getHeight", "()I");
            Add(f, HostOp.F_GetBaseline, "getBaselinePosition", "()I");
            Add(f, HostOp.F_CharWidth, "charWidth", "(C)I");
            Add(f, HostOp.F_CharsWidth, "charsWidth", "([CII)I");
            Add(f, HostOp.F_StringWidth, "stringWidth", "(Ljava/lang/String;)I");
            Add(f, HostOp.F_SubstringWidth, "substringWidth", "(Ljava/lang/String;II)I");

            Maps[Graphics] = g;
            Maps[Image] = im;
            Maps[Font] = f;
        }

        private static void Add(Dictionary<string, int> m, HostOp op, string name, string desc)
        {
            m[name + "\0" + desc] = (int)op;
        }
    }
}
