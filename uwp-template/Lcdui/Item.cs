// Port of javax.microedition.lcdui.Item (the base of Form contents) and StringItem.
// A Form lays items out top to bottom. Each item has an optional bold label, then its body.
using System;

namespace MicroEmu.Lcdui
{
    public abstract class Item
    {
        private const int Spacing = 4; // gap below each item, in pixels

        private string _label;
        internal Form Owner;

        protected Item(string label)
        {
            _label = label;
        }

        public string GetLabel() { return _label; }

        public void SetLabel(string label)
        {
            _label = label;
            Changed();
        }

        internal static Font LabelFont
        {
            get { return Font.GetFont(Font.FACE_SYSTEM, Font.STYLE_BOLD, Font.SIZE_SMALL); }
        }

        internal void Changed()
        {
            if (Owner != null) Owner.Repaint();
        }

        // Height of the whole item (label plus body) when it is laid out at the given width.
        internal int MeasureHeight(int width)
        {
            int h = string.IsNullOrEmpty(_label) ? 0 : LabelFont.Height;
            return h + BodyHeight(width) + Spacing;
        }

        // Draws the item at y and returns the height it used, including the spacing below.
        internal int PaintAt(Graphics g, int y, int width)
        {
            int h = 0;
            if (!string.IsNullOrEmpty(_label))
            {
                g.SetFont(LabelFont);
                g.SetColor(unchecked((int)0xFF000000));
                g.DrawString(_label, 0, y, Graphics.LEFT | Graphics.TOP);
                h += LabelFont.Height;
            }
            PaintBody(g, y + h, width);
            return MeasureHeight(width);
        }

        internal abstract int BodyHeight(int width);
        internal abstract void PaintBody(Graphics g, int y, int width);
    }

    public class StringItem : Item
    {
        private string _text;

        public StringItem(string label, string text) : base(label)
        {
            _text = text ?? "";
        }

        public string GetText() { return _text; }

        public void SetText(string text)
        {
            _text = text ?? "";
            Changed();
        }

        internal override int BodyHeight(int width)
        {
            return TextLayout.Wrap(_text, Font.DefaultFont, width).Count * Font.DefaultFont.Height;
        }

        internal override void PaintBody(Graphics g, int y, int width)
        {
            Font font = Font.DefaultFont;
            g.SetFont(font);
            g.SetColor(unchecked((int)0xFF000000));
            foreach (string line in TextLayout.Wrap(_text, font, width))
            {
                g.DrawString(line, 0, y, Graphics.LEFT | Graphics.TOP);
                y += font.Height;
            }
        }
    }
}
