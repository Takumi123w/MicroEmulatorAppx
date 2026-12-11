// An item with an image beside a line of text: the element shape used by ChoiceGroup rows.
using System;

namespace MicroEmu.Lcdui
{
    internal class ImageStringItem : Item
    {
        private readonly Image _image;
        private readonly string _text;

        internal ImageStringItem(string text, Image image) : base(null)
        {
            _text = text ?? "";
            _image = image;
        }

        internal int ImageWidth { get { return _image != null ? _image.Width + 4 : 0; } }

        internal override int BodyHeight(int width)
        {
            return Math.Max(Font.DefaultFont.Height, _image != null ? _image.Height : 0);
        }

        internal override void PaintBody(Graphics g, int y, int width, bool focused)
        {
            int x = 0;
            if (_image != null)
            {
                g.DrawImage(_image, 0, y, Graphics.LEFT | Graphics.TOP);
                x = ImageWidth;
            }
            g.SetFont(Font.DefaultFont);
            g.SetColor(unchecked((int)(focused ? 0xFF000000 : 0xFF000000)));
            g.DrawString(FitLabel(_text, Font.DefaultFont, width - x), x, y, Graphics.LEFT | Graphics.TOP);
        }
    }
}
