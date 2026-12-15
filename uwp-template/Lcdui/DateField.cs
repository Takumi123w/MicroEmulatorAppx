// Port of javax.microedition.lcdui.DateField: a date, a time, or both, edited inside a Form.
// LEFT and RIGHT choose the field being edited; UP and DOWN change it.
using System;

namespace MicroEmu.Lcdui
{
    public class DateField : Item
    {
        public const int DATE = 1;
        public const int TIME = 2;
        public const int DATE_TIME = 3;

        private const int Padding = 3;

        private int _mode;
        private DateTime _value;
        private int _field;

        public DateField(string label, int mode) : base(label)
        {
            SetInputMode(mode);
            _value = DateTime.Now;
            if (mode == DATE) _value = _value.Date;
            else if (mode == TIME) _value = new DateTime(1970, 1, 1, _value.Hour, _value.Minute, 0);
            else _value = new DateTime(_value.Year, _value.Month, _value.Day, _value.Hour, _value.Minute, 0);
        }

        public DateTime GetDate() { return _value; }

        public void SetDate(DateTime date)
        {
            if (_mode == DATE) _value = date.Date;
            else if (_mode == TIME) _value = new DateTime(1970, 1, 1, date.Hour, date.Minute, 0);
            else _value = new DateTime(date.Year, date.Month, date.Day, date.Hour, date.Minute, 0);
            Changed();
        }

        public int GetInputMode() { return _mode; }

        public void SetInputMode(int mode)
        {
            if (mode != DATE && mode != TIME && mode != DATE_TIME) throw new ArgumentException("bad input mode");
            _mode = mode;
            _field = 0;
            Changed();
        }

        // Editable fields for the current mode, in order.
        private int FieldCount
        {
            get { return _mode == DATE ? 3 : (_mode == TIME ? 2 : 5); }
        }

        internal override bool Interactive { get { return true; } }

        internal override void HandleTap(int localX, int localBodyY, int width)
        {
            Font font = Font.DefaultFont;
            string text = Text;
            int best = _field;
            int bestDist = int.MaxValue;
            for (int i = 0; i < FieldCount; i++)
            {
                int start = FieldStart(text, i);
                int end = start + FieldLength(text, i);
                int x0 = Padding + 1 + font.StringWidth(text.Substring(0, start));
                int x1 = Padding + 1 + font.StringWidth(text.Substring(0, end));
                int mid = (x0 + x1) / 2;
                int dist = Math.Abs(localX - mid);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }
            if (best != _field)
            {
                _field = best;
                Changed();
            }
        }

        internal override bool HandleKey(int keyCode)
        {
            int ga = GameAction.FromKeyCode(keyCode);
            if (ga == GameAction.LEFT)
            {
                if (_field == 0) return false;
                _field--;
            }
            else if (ga == GameAction.RIGHT)
            {
                if (_field >= FieldCount - 1) return false;
                _field++;
            }
            else if (ga == GameAction.UP || ga == GameAction.DOWN)
            {
                Adjust(ga == GameAction.UP ? 1 : -1);
                NotifyStateChanged();
            }
            else return false;
            Changed();
            return true;
        }

        private void Adjust(int delta)
        {
            DateTime v = _value;
            if (_mode == DATE)
            {
                v = _field == 0 ? v.AddDays(delta) : (_field == 1 ? v.AddMonths(delta) : v.AddYears(delta));
            }
            else if (_mode == TIME)
            {
                v = _field == 0 ? v.AddHours(delta) : v.AddMinutes(delta);
            }
            else
            {
                switch (_field)
                {
                    case 0: v = v.AddDays(delta); break;
                    case 1: v = v.AddMonths(delta); break;
                    case 2: v = v.AddYears(delta); break;
                    case 3: v = v.AddHours(delta); break;
                    default: v = v.AddMinutes(delta); break;
                }
            }
            _value = v;
        }

        private string Text
        {
            get
            {
                if (_mode == DATE) return _value.ToString("yyyy-MM-dd");
                if (_mode == TIME) return _value.ToString("HH:mm");
                return _value.ToString("yyyy-MM-dd HH:mm");
            }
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
            g.SetFont(font);
            g.DrawString(Text, Padding + 1, y + Padding, Graphics.LEFT | Graphics.TOP);
            if (focused)
            {
                // Underline the field being edited.
                string text = Text;
                int start = FieldStart(text, _field);
                int end = start + FieldLength(text, _field);
                int x0 = Padding + 1 + font.StringWidth(text.Substring(0, start));
                int x1 = Padding + 1 + font.StringWidth(text.Substring(0, end));
                g.FillRect(x0, y + boxH - 2, Math.Max(1, x1 - x0), 1);
            }
        }

        // Start and length of editable field n in the displayed text.
        private int FieldStart(string text, int n)
        {
            int[] starts = _mode == DATE ? new[] { 8, 5, 0 } : (_mode == TIME ? new[] { 0, 3 } : new[] { 8, 5, 0, 11, 14 });
            return starts[n];
        }

        private int FieldLength(string text, int n)
        {
            return (_mode == DATE && n == 2) || (_mode == DATE_TIME && n == 2) ? 4 : 2;
        }
    }
}
