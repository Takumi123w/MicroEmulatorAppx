// Port of javax.microedition.lcdui.Displayable: size, title, ticker, commands, soft keys and the
// command menu. Screen (Form, List, TextBox, Alert) and Canvas derive from it.
//
// Layout: Paint() draws the content with the origin at ContentTop (below the title bar and the
// ticker strip) and clipped to Width x Height. PaintDecorations() draws the title, ticker, soft
// keys and command menu in screen coordinates on top of the content.
using System;
using System.Collections.Generic;

namespace MicroEmu.Lcdui
{
    public abstract class Displayable
    {
        // Set by the host (DeviceFrame equivalent): usable screen size, in pixels.
        public static int ScreenWidth = 240;
        public static int ScreenHeight = 320;

        // Height of the soft key bar drawn at the bottom when there are commands.
        public const int SoftKeyBarPx = 18;

        private const int MenuRowPadding = 4;

        private readonly List<Command> _commands = new List<Command>();
        private ICommandListener _listener;
        private Ticker _ticker;
        private bool _menuOpen;
        private int _menuFocus;
        private List<Command> _menuCommands = new List<Command>();
        private bool _pointerInChrome;

        internal Display CurrentDisplay;
        internal object JavaWrapper;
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

        public int Width { get { return ScreenWidth; } }

        public int Height { get { return Math.Max(0, ScreenHeight - SoftKeyBarHeight - ContentTop); } }

        public bool IsShown { get { return CurrentDisplay != null && CurrentDisplay.Current == this; } }

        public Ticker Ticker
        {
            get { return _ticker; }
            set { _ticker = value; Repaint(); }
        }

        // Screens show a title bar; Canvas does not.
        protected virtual bool ShowsTitle { get { return false; } }

        internal static Font TitleFont
        {
            get { return Font.GetFont(Font.FACE_SYSTEM, Font.STYLE_BOLD, Font.SIZE_MEDIUM); }
        }

        internal int TitleHeight { get { return ShowsTitle ? TitleFont.Height + 6 : 0; } }

        internal int TickerHeight { get { return _ticker != null ? Font.DefaultFont.Height + 4 : 0; } }

        // Top of the content area, below the title bar and the ticker strip.
        internal int ContentTop { get { return TitleHeight + TickerHeight; } }

        private int SoftKeyBarHeight { get { return SoftKeyBarShown ? SoftKeyBarPx : 0; } }

        private bool SoftKeyBarShown { get { return !FullScreenMode && SoftKeyCommands().Count > 0; } }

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

        public IList<Command> Commands { get { return _commands; } }

        public ICommandListener CommandListener { get { return _listener; } }

        // Copies the commands sorted by priority (lower value first). Ties keep the order they were
        // added in, as a stable sort does.
        protected static List<Command> SortByPriority(IList<Command> source)
        {
            var sorted = new List<Command>(source);
            for (int i = 1; i < sorted.Count; i++)
            {
                Command c = sorted[i];
                int j = i - 1;
                while (j >= 0 && sorted[j].Priority > c.Priority)
                {
                    sorted[j + 1] = sorted[j];
                    j--;
                }
                sorted[j + 1] = c;
            }
            return sorted;
        }

        // Commands for the soft keys, most important first.
        internal virtual List<Command> SoftKeyCommands()
        {
            return SortByPriority(_commands);
        }

        // Delivers a command to the screen's CommandListener.
        internal virtual void DispatchCommand(Command c)
        {
            var listener = _listener;
            if (listener != null) listener.CommandAction(c, this);
        }

        private void CommandsChanged()
        {
            SizeChanged(Width, Height);
            Repaint();
        }

        // Hooks for subclasses.
        protected virtual void ShowNotify() { }
        protected virtual void HideNotify() { }
        protected virtual void SizeChanged(int w, int h) { }

        // Key input for screens that are not Canvases. Returns true when the key was used.
        internal virtual bool HandleKey(int keyCode) { return false; }

        // Pointer input for screens that are not Canvases (in content coordinates, origin at ContentTop).
        protected internal virtual void OnPointerPressed(int x, int y) { }
        protected internal virtual void OnPointerDragged(int x, int y) { }
        protected internal virtual void OnPointerReleased(int x, int y) { }

        internal void RequestTextInput(object target)
        {
            if (CurrentDisplay != null) CurrentDisplay.NotifyTextInputRequested(target);
        }

        internal void DismissTextInput()
        {
            if (CurrentDisplay != null) CurrentDisplay.NotifyTextInputDismissed();
        }

        internal void HandlePointerPressed(int x, int y)
        {
            if (_menuOpen || (SoftKeyBarShown && y >= ScreenHeight - SoftKeyBarPx))
            {
                _pointerInChrome = true;
                return;
            }
            _pointerInChrome = false;
            int cy = y - ContentTop;
            if (cy >= 0 && cy < Height) OnPointerPressed(x, cy);
        }

        internal void HandlePointerDragged(int x, int y)
        {
            if (_pointerInChrome) return;
            OnPointerDragged(x, y - ContentTop);
        }

        internal void HandlePointerReleased(int x, int y)
        {
            if (_pointerInChrome)
            {
                _pointerInChrome = false;
                if (_menuOpen)
                {
                    int barY = ScreenHeight - SoftKeyBarPx;
                    Font font = Font.DefaultFont;
                    int rowH = font.Height + MenuRowPadding;
                    int top = barY - (_menuCommands.Count * rowH + MenuRowPadding);
                    if (y >= top && y < barY)
                    {
                        int idx = (y - (top + MenuRowPadding / 2)) / rowH;
                        if (idx >= 0 && idx < _menuCommands.Count)
                        {
                            Command picked = _menuCommands[idx];
                            CloseMenu();
                            DispatchCommand(picked);
                            return;
                        }
                    }
                    CloseMenu();
                    return;
                }
                if (SoftKeyBarShown && y >= ScreenHeight - SoftKeyBarPx)
                {
                    if (x < ScreenWidth / 2) HandleCommandKey(GameAction.CODE_SOFT1);
                    else HandleCommandKey(GameAction.CODE_SOFT2);
                }
                return;
            }
            int cy = y - ContentTop;
            if (cy >= 0 && cy < Height) OnPointerReleased(x, cy);
        }

        // Called from Display.Tick with the milliseconds since the last tick.
        internal virtual void OnTick(long ms) { }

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

        // Soft keys and the command menu. The left soft key fires the most important command. The
        // right soft key fires the second command, or opens a menu of the rest when there are more.
        // Returns true when the key was used.
        internal bool HandleCommandKey(int keyCode)
        {
            if (_menuOpen) return HandleMenuKey(keyCode);
            if (keyCode != GameAction.CODE_SOFT1 && keyCode != GameAction.CODE_SOFT2) return false;
            List<Command> cmds = SoftKeyCommands();
            if (cmds.Count == 0) return false;
            if (keyCode == GameAction.CODE_SOFT1)
            {
                DispatchCommand(cmds[0]);
                return true;
            }
            if (cmds.Count == 2)
            {
                DispatchCommand(cmds[1]);
                return true;
            }
            if (cmds.Count > 2)
            {
                _menuCommands = cmds.GetRange(1, cmds.Count - 1);
                _menuFocus = 0;
                _menuOpen = true;
                Repaint();
                return true;
            }
            return false;
        }

        private bool HandleMenuKey(int keyCode)
        {
            if (keyCode == GameAction.CODE_SOFT2)
            {
                CloseMenu();
                return true;
            }
            int ga = GameAction.FromKeyCode(keyCode);
            if (keyCode == GameAction.CODE_SOFT1 || ga == GameAction.FIRE)
            {
                Command picked = _menuCommands[_menuFocus];
                CloseMenu();
                DispatchCommand(picked);
                return true;
            }
            if (ga == GameAction.UP && _menuFocus > 0) _menuFocus--;
            else if (ga == GameAction.DOWN && _menuFocus < _menuCommands.Count - 1) _menuFocus++;
            Repaint();
            return true;
        }

        private void CloseMenu()
        {
            _menuOpen = false;
            Repaint();
        }

        // Draws the title bar, ticker, soft keys and command menu in screen coordinates.
        internal void PaintDecorations(Graphics g)
        {
            PaintTitle(g);
            PaintTicker(g);
            PaintSoftKeys(g);
        }

        private void PaintTitle(Graphics g)
        {
            int h = TitleHeight;
            if (h == 0) return;
            g.SetColor(unchecked((int)0xFF1E4D8C));
            g.FillRect(0, 0, ScreenWidth, h);
            g.SetFont(TitleFont);
            g.SetColor(unchecked((int)0xFFFFFFFF));
            g.DrawString(FitLabel(_title, TitleFont, ScreenWidth - 8), 4, 3, Graphics.LEFT | Graphics.TOP);
        }

        private void PaintTicker(Graphics g)
        {
            if (_ticker == null) return;
            Font font = Font.DefaultFont;
            int top = TitleHeight;
            g.SetFont(font);
            g.SetColor(unchecked((int)0xFFE0E0E0));
            g.FillRect(0, top, ScreenWidth, TickerHeight);
            g.SetClip(0, top, ScreenWidth, TickerHeight);
            g.SetColor(unchecked((int)0xFF000000));
            string text = _ticker.GetString();
            int period = _ticker.Period;
            for (int x = -_ticker.Offset; x < ScreenWidth; x += period)
                g.DrawString(text, x, top + 2, Graphics.LEFT | Graphics.TOP);
            g.ResetClip();
        }

        private void PaintSoftKeys(Graphics g)
        {
            List<Command> cmds = SoftKeyCommands();
            if (cmds.Count == 0 || FullScreenMode) return;
            Font font = Font.DefaultFont;
            int barY = ScreenHeight - SoftKeyBarPx;
            int textY = barY + (SoftKeyBarPx - font.Height) / 2;
            g.SetFont(font);
            g.SetColor(unchecked((int)0xFF303030));
            g.FillRect(0, barY, ScreenWidth, SoftKeyBarPx);
            g.SetColor(unchecked((int)0xFFFFFFFF));
            g.DrawString(FitLabel(cmds[0].Label, font, ScreenWidth / 2 - 8), 4, textY, Graphics.LEFT | Graphics.TOP);
            string right = cmds.Count == 2 ? cmds[1].Label : (cmds.Count > 2 ? "Menu" : null);
            if (right != null)
            {
                right = FitLabel(right, font, ScreenWidth / 2 - 8);
                g.DrawString(right, ScreenWidth - 4 - font.StringWidth(right), textY, Graphics.LEFT | Graphics.TOP);
            }
            if (_menuOpen) PaintMenu(g, barY, font);
        }

        private void PaintMenu(Graphics g, int barY, Font font)
        {
            int rowH = font.Height + MenuRowPadding;
            int top = barY - (_menuCommands.Count * rowH + MenuRowPadding);
            g.SetColor(unchecked((int)0xFF202020));
            g.FillRect(0, top, ScreenWidth, barY - top);
            for (int i = 0; i < _menuCommands.Count; i++)
            {
                int y = top + MenuRowPadding / 2 + i * rowH;
                g.SetColor(unchecked((int)(i == _menuFocus ? 0xFF3399FF : 0xFF202020)));
                g.FillRect(0, y, ScreenWidth, rowH);
                g.SetColor(unchecked((int)0xFFFFFFFF));
                g.DrawString(FitLabel(_menuCommands[i].Label, font, ScreenWidth - 8), 4, y + MenuRowPadding / 2,
                             Graphics.LEFT | Graphics.TOP);
            }
        }

        // Shortens a label until it fits in max pixels. Width is accumulated over the
        // characters, so this runs in one pass and allocates at most one string (the old
        // loop re-measured a fresh Substring on every iteration, on every repaint).
        internal static string FitLabel(string label, Font font, int max)
        {
            if (label == null) return "";
            int width = 0;
            for (int i = 0; i < label.Length; i++)
            {
                width += font.CharWidth(label[i]);
                if (width > max) return label.Substring(0, i);
            }
            return label;
        }

        // Draws the content. The origin is ContentTop; the clip is Width x Height.
        protected internal abstract void Paint(Graphics g);

        protected internal virtual bool TryPaint(Graphics g)
        {
            Paint(g);
            return true;
        }

        public void Repaint()
        {
            if (CurrentDisplay != null) CurrentDisplay.RequestRepaint();
        }
    }
}
