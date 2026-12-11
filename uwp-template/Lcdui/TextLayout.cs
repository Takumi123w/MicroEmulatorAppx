// Word wrap for text drawn with a Font. Breaks at spaces when a line is too wide, and splits long
// words by character when there is no space to break at.
using System;

namespace MicroEmu.Lcdui
{
    internal static class TextLayout
    {
        public static System.Collections.Generic.List<string> Wrap(string text, Font font, int width)
        {
            if (font == null) throw new ArgumentNullException("font");
            var lines = new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(text)) return lines;
            foreach (string paragraph in text.Replace("\r", "").Split('\n'))
            {
                if (paragraph.Length == 0) { lines.Add(""); continue; }
                int start = 0, lastSpace = -1, w = 0;
                for (int i = 0; i < paragraph.Length; i++)
                {
                    char c = paragraph[i];
                    int cw = font.CharWidth(c);
                    if (w + cw > width && i > start)
                    {
                        int cut = lastSpace > start ? lastSpace : i;
                        lines.Add(paragraph.Substring(start, cut - start).TrimEnd());
                        start = cut == lastSpace ? cut + 1 : cut;
                        lastSpace = -1;
                        w = 0;
                        i = start - 1; // rescan the rest of the line from its new start
                        continue;
                    }
                    if (c == ' ') lastSpace = i;
                    w += cw;
                }
                lines.Add(paragraph.Substring(start));
            }
            return lines;
        }
    }
}
