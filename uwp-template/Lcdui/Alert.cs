// Port of javax.microedition.lcdui.Alert: a message shown for a while, then the next screen.
// The display moves on after the timeout (see Display.Tick). A FOREVER alert stays until FIRE is
// pressed, and then the next screen is shown.
using System;

namespace MicroEmu.Lcdui
{
    public class Alert : Displayable
    {
        public const int FOREVER = -2;
        public const int DEFAULT_TIMEOUT = 3000;

        public const int ALARM = 1;
        public const int CONFIRMATION = 2;
        public const int ERROR = 3;
        public const int INFO = 4;
        public const int WARNING = 5;

        private string _text = "";
        private int _type = INFO;
        private int _timeout = DEFAULT_TIMEOUT;
        private long _elapsed;
        private Image _image;

        internal Displayable Next;

        public Alert(string title) : base(title) { }

        public Image GetImage() { return _image; }

        public void SetImage(Image img)
        {
            _image = img;
            Repaint();
        }

        public string GetString() { return _text; }

        public void SetString(string text)
        {
            _text = text ?? "";
            Repaint();
        }

        public new int GetType() { return _type; }

        public void SetType(int type)
        {
            if (type < ALARM || type > WARNING) throw new ArgumentException("bad alert type");
            _type = type;
            Repaint();
        }

        public int GetTimeout() { return _timeout; }

        public void SetTimeout(int timeout)
        {
            if (timeout != FOREVER && timeout <= 0) throw new ArgumentException("timeout must be positive or FOREVER");
            _timeout = timeout;
        }

        public int GetDefaultTimeout() { return DEFAULT_TIMEOUT; }

        internal void ResetTimer() { _elapsed = 0; }

        // Adds elapsed time and reports whether the timeout has passed.
        internal bool Advance(long ms)
        {
            if (_timeout == FOREVER) return false;
            _elapsed += ms;
            return _elapsed >= _timeout;
        }

        internal override void HandleKey(int keyCode)
        {
            if (_timeout != FOREVER || Next == null) return;
            if (GameAction.FromKeyCode(keyCode) != GameAction.FIRE) return;
            if (CurrentDisplay != null) CurrentDisplay.SetCurrent(Next);
        }

        protected internal override void Paint(Graphics g)
        {
            PaintTicker(g);
            Font body = Font.DefaultFont;
            Font heading = Item.LabelFont;
            int top = ContentTop + 6;
            g.SetColor(unchecked((int)0xFF000000));
            g.DrawRect(2, ContentTop + 2, Width - 5, Height - ContentTop - 4);
            g.SetFont(heading);
            g.DrawString(Title ?? "", 6, top, Graphics.LEFT | Graphics.TOP);
            int y = top + heading.Height + 4;
            g.SetFont(body);
            foreach (string line in TextLayout.Wrap(_text, body, Width - 12))
            {
                g.DrawString(line, 6, y, Graphics.LEFT | Graphics.TOP);
                y += body.Height;
            }
        }
    }
}
