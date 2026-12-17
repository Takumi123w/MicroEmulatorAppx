// Port of javax.microedition.lcdui.Item and StringItem. A Form lays items out top to bottom (or in
// two columns with LAYOUT_2). Each item has an optional bold label, then its body.
using System;
using System.Collections.Generic;

namespace MicroEmu.Lcdui
{
    public interface ItemStateListener
    {
        void ItemStateChanged(Item item);
    }

    public interface ItemCommandListener
    {
        void CommandAction(Command c, Item item);
    }

    public abstract class Item
    {
        public const int LAYOUT_DEFAULT = 0x0000;
        public const int LAYOUT_LEFT = 0x0001;
        public const int LAYOUT_RIGHT = 0x0002;
        public const int LAYOUT_CENTER = 0x0003;
        public const int LAYOUT_TOP = 0x0010;
        public const int LAYOUT_BOTTOM = 0x0020;
        public const int LAYOUT_VCENTER = 0x0030;
        public const int LAYOUT_NEWLINE_BEFORE = 0x0100;
        public const int LAYOUT_NEWLINE_AFTER = 0x0200;
        public const int LAYOUT_SHRINK = 0x0400;
        public const int LAYOUT_EXPAND = 0x0800;
        public const int LAYOUT_VSHRINK = 0x1000;
        public const int LAYOUT_VEXPAND = 0x2000;
        public const int LAYOUT_2 = 0x4000;

        internal const int Spacing = 4;
        internal const int OutOfItem = int.MaxValue;

        private string _label;
        private int _layout;
        private int _prefWidth = -1;
        private int _prefHeight = -1;
        private Command _defaultCommand;
        private ItemCommandListener _commandListener;
        private readonly System.Collections.Generic.List<Command> _commands = new System.Collections.Generic.List<Command>();

        internal Form Owner;
        internal Displayable Host;

        protected Item(string label)
        {
            _label = label;
        }

        internal object JavaWrapper;

        public string GetLabel() { return _label; }

        public void SetLabel(string label)
        {
            _label = label;
            Changed();
        }

        public int GetLayout() { return _layout; }

        public void SetLayout(int layout)
        {
            _layout = layout;
            Changed();
        }

        public void SetPreferredSize(int width, int height)
        {
            if ((width < 0 && width != -1) || (height < 0 && height != -1)) throw new ArgumentException("bad size");
            _prefWidth = width;
            _prefHeight = height;
            Changed();
        }

        public int GetPreferredWidth() { return _prefWidth; }

        public int GetPreferredHeight() { return _prefHeight; }

        public int GetMinimumWidth() { return Math.Max(0, MinimumWidth()); }

        public int GetMinimumHeight() { return Math.Max(0, MinimumHeight()); }

        internal virtual int MinimumWidth() { return 0; }

        internal virtual int MinimumHeight() { return 0; }

        public void AddCommand(Command cmd)
        {
            if (cmd == null) throw new ArgumentNullException("cmd");
            if (!_commands.Contains(cmd)) _commands.Add(cmd);
            Changed();
        }

        public void RemoveCommand(Command cmd)
        {
            if (cmd != null && _commands.Remove(cmd))
            {
                if (_defaultCommand == cmd) _defaultCommand = null;
                Changed();
            }
        }

        public void SetDefaultCommand(Command cmd)
        {
            if (cmd != null && !_commands.Contains(cmd)) _commands.Add(cmd);
            _defaultCommand = cmd;
            Changed();
        }

        public void SetItemCommandListener(ItemCommandListener l)
        {
            _commandListener = l;
        }

        internal IList<Command> Commands { get { return _commands; } }

        internal Command DefaultCommand { get { return _defaultCommand; } }

        internal ItemCommandListener CommandListener { get { return _commandListener; } }

        // Called after a user action changes the item (MIDP notifyStateChanged).
        public void NotifyStateChanged()
        {
            if (Owner != null) Owner.NotifyItemStateChanged(this);
        }

        internal void Changed()
        {
            if (Host != null) Host.Repaint();
        }

        internal static Font LabelFont
        {
            get { return Font.GetFont(Font.FACE_SYSTEM, Font.STYLE_BOLD, Font.SIZE_SMALL); }
        }

        // Whether the item takes key input when it has the focus.
        internal virtual bool Interactive { get { return false; } }

        internal virtual void SetFocused(bool focused) { }

        // Handles a key while focused. Returns true when the item used the key.
        internal virtual bool HandleKey(int keyCode) { return false; }

        // Handles a touch tap inside the item's body (coordinates relative to body top-left).
        internal virtual void HandleTap(int localX, int localBodyY, int width) { }

        // Called from Display.Tick with the milliseconds since the last tick.
        internal virtual void OnTick(long ms) { }

        internal int LabelHeight
        {
            get { return string.IsNullOrEmpty(_label) ? 0 : LabelFont.Height; }
        }

        internal abstract int BodyHeight(int width);

        // Draws the body with its top at y, in an area of the given width.
        internal abstract void PaintBody(Graphics g, int y, int width, bool focused);

        // Height of the whole item (label plus body) at the given width.
        internal int MeasureHeight(int width)
        {
            return LabelHeight + BodyHeight(width) + Spacing;
        }

        // Draws the label and the body. Returns the height used, including the spacing below.
        internal int PaintAt(Graphics g, int y, int width, bool focused)
        {
            int h = 0;
            if (!string.IsNullOrEmpty(_label))
            {
                g.SetFont(LabelFont);
                g.SetColor(unchecked((int)0xFF000000));
                g.DrawString(FitLabel(_label, LabelFont, width), 0, y, Graphics.LEFT | Graphics.TOP);
                h += LabelFont.Height;
            }
            PaintBody(g, y + h, width, focused);
            return LabelHeight + BodyHeight(width) + Spacing;
        }

        // Horizontal offset of a body of bodyWidth inside width, from the LAYOUT_* alignment.
        internal int AlignX(int width, int bodyWidth)
        {
            int align = _layout & 0x0003;
            if (align == LAYOUT_RIGHT) return Math.Max(0, width - bodyWidth);
            if (align == LAYOUT_CENTER) return Math.Max(0, (width - bodyWidth) / 2);
            return 0;
        }

        internal static string FitLabel(string label, Font font, int max)
        {
            return Displayable.FitLabel(label, font, max);
        }
    }

    public class StringItem : Item
    {
        public const int PLAIN = 0;
        public const int HYPERLINK = 1;
        public const int BUTTON = 2;

        private string _text;
        private int _appearance;
        private Font _font;

        public StringItem(string label, string text) : this(label, text, PLAIN) { }

        public StringItem(string label, string text, int appearanceMode) : base(label)
        {
            if (appearanceMode != PLAIN && appearanceMode != HYPERLINK && appearanceMode != BUTTON)
                throw new ArgumentException("bad appearance mode");
            _text = text;
            _appearance = appearanceMode;
        }

        public int GetAppearanceMode() { return _appearance; }

        public Font GetFont() { return _font ?? Font.DefaultFont; }

        public void SetFont(Font font)
        {
            _font = font;
            Changed();
        }

        public string GetText() { return _text; }

        public void SetText(string text)
        {
            _text = text;
            Changed();
        }

        internal override int BodyHeight(int width)
        {
            if (string.IsNullOrEmpty(_text)) return 0;
            return TextLayout.Wrap(_text, GetFont(), width).Count * GetFont().Height;
        }

        internal override void PaintBody(Graphics g, int y, int width, bool focused)
        {
            if (string.IsNullOrEmpty(_text)) return;
            Font font = GetFont();
            g.SetFont(font);
            int color = _appearance == HYPERLINK ? unchecked((int)0xFF0000FF) : unchecked((int)0xFF000000);
            g.SetColor(color);
            int y0 = y;
            foreach (string line in TextLayout.Wrap(_text, font, width))
            {
                int x = AlignX(width, font.StringWidth(line));
                g.DrawString(line, x, y0, Graphics.LEFT | Graphics.TOP);
                if (_appearance == HYPERLINK)
                    g.DrawLine(x, y0 + font.BaselinePosition + 1, x + font.StringWidth(line), y0 + font.BaselinePosition + 1);
                y0 += font.Height;
            }
            if (_appearance == BUTTON)
            {
                g.SetColor(unchecked((int)0xFF000000));
                g.DrawRect(0, y, width - 1, BodyHeight(width) - 1);
            }
        }
    }
}
