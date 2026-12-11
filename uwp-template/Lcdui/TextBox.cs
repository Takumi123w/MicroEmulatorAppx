// Port of javax.microedition.lcdui.TextBox: a text entry screen with a size limit and input
// constraints. Keypad digits, * and # are typed at the end of the text. There is no caret,
// multi-tap or cursor movement yet.
using System;

namespace MicroEmu.Lcdui
{
    public class TextBox : Displayable
    {
        public const int ANY = 0x0000;
        public const int EMAILADDR = 0x0001;
        public const int NUMERIC = 0x0002;
        public const int PHONENUMBER = 0x0003;
        public const int URL = 0x0004;
        public const int DECIMAL = 0x0005;
        public const int PASSWORD = 0x10000;
        public const int CONSTRAINT_MASK = 0xFFFF;

        private string _text = "";
        private int _maxSize;
        private int _constraints;

        public TextBox(string title, string text, int maxSize, int constraints) : base(title)
        {
            if (maxSize <= 0) throw new ArgumentException("maxSize must be positive");
            CheckConstraints(constraints);
            _maxSize = maxSize;
            _constraints = constraints;
            SetString(text ?? "");
        }

        public int Size() { return _text.Length; }

        public string GetString() { return _text; }

        public void SetString(string text)
        {
            if (text == null) text = "";
            if (text.Length > _maxSize) throw new ArgumentException("text is longer than the maximum size");
            ValidateChars(text);
            _text = text;
            Repaint();
        }

        public int Insert(string text, int offset)
        {
            InsertVoid(text, offset);
            return _text.Length;
        }

        internal void InsertVoid(string text, int offset)
        {
            if (text == null) throw new ArgumentNullException("text");
            if (offset < 0 || offset > _text.Length) throw new ArgumentOutOfRangeException("offset");
            if (_text.Length + text.Length > _maxSize) throw new ArgumentException("text would exceed the maximum size");
            ValidateChars(text);
            _text = _text.Insert(offset, text);
            Repaint();
        }

        public void Delete(int offset, int length)
        {
            if (offset < 0 || length < 0 || offset + length > _text.Length)
                throw new ArgumentOutOfRangeException("offset");
            _text = _text.Remove(offset, length);
            Repaint();
        }

        public int GetMaxSize() { return _maxSize; }

        // Shortens the text when the new limit is smaller than the current text, as MIDP does.
        public void SetMaxSize(int maxSize)
        {
            if (maxSize <= 0) throw new ArgumentException("maxSize must be positive");
            _maxSize = maxSize;
            if (_text.Length > maxSize) _text = _text.Substring(0, maxSize);
            Repaint();
        }

        public int GetConstraints() { return _constraints; }

        public void SetConstraints(int constraints)
        {
            CheckConstraints(constraints);
            int mode = constraints & CONSTRAINT_MASK;
            foreach (char c in _text)
                if (!Allowed(mode, c)) throw new ArgumentException("current text does not fit the new constraints");
            _constraints = constraints;
            Repaint();
        }

        private static void CheckConstraints(int constraints)
        {
            int mode = constraints & CONSTRAINT_MASK;
            if (mode > DECIMAL) throw new ArgumentException("bad constraints");
        }

        private void ValidateChars(string text)
        {
            int mode = _constraints & CONSTRAINT_MASK;
            foreach (char c in text)
                if (!Allowed(mode, c)) throw new ArgumentException("character not allowed: " + c);
        }

        private static bool Allowed(int mode, char c)
        {
            bool digit = c >= '0' && c <= '9';
            switch (mode)
            {
                case NUMERIC: return digit;
                case DECIMAL: return digit || c == '.' || c == '-';
                case PHONENUMBER: return digit || c == '+' || c == '*' || c == '#';
                default: return true;
            }
        }

        internal override void HandleKey(int keyCode)
        {
            char c;
            if (keyCode >= GameAction.KEY_NUM0 && keyCode <= GameAction.KEY_NUM9) c = (char)keyCode;
            else if (keyCode == GameAction.KEY_STAR) c = '*';
            else if (keyCode == GameAction.KEY_POUND) c = '#';
            else return;
            if (_text.Length >= _maxSize) return;
            if (!Allowed(_constraints & CONSTRAINT_MASK, c)) return;
            _text += c;
            Repaint();
        }

        protected internal override void Paint(Graphics g)
        {
            PaintTicker(g);
            Font font = Font.DefaultFont;
            g.SetFont(font);
            bool password = (_constraints & PASSWORD) != 0;
            string shown = password ? new string('*', _text.Length) : _text;
            var lines = TextLayout.Wrap(shown, font, Width - 8);
            int textHeight = Math.Max(1, lines.Count) * font.Height;
            int top = ContentTop + 4;
            g.SetColor(unchecked((int)0xFF000000));
            g.DrawRect(2, ContentTop + 2, Width - 5, textHeight + 4);
            int y = top;
            foreach (string line in lines)
            {
                g.DrawString(line, 4, y, Graphics.LEFT | Graphics.TOP);
                y += font.Height;
            }
        }
    }
}
