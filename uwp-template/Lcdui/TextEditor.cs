// The text-entry core shared by TextBox and TextField: the text, size limit, input constraints,
// caret, and keypad entry with multi-tap (2-9 cycle through letters, 1 through punctuation, 0
// through space, * and # type themselves). A repeat press of the same key within a second replaces
// the character before the caret.
using System;

namespace MicroEmu.Lcdui
{
    internal sealed class TextEditor
    {
        public const int ANY = 0;
        public const int EMAILADDR = 1;
        public const int NUMERIC = 2;
        public const int PHONENUMBER = 3;
        public const int URL = 4;
        public const int DECIMAL = 5;
        public const int PASSWORD = 0x10000;
        public const int UNEDITABLE = 0x20000;
        public const int SENSITIVE = 0x40000;
        public const int NON_PREDICTIVE = 0x80000;
        public const int INITIAL_CAPS_WORD = 0x100000;
        public const int INITIAL_CAPS_SENTENCE = 0x200000;
        public const int CONSTRAINT_MASK = 0xFFFF;

        private const long MultiTapTimeoutMs = 1000;

        // Characters for keys 0-9, in tap order.
        private static readonly string[] Taps =
        {
            " 0", ".,?!'\"-()@/:_1", "abc2", "def3", "ghi4", "jkl5", "mno6", "pqrs7", "tuv8", "wxyz9"
        };

        public string Text = "";
        public int MaxSize;
        public int Constraints;
        public int Caret;

        private int _lastKey = -1;
        private int _tapIndex;
        private long _sinceTap = long.MaxValue;

        public TextEditor(string text, int maxSize, int constraints)
        {
            if (maxSize <= 0) throw new ArgumentException("maxSize must be positive");
            CheckConstraints(constraints);
            MaxSize = maxSize;
            Constraints = constraints;
            SetText(text ?? "");
        }

        public static void CheckConstraints(int constraints)
        {
            int mode = constraints & CONSTRAINT_MASK;
            if (mode > DECIMAL) throw new ArgumentException("bad constraints");
        }

        public bool Allowed(char c)
        {
            bool digit = c >= '0' && c <= '9';
            switch (Constraints & CONSTRAINT_MASK)
            {
                case NUMERIC: return digit;
                case DECIMAL: return digit || c == '.' || c == '-';
                case PHONENUMBER: return digit || c == '+' || c == '*' || c == '#';
                default: return true;
            }
        }

        private void ValidateChars(string s)
        {
            foreach (char c in s)
                if (!Allowed(c)) throw new ArgumentException("character not allowed: " + c);
        }

        public void SetText(string text)
        {
            if (text == null) text = "";
            if (text.Length > MaxSize) throw new ArgumentException("text is longer than the maximum size");
            ValidateChars(text);
            Text = text;
            Caret = text.Length;
            ResetTap();
        }

        public void Insert(string src, int position)
        {
            if (src == null) throw new ArgumentNullException("src");
            if (position < 0 || position > Text.Length) throw new ArgumentOutOfRangeException("position");
            if (Text.Length + src.Length > MaxSize) throw new ArgumentException("text would exceed the maximum size");
            ValidateChars(src);
            Text = Text.Insert(position, src);
            if (Caret >= position) Caret += src.Length;
            ResetTap();
        }

        public void Delete(int offset, int length)
        {
            if (offset < 0 || length < 0 || offset + length > Text.Length)
                throw new ArgumentOutOfRangeException("offset");
            Text = Text.Remove(offset, length);
            if (Caret > Text.Length) Caret = Text.Length;
            else if (Caret > offset) Caret = Math.Max(offset, Caret - length);
            ResetTap();
        }

        public void SetMaxSize(int maxSize)
        {
            if (maxSize <= 0) throw new ArgumentException("maxSize must be positive");
            MaxSize = maxSize;
            if (Text.Length > maxSize) Text = Text.Substring(0, maxSize);
            if (Caret > Text.Length) Caret = Text.Length;
        }

        public void SetConstraints(int constraints)
        {
            CheckConstraints(constraints);
            int mode = constraints & CONSTRAINT_MASK;
            foreach (char c in Text)
                if (!AllowedIn(mode, c)) throw new ArgumentException("current text does not fit the new constraints");
            Constraints = constraints;
        }

        private static bool AllowedIn(int mode, char c)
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

        public void MoveCaret(int delta)
        {
            Caret = Math.Max(0, Math.Min(Text.Length, Caret + delta));
            ResetTap();
        }

        public void SetCaret(int position)
        {
            if (position < 0 || position > Text.Length) throw new ArgumentOutOfRangeException("position");
            Caret = position;
            ResetTap();
        }

        // Advances the multi-tap timeout.
        public void Advance(long ms)
        {
            if (_sinceTap < long.MaxValue - ms) _sinceTap += ms;
        }

        private void ResetTap()
        {
            _lastKey = -1;
        }

        // Handles a keypad key. Returns true when the text changed.
        public bool Type(int keyCode)
        {
            string seq;
            if (keyCode >= GameAction.KEY_NUM0 && keyCode <= GameAction.KEY_NUM9) seq = Taps[keyCode - GameAction.KEY_NUM0];
            else if (keyCode == GameAction.KEY_STAR) seq = "*";
            else if (keyCode == GameAction.KEY_POUND) seq = "#";
            else return false;

            var allowed = new System.Text.StringBuilder();
            foreach (char c in seq)
                if (Allowed(c)) allowed.Append(c);
            if (allowed.Length == 0) return false;
            string chars = allowed.ToString();

            if (keyCode == _lastKey && _sinceTap < MultiTapTimeoutMs && Caret > 0)
            {
                _tapIndex = (_tapIndex + 1) % chars.Length;
                string next = Text.Substring(0, Caret - 1) + chars[_tapIndex] + Text.Substring(Caret);
                Text = next;
                _sinceTap = 0;
                return true;
            }
            if (Text.Length >= MaxSize) return false;
            Text = Text.Insert(Caret, chars[0].ToString());
            Caret++;
            _lastKey = keyCode;
            _tapIndex = 0;
            _sinceTap = 0;
            return true;
        }

        // Applies text from a host soft keyboard, filtering disallowed characters and clamping to MaxSize.
        // Returns true when the text changed.
        public bool ApplyHostText(string raw, int caretPos)
        {
            if ((Constraints & UNEDITABLE) != 0) return false;
            var sb = new System.Text.StringBuilder();
            if (raw != null)
            {
                foreach (char c in raw)
                {
                    if (Allowed(c) && sb.Length < MaxSize) sb.Append(c);
                }
            }
            string filtered = sb.ToString();
            int clampedCaret = Math.Max(0, Math.Min(filtered.Length, caretPos));
            bool textChanged = !string.Equals(Text, filtered, StringComparison.Ordinal);
            Text = filtered;
            Caret = clampedCaret;
            ResetTap();
            return textChanged;
        }

        // Inserts a single character at the caret (from a direct keyboard). Returns true when text changed.
        public bool InsertChar(char c)
        {
            if ((Constraints & UNEDITABLE) != 0) return false;
            if (!Allowed(c) || Text.Length >= MaxSize) return false;
            Text = Text.Insert(Caret, c.ToString());
            Caret++;
            ResetTap();
            return true;
        }

        // Deletes the character before the caret. Returns true when text changed.
        public bool Backspace()
        {
            if ((Constraints & UNEDITABLE) != 0) return false;
            if (Caret <= 0 || Text.Length == 0) return false;
            Text = Text.Remove(Caret - 1, 1);
            Caret--;
            ResetTap();
            return true;
        }

        // Shown text: asterisks for PASSWORD.
        public string Display
        {
            get { return (Constraints & PASSWORD) != 0 ? new string('*', Text.Length) : Text; }
        }
    }
}
