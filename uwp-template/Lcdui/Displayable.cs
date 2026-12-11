// Port of javax.microedition.lcdui.Displayable: size, title, commands and show/hide.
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

        private readonly List<Command> _commands = new List<Command>();
        private ICommandListener _listener;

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

        protected internal abstract void Paint(Graphics g);

        public void Repaint()
        {
            if (CurrentDisplay != null) CurrentDisplay.RequestRepaint();
        }
    }
}
