// Port of javax.microedition.lcdui.Form: a scrollable screen of Items. UP and DOWN scroll it.
using System;

namespace MicroEmu.Lcdui
{
    public class Form : Displayable
    {
        private const int ScrollStep = 16;

        private readonly System.Collections.Generic.List<Item> _items = new System.Collections.Generic.List<Item>();
        private int _scroll;

        public Form(string title) : base(title) { }

        public Form(string title, Item[] items) : base(title)
        {
            if (items != null)
                foreach (Item item in items) Append(item);
        }

        public int Size() { return _items.Count; }

        public int Append(Item item)
        {
            Insert(_items.Count, item);
            return _items.Count - 1;
        }

        public int Append(string str)
        {
            return Append(new StringItem(null, str));
        }

        public void Insert(int index, Item item)
        {
            if (item == null) throw new ArgumentNullException("item");
            if (item.Owner != null) throw new ArgumentException("item already belongs to a Form");
            if (index < 0 || index > _items.Count) throw new ArgumentOutOfRangeException("index");
            _items.Insert(index, item);
            item.Owner = this;
            Repaint();
        }

        public void Delete(int index)
        {
            Get(index).Owner = null;
            _items.RemoveAt(index);
            Repaint();
        }

        public void DeleteAll()
        {
            foreach (Item item in _items) item.Owner = null;
            _items.Clear();
            _scroll = 0;
            Repaint();
        }

        public Item Get(int index)
        {
            if (index < 0 || index >= _items.Count) throw new ArgumentOutOfRangeException("index");
            return _items[index];
        }

        public void Set(int index, Item item)
        {
            if (item == null) throw new ArgumentNullException("item");
            Get(index).Owner = null;
            if (item.Owner != null) throw new ArgumentException("item already belongs to a Form");
            _items[index] = item;
            item.Owner = this;
            Repaint();
        }

        private int ContentHeight()
        {
            int h = 0;
            foreach (Item item in _items) h += item.MeasureHeight(Width);
            return h;
        }

        internal override void HandleKey(int keyCode)
        {
            int ga = GameAction.FromKeyCode(keyCode);
            int view = Height - ContentTop;
            int max = Math.Max(0, ContentHeight() - view);
            if (ga == GameAction.DOWN) _scroll = Math.Min(max, _scroll + ScrollStep);
            else if (ga == GameAction.UP) _scroll = Math.Max(0, _scroll - ScrollStep);
            else return;
            Repaint();
        }

        protected internal override void Paint(Graphics g)
        {
            PaintTicker(g);
            int y = ContentTop - _scroll;
            foreach (Item item in _items) y += item.PaintAt(g, y, Width);
        }
    }
}
