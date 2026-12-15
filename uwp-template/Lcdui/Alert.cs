// Port of javax.microedition.lcdui.Alert: a message shown for a while, then the next screen.
// The display moves on after the timeout (see Display.Tick). A FOREVER alert stays until the OK
// command or FIRE is used, and then the next screen is shown.
using System;

namespace MicroEmu.Lcdui
{
    public class Alert : Screen
    {
        public const int FOREVER = -2;
        public const int DEFAULT_TIMEOUT = 3000;

        public static readonly Command DISMISS_COMMAND = new Command("OK", Command.OK, 0);

        private Gauge _indicator;
        private const int Padding = 6;

        private string _text = "";
        private AlertType _type = AlertType.INFO;
        private int _timeout = DEFAULT_TIMEOUT;
        private long _elapsed;
        private Image _image;

        internal Displayable Next;

        public Alert(string title) : base(title) { }

        public Alert(string title, string alertText, Image alertImage, AlertType alertType) : base(title)
        {
            if (alertText != null) _text = alertText;
            _image = alertImage;
            if (alertType != null) _type = alertType;
        }

        public Image GetImage() { return _image; }

        public void SetImage(Image img)
        {
            _image = img;
            Repaint();
        }

        public string GetString() { return _text; }

        public void SetString(string str)
        {
            _text = str ?? "";
            Repaint();
        }

        public new AlertType GetType() { return _type; }

        public void SetType(AlertType type)
        {
            _type = type ?? AlertType.INFO;
            Repaint();
        }

        public Gauge GetIndicator() { return _indicator; }

        public void SetIndicator(Gauge indicator)
        {
            if (_indicator != null) _indicator.Host = null;
            _indicator = indicator;
            if (_indicator != null) _indicator.Host = this;
            Repaint();
        }

        public int GetTimeout() { return _timeout; }

        public void SetTimeout(int time)
        {
            if (time != FOREVER && time <= 0) throw new ArgumentException("timeout must be positive or FOREVER");
            _timeout = time;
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

        internal override System.Collections.Generic.List<Command> SoftKeyCommands()
        {
            var cmds = base.SoftKeyCommands();
            if (cmds.Count == 0 && _timeout == FOREVER) cmds.Add(DISMISS_COMMAND);
            return cmds;
        }

        internal override void DispatchCommand(Command c)
        {
            if (c == DISMISS_COMMAND)
            {
                Dismiss();
                return;
            }
            base.DispatchCommand(c);
        }

        internal override bool HandleKey(int keyCode)
        {
            if (_timeout != FOREVER || GameAction.FromKeyCode(keyCode) != GameAction.FIRE) return false;
            Dismiss();
            return true;
        }

        protected internal override void OnPointerReleased(int x, int y)
        {
            if (_timeout == FOREVER) Dismiss();
        }

        private void Dismiss()
        {
            if (Next != null && CurrentDisplay != null) CurrentDisplay.SetCurrent(Next);
        }

        protected internal override void Paint(Graphics g)
        {
            Font body = Font.DefaultFont;
            int y = Padding;
            if (_image != null)
            {
                g.DrawImage(_image, Width / 2, y, Graphics.HCENTER | Graphics.TOP);
                y += _image.Height + Padding;
            }
            g.SetFont(body);
            g.SetColor(unchecked((int)0xFF000000));
            foreach (string line in TextLayout.Wrap(_text, body, Width - 2 * Padding))
            {
                g.DrawString(line, Padding, y, Graphics.LEFT | Graphics.TOP);
                y += body.Height;
            }
            if (_indicator != null)
            {
                y += Padding;
                _indicator.PaintAt(g, y, Width - 2 * Padding, false);
            }
        }
    }
}
