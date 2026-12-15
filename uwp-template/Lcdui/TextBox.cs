// Port of javax.microedition.lcdui.TextBox: a text entry screen with a size limit, input
// constraints, a caret, and keypad entry (see TextEditor). LEFT and RIGHT move the caret.
using System;

namespace MicroEmu.Lcdui
{
    public class TextBox : Screen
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

        private const int Padding = 4;

        private readonly TextEditor _editor;

        public TextBox(string title, string text, int maxSize, int constraints) : base(title)
        {
            _editor = new TextEditor(text, maxSize, constraints);
        }

        public int Size() { return _editor.Text.Length; }

        public string GetString() { return _editor.Text; }

        public void SetString(string text)
        {
            _editor.SetText(text);
            Repaint();
        }

        public void Insert(string src, int position)
        {
            _editor.Insert(src, position);
            Repaint();
        }

        public void Insert(char[] data, int offset, int length, int position)
        {
            if (data == null) throw new ArgumentNullException("data");
            Insert(new string(data, offset, length), position);
        }

        public void Delete(int offset, int length)
        {
            _editor.Delete(offset, length);
            Repaint();
        }

        public int GetMaxSize() { return _editor.MaxSize; }

        // Returns the maximum size now in effect (MIDP): the text is truncated if it is longer.
        public int SetMaxSize(int maxSize)
        {
            _editor.SetMaxSize(maxSize);
            Repaint();
            return _editor.MaxSize;
        }

        public int GetCaretPosition() { return _editor.Caret; }

        public int GetConstraints() { return _editor.Constraints; }

        public void SetConstraints(int constraints)
        {
            _editor.SetConstraints(constraints);
            Repaint();
        }

        public void SetInitialInputMode(string characterSubset)
        {
            // Input modes are chosen by the host keyboard; the request is accepted and ignored.
        }

        internal bool IsEditable { get { return (_editor.Constraints & UNEDITABLE) == 0; } }

        internal bool ApplyHostText(string text, int caret)
        {
            bool changed = _editor.ApplyHostText(text, caret);
            Repaint();
            return changed;
        }

        internal bool TypeChar(char c)
        {
            if (!_editor.InsertChar(c)) return false;
            Repaint();
            return true;
        }

        internal bool Backspace()
        {
            if (!_editor.Backspace()) return false;
            Repaint();
            return true;
        }

        internal void MoveCaret(int delta)
        {
            _editor.MoveCaret(delta);
            Repaint();
        }

        protected internal override void OnPointerReleased(int x, int y)
        {
            Font font = Font.DefaultFont;
            string shown = _editor.Display;
            var lines = TextLayout.Wrap(shown, font, Width - 2 * Padding);
            int row = Math.Max(0, Math.Min(lines.Count - 1, (y - (Padding + 1)) / font.Height));
            int offset = 0;
            for (int r = 0; r < row; r++) offset += lines[r].Length;
            string line = lines.Count > 0 ? lines[row] : "";
            int targetX = x - (Padding + 1);
            int bestCol = 0;
            int bestDist = Math.Abs(targetX);
            for (int i = 1; i <= line.Length; i++)
            {
                int dist = Math.Abs(font.StringWidth(line.Substring(0, i)) - targetX);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    bestCol = i;
                }
            }
            _editor.SetCaret(Math.Min(shown.Length, offset + bestCol));
            Repaint();
            if (IsEditable) RequestTextInput(this);
        }

        internal override bool HandleKey(int keyCode)
        {
            // Only the arrow keys move the caret. Keypad digits 2/4/6/8 also act as game actions
            // elsewhere, but in a text box they type.
            if (keyCode == GameAction.CODE_LEFT) _editor.MoveCaret(-1);
            else if (keyCode == GameAction.CODE_RIGHT) _editor.MoveCaret(1);
            else if (!_editor.Type(keyCode)) return false;
            Repaint();
            return true;
        }

        internal override void OnTick(long ms)
        {
            _editor.Advance(ms);
        }

        protected internal override void Paint(Graphics g)
        {
            Font font = Font.DefaultFont;
            g.SetFont(font);
            string shown = _editor.Display;
            var lines = TextLayout.Wrap(shown, font, Width - 2 * Padding);
            int boxH = Math.Max(1, lines.Count) * font.Height + 2 * Padding;
            g.SetColor(unchecked((int)0xFF000000));
            g.DrawRect(1, 1, Width - 3, boxH);

            int y = Padding + 1;
            foreach (string line in lines)
            {
                g.DrawString(line, Padding + 1, y, Graphics.LEFT | Graphics.TOP);
                y += font.Height;
            }

            // Caret: find the line that holds it by wrapping the text before the caret.
            var before = TextLayout.Wrap(shown.Substring(0, Math.Min(_editor.Caret, shown.Length)), font, Width - 2 * Padding);
            int row = Math.Max(0, before.Count - 1);
            int col = before.Count == 0 ? 0 : font.StringWidth(before[before.Count - 1]);
            int cx = Padding + 1 + col;
            int cy = Padding + 1 + row * font.Height;
            g.FillRect(cx, cy, 1, font.Height);
        }
    }
}
