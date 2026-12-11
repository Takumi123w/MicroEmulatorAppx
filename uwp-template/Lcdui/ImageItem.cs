// Port of javax.microedition.lcdui.ImageItem: an image in a Form, or its alt text when the image is
// missing.
using System;

namespace MicroEmu.Lcdui
{
    public class ImageItem : Item
    {
        public const int PLAIN = StringItem.PLAIN;
        public const int HYPERLINK = StringItem.HYPERLINK;
        public const int BUTTON = StringItem.BUTTON;
        public const int LAYOUT_DEFAULT = Item.LAYOUT_DEFAULT;
        public const int LAYOUT_LEFT = Item.LAYOUT_LEFT;
        public const int LAYOUT_RIGHT = Item.LAYOUT_RIGHT;
        public const int LAYOUT_CENTER = Item.LAYOUT_CENTER;
        public const int LAYOUT_NEWLINE_BEFORE = Item.LAYOUT_NEWLINE_BEFORE;
        public const int LAYOUT_NEWLINE_AFTER = Item.LAYOUT_NEWLINE_AFTER;

        private Image _image;
        private string _altText;
        private readonly int _appearance;

        public ImageItem(string label, Image img, int layout, string altText) : this(label, img, layout, altText, PLAIN) { }

        public ImageItem(string label, Image img, int layout, string altText, int appearanceMode) : base(label)
        {
            if (img == null && altText == null) throw new ArgumentNullException("img");
            _image = img;
            _altText = altText;
            _appearance = appearanceMode;
            SetLayout(layout);
        }

        public string GetAltText() { return _altText; }

        public void SetAltText(string text)
        {
            _altText = text;
            Changed();
        }

        public int GetAppearanceMode() { return _appearance; }

        public Image GetImage() { return _image; }

        public void SetImage(Image img)
        {
            if (img == null && _altText == null) throw new ArgumentNullException("img");
            _image = img;
            Changed();
        }

        internal override int BodyHeight(int width)
        {
            if (_image != null) return _image.Height;
            return string.IsNullOrEmpty(_altText) ? 0 : Font.DefaultFont.Height;
        }

        internal override void PaintBody(Graphics g, int y, int width, bool focused)
        {
            if (_image != null)
            {
                g.DrawImage(_image, AlignX(width, _image.Width), y, Graphics.LEFT | Graphics.TOP);
                return;
            }
            if (string.IsNullOrEmpty(_altText)) return;
            g.SetFont(Font.DefaultFont);
            g.SetColor(unchecked((int)0xFF000000));
            g.DrawString(FitLabel(_altText, Font.DefaultFont, width), AlignX(width, Font.DefaultFont.StringWidth(_altText)),
                         y, Graphics.LEFT | Graphics.TOP);
        }
    }
}
