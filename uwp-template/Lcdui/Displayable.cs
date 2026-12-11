// Port of javax.microedition.lcdui.Displayable: size, title, commands, ticker and show/hide.
using System.Collections.Generic;

namespace MicroEmu.Lcdui
{
    public abstract class Displayable
    {
        // Set by the host (DeviceFrame equivalent): usable screen size, in pixels.
        public const int ScreenWidth = 240;
        public const int ScreenHeight = 320;

        // Height of the soft key bar drawn at the bottom when there are commands.
        public const int SoftKeyBarPx = 18;

        private readonly System.Collections.Generic.List<Command> _commands = new System.Collections.Generic.List<Command>();
        private ICommandListener _listener;
        private Ticker _ticker;

        internal Display CurrentDisplay;
        protected bool FullScreenMode;
        private string _title;

        protected Displayable(string title)
        {
            _title = title;
        }

        public string Title
        {
            get { return _title; }
            set { _title = value; Repaint(); }
        }

        public bool IsFullScreenMode { get { return FullScreenMode; } }

        public int Width { get { return ComputeWidth(); } }

        public int Height { get { return ComputeHeight(); } }

        public Ticker Ticker
        {
            get { return _ticker; }
            set { _ticker = value; Repaint(); }
        }

        // Top of the screen content, below the ticker strip when there is a ticker.
        protected int ContentTop { get { return _ticker != null ? TickerStripHeight : 0; } }

        private static int TickerStripHeight { get { return Font.DefaultFont.Height + 4; } }

        private bool SoftKeyBarShown
        {
            get { return !FullScreenMode && _commands.Count > 0; }
        }

        private int ComputeWidth()
        {
            return ScreenWidth;
        }

        private int ComputeHeight()
        {
            return SoftKeyBarShown ? ScreenHeight - SoftKeyBarPx : ScreenHeight;
        }

        public void AddCommand(Command cmd)
        {
            if (cmd == null || _commands.Contains(cmd)) return;
            _commands.Add(cmd);
            CommandsChanged();
        }

        public void RemoveCommand(Command cmd)
        {
            if (cmd != null && _commands.Remove(cmd)) CommandsChanged();
        }

        public void SetCommandListener(ICommandListener listener)
        {
            _listener = listener;
        }

        internal IList<Command> Commands { get { return _commands; } }

        internal ICommandListener CommandListener { get { return _listener; } }

        private void CommandsChanged()
        {
            SizeChanged(Width, Height);
            Repaint();
        }

        // Hooks for subclasses.
        protected virtual void ShowNotify() { }
        protected virtual void HideNotify() { }
        protected virtual void SizeChanged(int w, int h) { }

        // Key input for screens that are not Canvases (Form, List, TextBox, Alert).
        internal virtual void HandleKey(int keyCode) { }

        internal void ShowNotifyInternal(Display d)
        {
            CurrentDisplay = d;
            SizeChanged(Width, Height);
            ShowNotify();
        }

        internal void HideNotifyInternal()
        {
            HideNotify();
            CurrentDisplay = null;
        }

        // Draws the ticker strip at the top of the screen, if there is one.
        protected void PaintTicker(Graphics g)
        {
            if (_ticker == null) return;
            Font font = Font.DefaultFont;
            g.SetFont(font);
            g.SetColor(unchecked((int)0xFFE0E0E0));
            g.FillRect(0, 0, ScreenWidth, TickerStripHeight);
            g.SetColor(unchecked((int)0xFF000000));
            string text = _ticker.GetString();
            int period = _ticker.Period;
            for (int x = -_ticker.Offset; x < ScreenWidth; x += period)
                g.DrawString(text, x, 2, Graphics.LEFT | Graphics.TOP);
        }

        protected internal abstract void Paint(Graphics g);

        public void Repaint()
        {
            if (CurrentDisplay != null) CurrentDisplay.RequestRepaint();
        }
    }
}
