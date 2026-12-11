// Port of javax.microedition.lcdui.List: a choice screen. UP and DOWN move the focus, FIRE selects.
// IMPLICIT and EXCLUSIVE lists keep one selection; MULTIPLE lists toggle each item.
// Images on list elements and the list's commands and listeners are not ported yet.
using System;

namespace MicroEmu.Lcdui
{
    public class List : Displayable
    {
        public const int IMPLICIT = 2;
        public const int EXCLUSIVE = 1;
        public const int MULTIPLE = 3;

        private const int RowPadding = 4;

        private readonly System.Collections.Generic.List<string> _items = new System.Collections.Generic.List<string>();
        private readonly System.Collections.Generic.List<bool> _selected = new System.Collections.Generic.List<bool>();
        private readonly int _type;
        private int _focus;

        public List(string title, int listType) : base(title)
        {
            if (listType != IMPLICIT && listType != EXCLUSIVE && listType != MULTIPLE)
                throw new ArgumentException("bad list type");
            _type = listType;
        }

        public List(string title, int listType, string[] stringElements) : this(title, listType)
        {
            if (stringElements != null)
                foreach (string s in stringElements) Append(s);
        }

        public List(string title, int listType, string[] stringElements, Image[] imageElements) : this(title, listType, stringElements)
        {
        }

        public int GetListType() { return _type; }

        public int Size() { return _items.Count; }

        public int Append(string item)
        {
            Insert(_items.Count, item);
            return _items.Count - 1;
        }

        public void Insert(int index, string item)
        {
            if (item == null) throw new ArgumentNullException("item");
            if (index < 0 || index > _items.Count) throw new ArgumentOutOfRangeException("index");
            _items.Insert(index, item);
            _selected.Insert(index, false);
            Repaint();
        }

        public void Delete(int index)
        {
            CheckIndex(index);
            _items.RemoveAt(index);
            _selected.RemoveAt(index);
            if (_focus >= _items.Count) _focus = Math.Max(0, _items.Count - 1);
            Repaint();
        }

        public void DeleteAll()
        {
            _items.Clear();
            _selected.Clear();
            _focus = 0;
            Repaint();
        }

        public void Set(int index, string item)
        {
            CheckIndex(index);
            if (item == null) throw new ArgumentNullException("item");
            _items[index] = item;
            Repaint();
        }

        public string GetString(int index)
        {
            CheckIndex(index);
            return _items[index];
        }

        public bool IsSelected(int index)
        {
            CheckIndex(index);
            return _selected[index];
        }

        public void SetSelectedIndex(int index, bool selected)
        {
            CheckIndex(index);
            if (selected && _type != MULTIPLE)
                for (int i = 0; i < _selected.Count; i++) _selected[i] = false;
            _selected[index] = selected;
            Repaint();
        }

        // Index of the selected item for IMPLICIT and EXCLUSIVE lists, or -1 when none is selected.
        public int GetSelectedIndex()
        {
            if (_type == MULTIPLE) throw new InvalidOperationException("MULTIPLE lists have no single selection");
            for (int i = 0; i < _selected.Count; i++)
                if (_selected[i]) return i;
            return -1;
        }

        // Fills flags (one entry per item) and returns how many items are selected.
        public int GetSelectedFlags(bool[] flags)
        {
            if (flags == null || flags.Length < _items.Count) throw new ArgumentException("flags too short");
            int count = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                flags[i] = _selected[i];
                if (flags[i]) count++;
            }
            return count;
        }

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= _items.Count) throw new ArgumentOutOfRangeException("index");
        }

        private int RowHeight { get { return Font.DefaultFont.Height + RowPadding; } }

        internal override void HandleKey(int keyCode)
        {
            int ga = GameAction.FromKeyCode(keyCode);
            if (ga == GameAction.UP)
            {
                if (_focus > 0) _focus--;
            }
            else if (ga == GameAction.DOWN)
            {
                if (_focus < _items.Count - 1) _focus++;
            }
            else if (ga == GameAction.FIRE)
            {
                if (_items.Count == 0) return;
                if (_type == MULTIPLE) _selected[_focus] = !_selected[_focus];
                else SetSelectedIndex(_focus, true);
            }
            else return;
            Repaint();
        }

        protected internal override void Paint(Graphics g)
        {
            PaintTicker(g);
            int top = ContentTop;
            int rowHeight = RowHeight;
            int rows = Math.Max(1, (Height - top) / rowHeight);
            int first = _focus >= rows ? _focus - rows + 1 : 0;
            g.SetFont(Font.DefaultFont);
            for (int r = 0; r < rows && first + r < _items.Count; r++)
            {
                int i = first + r;
                int y = top + r * rowHeight;
                bool focused = i == _focus;
                g.SetColor(unchecked((int)(focused ? 0xFF3399FF : 0xFFFFFFFF)));
                g.FillRect(0, y, Width, rowHeight);
                g.SetColor(unchecked((int)(focused ? 0xFFFFFFFF : 0xFF000000)));
                string mark = "";
                if (_type == MULTIPLE) mark = _selected[i] ? "[x] " : "[ ] ";
                else if (_type == EXCLUSIVE) mark = _selected[i] ? "(*) " : "( ) ";
                g.DrawString(mark + _items[i], 4, y + RowPadding / 2, Graphics.LEFT | Graphics.TOP);
            }
        }
    }
}
