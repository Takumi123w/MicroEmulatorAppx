// Port of javax.microedition.lcdui.Gauge: a bar showing a value, or an indefinite animation. An
// interactive gauge changes its value with LEFT and RIGHT while it has the focus.
using System;

namespace MicroEmu.Lcdui
{
    public class Gauge : Item
    {
        public const int INDEFINITE = -1;
        public const int CONTINUOUS_IDLE = 0;
        public const int INCREMENTAL_IDLE = 1;
        public const int CONTINUOUS_RUNNING = 2;
        public const int INCREMENTAL_UPDATING = 3;

        private const int BarHeight = 10;
        private const long FrameMs = 150;

        private readonly bool _interactive;
        private int _maxValue;
        private int _value;
        private int _runningState;
        private long _animation;

        public Gauge(string label, bool interactive, int maxValue, int initialValue) : base(label)
        {
            _interactive = interactive;
            SetMaxValueInternal(maxValue);
            SetValue(initialValue);
        }

        public int GetValue() { return _value; }

        public void SetValue(int value)
        {
            if (_maxValue == INDEFINITE)
            {
                if (value != CONTINUOUS_IDLE && value != INCREMENTAL_IDLE && value != CONTINUOUS_RUNNING && value != INCREMENTAL_UPDATING)
                    throw new ArgumentException("indefinite gauge needs a state value");
                _runningState = value;
                _value = value;
            }
            else
            {
                if (value < 0 || value > _maxValue) throw new ArgumentException("value outside 0..max");
                _value = value;
            }
            Changed();
        }

        public int GetMaxValue() { return _maxValue; }

        public void SetMaxValue(int maxValue)
        {
            SetMaxValueInternal(maxValue);
            Changed();
        }

        private void SetMaxValueInternal(int maxValue)
        {
            if (maxValue <= 0 && maxValue != INDEFINITE) throw new ArgumentException("max must be positive or INDEFINITE");
            _maxValue = maxValue;
            if (maxValue == INDEFINITE)
            {
                _value = CONTINUOUS_IDLE;
                _runningState = CONTINUOUS_IDLE;
            }
            else if (_value > maxValue)
            {
                _value = maxValue;
            }
        }

        public bool IsInteractive() { return _interactive; }

        internal override bool Interactive { get { return _interactive; } }

        internal override void HandleTap(int localX, int localBodyY, int width)
        {
            if (!_interactive || _maxValue == INDEFINITE) return;
            int barW = Math.Max(1, width - 2);
            int clampedX = Math.Max(0, Math.Min(barW, localX - 1));
            int newVal = (int)Math.Round((double)clampedX * _maxValue / barW);
            if (newVal != _value)
            {
                SetValue(newVal);
                NotifyStateChanged();
            }
        }

        internal override bool HandleKey(int keyCode)
        {
            if (!_interactive || _maxValue == INDEFINITE) return false;
            int ga = GameAction.FromKeyCode(keyCode);
            if (ga == GameAction.LEFT && _value > 0) SetValue(_value - 1);
            else if (ga == GameAction.RIGHT && _value < _maxValue) SetValue(_value + 1);
            else return false;
            NotifyStateChanged();
            return true;
        }

        internal override void OnTick(long ms)
        {
            if (_maxValue != INDEFINITE) return;
            bool running = _runningState == CONTINUOUS_RUNNING || _runningState == INCREMENTAL_UPDATING;
            if (!running) return;
            _animation += ms;
            if (_animation >= FrameMs)
            {
                _animation %= FrameMs;
                Changed();
            }
        }

        internal override int BodyHeight(int width)
        {
            return BarHeight + 2;
        }

        internal override int MinimumWidth() { return 0; }

        internal override void PaintBody(Graphics g, int y, int width, bool focused)
        {
            int barW = Math.Max(1, width - 2);
            int x = 1;
            g.SetColor(unchecked((int)0xFF000000));
            g.DrawRect(x - 1, y, barW + 1, BarHeight + 1);
            if (_maxValue == INDEFINITE)
            {
                bool running = _runningState == CONTINUOUS_RUNNING || _runningState == INCREMENTAL_UPDATING;
                int seg = Math.Max(4, barW / 4);
                int range = barW + seg;
                int pos = running ? (int)((_animation * range / FrameMs) % range) - seg : 0;
                g.SetColor(unchecked((int)0xFF3399FF));
                int left = Math.Max(0, pos);
                int right = Math.Min(barW, pos + seg);
                if (right > left) g.FillRect(x + left, y + 1, right - left, BarHeight - 1);
                return;
            }
            int filled = _maxValue == 0 ? 0 : (int)((long)_value * barW / _maxValue);
            g.SetColor(unchecked((int)0xFF3399FF));
            if (filled > 0) g.FillRect(x, y + 1, filled, BarHeight - 1);
            if (focused && _interactive)
            {
                g.SetColor(unchecked((int)0xFF000000));
                g.DrawRect(x - 1, y - 1, barW + 3, BarHeight + 3);
            }
        }
    }
}
