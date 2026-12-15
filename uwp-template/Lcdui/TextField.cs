// Port of javax.microedition.lcdui.TextField: a single-line text field inside a Form. Entry uses the
// shared TextEditor (constraints, caret, multi-tap). LEFT and RIGHT move the caret while focused.
using System;

namespace MicroEmu.Lcdui
{
    public class TextField : Item
    {
        public const int ANY = TextEditor.ANY;
        public const int EMAILADDR = TextEditor.EMAILADDR;
        public const int NUMERIC = TextEditor.NUMERIC;
        public const int PHONENUMBER = TextEditor.PHONENUMBER;
        public const int URL = TextEditor.URL;
        public const int DECIMAL = TextEditor.DECIMAL;
        public const int PASSWORD = TextEditor.PASSWORD;
        public const int UNEDITABLE = TextEditor.UNEDITABLE;
        public const int SENSITIVE = TextEditor.SENSITIVE;
        public const int NON_PREDICTIVE = TextEditor.NON_PREDICTIVE;
        public const int INITIAL_CAPS_WORD = TextEditor.INITIAL_CAPS_WORD;
        public const int INITIAL_CAPS_SENTENCE = TextEditor.INITIAL_CAPS_SENTENCE;
        public const int CONSTRAINT_MASK = TextEditor.CONSTRAINT_MASK;

        private const int Padding = 3;

        private readonly TextEditor _editor;
        private bool _focused;

        public TextField(string label, string text, int maxSize, int constraints) : base(label)
        {
            _editor = new TextEditor(text, maxSize, constraints);
        }

        public string GetString() { return _editor.Text; }

        public void SetString(string text)
        {
            _editor.SetText(text);
            Changed();
        }

        public int GetChars(char[] data)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (data.Length < _editor.Text.Length) throw new ArgumentException("array too short");
            _editor.Text.CopyTo(0, data, 0, _editor.Text.Length);
            return _editor.Text.Length;
        }

        public void SetChars(char[] data, int offset, int length)
        {
            if (data == null) throw new ArgumentNullException("data");
            SetString(new string(data, offset, length));
        }

        public void Insert(string src, int position)
        {
            _editor.Insert(src, position);
            Changed();
        }

        public void Insert(char[] data, int offset, int length, int position)
        {
            if (data == null) throw new ArgumentNullException("data");
            Insert(new string(data, offset, length), position);
        }

        public void Delete(int offset, int length)
        {
            _editor.Delete(offset, length);
            Changed();
        }

        public int GetMaxSize() { return _editor.MaxSize; }

        public int SetMaxSize(int maxSize)
        {
            _editor.SetMaxSize(maxSize);
            Changed();
            return _editor.MaxSize;
        }

        public int Size() { return _editor.Text.Length; }

        public int GetCaretPosition() { return _editor.Caret; }

        public int GetConstraints() { return _editor.Constraints; }

        public void SetConstraints(int constraints)
        {
            _editor.SetConstraints(constraints);
            Changed();
        }

        public void SetInitialInputMode(string characterSubset)
        {
            // Input modes are chosen by the host keyboard; the request is accepted and ignored.
        }

        internal override bool Interactive { get { return true; } }

        internal bool IsEditable { get { return (_editor.Constraints & UNEDITABLE) == 0; } }

        internal bool ApplyHostText(string text, int caret)
        {
            bool changed = _editor.ApplyHostText(text, caret);
            if (changed) NotifyStateChanged();
            Changed();
            return changed;
        }

        internal bool TypeChar(char c)
        {
            if (!_editor.InsertChar(c)) return false;
            NotifyStateChanged();
            Changed();
            return true;
        }

        internal bool Backspace()
        {
            if (!_editor.Backspace()) return false;
            NotifyStateChanged();
            Changed();
            return true;
        }

        internal void MoveCaret(int delta)
        {
            _editor.MoveCaret(delta);
            Changed();
        }

        internal override void HandleTap(int localX, int localBodyY, int width)
        {
            Font font = Font.DefaultFont;
            string shown = _editor.Display;
            int caretX = font.StringWidth(shown.Substring(0, Math.Min(_editor.Caret, shown.Length)));
            int inner = width - 2 * Padding - 2;
            int offset = Math.Max(0, caretX - inner + 2);
            int targetX = localX - (Padding - offset);
            int bestPos = 0;
            int bestDist = Math.Abs(targetX);
            for (int i = 1; i <= shown.Length; i++)
            {
                int dist = Math.Abs(font.StringWidth(shown.Substring(0, i)) - targetX);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    bestPos = i;
                }
            }
            _editor.SetCaret(bestPos);
            Changed();
        }

        internal override void SetFocused(bool focused)
        {
            _focused = focused;
        }

        internal override bool HandleKey(int keyCode)
        {
            if (keyCode == GameAction.CODE_LEFT) _editor.MoveCaret(-1);
            else if (keyCode == GameAction.CODE_RIGHT) _editor.MoveCaret(1);
            else if (!_editor.Type(keyCode)) return false;
            NotifyStateChanged();
            Changed();
            return true;
        }

        internal override void OnTick(long ms)
        {
            _editor.Advance(ms);
        }

        internal override int BodyHeight(int width)
        {
            return Font.DefaultFont.Height + 2 * Padding + 2;
        }

        internal override void PaintBody(Graphics g, int y, int width, bool focused)
        {
            Font font = Font.DefaultFont;
            int boxH = font.Height + 2 * Padding;
            g.SetColor(unchecked((int)0xFF000000));
            g.DrawRect(0, y, width - 1, boxH);

            string shown = _editor.Display;
            int caretX = font.StringWidth(shown.Substring(0, Math.Min(_editor.Caret, shown.Length)));
            int inner = width - 2 * Padding - 2;
            // Scroll horizontally so the caret stays visible.
            int offset = Math.Max(0, caretX - inner + 2);

            g.SetFont(font);
            int cx = g.ClipX, cy = g.ClipY, cw = g.ClipWidth, ch = g.ClipHeight;
            g.SetClip(1, y + 1, width - 2, boxH - 2);
            g.DrawString(shown, Padding - offset, y + Padding, Graphics.LEFT | Graphics.TOP);
            if (focused)
                g.FillRect(Padding + caretX - offset, y + Padding, 1, font.Height);
            g.SetClip(cx, cy, cw, ch);
        }
    }
}
