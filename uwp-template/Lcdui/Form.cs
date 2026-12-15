// Port of javax.microedition.lcdui.Form: a scrollable screen of Items. Items are laid out top to
// bottom, or two to a row with LAYOUT_2. UP and DOWN move the focus between interactive items and
// scroll when no item takes the key. FIRE on a focused item fires its default command.
using System;

namespace MicroEmu.Lcdui
{
    public class Form : Screen
    {
        private const int ScrollStep = 16;

        private readonly System.Collections.Generic.List<Item> _items = new System.Collections.Generic.List<Item>();
        private int _scroll;
        private int _focus = -1;
        private ItemStateListener _itemStateListener;
        private int _pointerDownX;
        private int _pointerDownY;
        private int _dragStartScroll;
        private bool _dragging;
        private Item _pointerItem;
        private int _pointerItemX;
        private int _pointerItemY;
        private int _pointerItemW;

        private struct Placed
        {
            public Item Item;
            public int X;
            public int Y;
            public int W;
            public int H;
        }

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

        public int Append(Image img)
        {
            return Append(new ImageItem(null, img, Item.LAYOUT_DEFAULT, null));
        }

        public void Insert(int itemNum, Item item)
        {
            if (item == null) throw new ArgumentNullException("item");
            if (item.Owner != null) throw new ArgumentException("item already belongs to a Form");
            if (itemNum < 0 || itemNum > _items.Count) throw new ArgumentOutOfRangeException("itemNum");
            _items.Insert(itemNum, item);
            Adopt(item);
            if (_focus >= itemNum) _focus++;
            if (_focus < 0) FocusFirstInteractive();
            Repaint();
        }

        public void Delete(int itemNum)
        {
            Item item = Get(itemNum);
            item.SetFocused(false);
            Release(item);
            _items.RemoveAt(itemNum);
            if (_focus == itemNum) _focus = -1;
            else if (_focus > itemNum) _focus--;
            if (_focus < 0) FocusFirstInteractive();
            Repaint();
        }

        public void DeleteAll()
        {
            foreach (Item item in _items) Release(item);
            _items.Clear();
            _scroll = 0;
            _focus = -1;
            Repaint();
        }

        public Item Get(int itemNum)
        {
            if (itemNum < 0 || itemNum >= _items.Count) throw new ArgumentOutOfRangeException("itemNum");
            return _items[itemNum];
        }

        public void Set(int itemNum, Item item)
        {
            if (item == null) throw new ArgumentNullException("item");
            Item old = Get(itemNum);
            if (item != old && item.Owner != null) throw new ArgumentException("item already belongs to a Form");
            Release(old);
            _items[itemNum] = item;
            Adopt(item);
            Repaint();
        }

        public void SetItemStateListener(ItemStateListener listener)
        {
            _itemStateListener = listener;
        }

        internal void NotifyItemStateChanged(Item item)
        {
            var l = _itemStateListener;
            if (l != null) l.ItemStateChanged(item);
        }

        private void Adopt(Item item)
        {
            item.Owner = this;
            item.Host = this;
        }

        private static void Release(Item item)
        {
            item.Owner = null;
            item.Host = null;
        }

        private void FocusFirstInteractive()
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Interactive)
                {
                    SetFocusIndex(i);
                    return;
                }
            }
        }

        private void SetFocusIndex(int index)
        {
            if (_focus >= 0 && _focus < _items.Count) _items[_focus].SetFocused(false);
            _focus = index;
            if (_focus >= 0 && _focus < _items.Count) _items[_focus].SetFocused(true);
        }

        protected override void ShowNotify()
        {
            if (_focus < 0) FocusFirstInteractive();
        }

        // Lays the items out for the current width, two columns for LAYOUT_2 pairs.
        private System.Collections.Generic.List<Placed> Layout()
        {
            var placed = new System.Collections.Generic.List<Placed>();
            int width = Width;
            int half = width / 2;
            int y = 0;
            int pendingIndex = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                Item item = _items[i];
                bool two = (item.GetLayout() & Item.LAYOUT_2) != 0;
                if (two && pendingIndex < 0)
                {
                    pendingIndex = i;
                    continue;
                }
                if (two)
                {
                    Item left = _items[pendingIndex];
                    int lh = left.MeasureHeight(half), rh = item.MeasureHeight(half);
                    int rowH = Math.Max(lh, rh);
                    placed.Add(new Placed { Item = left, X = 0, Y = y, W = half, H = rowH });
                    placed.Add(new Placed { Item = item, X = half, Y = y, W = width - half, H = rowH });
                    y += rowH;
                    pendingIndex = -1;
                    continue;
                }
                if (pendingIndex >= 0)
                {
                    Item left = _items[pendingIndex];
                    int rowH = left.MeasureHeight(half);
                    placed.Add(new Placed { Item = left, X = 0, Y = y, W = half, H = rowH });
                    y += rowH;
                    pendingIndex = -1;
                }
                int h = item.MeasureHeight(width);
                placed.Add(new Placed { Item = item, X = 0, Y = y, W = width, H = h });
                y += h;
            }
            if (pendingIndex >= 0)
            {
                Item left = _items[pendingIndex];
                placed.Add(new Placed { Item = left, X = 0, Y = y, W = half, H = left.MeasureHeight(half) });
            }
            return placed;
        }

        private int ContentHeight(System.Collections.Generic.List<Placed> placed)
        {
            int h = 0;
            foreach (Placed p in placed) h = Math.Max(h, p.Y + p.H);
            return h;
        }

        private void EnsureFocusVisible(System.Collections.Generic.List<Placed> placed)
        {
            if (_focus < 0) return;
            foreach (Placed p in placed)
            {
                if (p.Item != _items[_focus]) continue;
                if (p.Y < _scroll) _scroll = p.Y;
                else if (p.Y + p.H > _scroll + Height) _scroll = p.Y + p.H - Height;
                break;
            }
        }

        private void ClampScroll(System.Collections.Generic.List<Placed> placed)
        {
            int max = Math.Max(0, ContentHeight(placed) - Height);
            _scroll = Math.Max(0, Math.Min(max, _scroll));
        }

        internal override bool HandleKey(int keyCode)
        {
            System.Collections.Generic.List<Placed> placed = Layout();
            int ga = GameAction.FromKeyCode(keyCode);
            Item focused = _focus >= 0 ? _items[_focus] : null;

            if (focused != null && focused.HandleKey(keyCode))
            {
                EnsureFocusVisible(placed);
                Repaint();
                return true;
            }
            if (ga == GameAction.UP || ga == GameAction.DOWN)
            {
                int step = ga == GameAction.UP ? -1 : 1;
                for (int i = _focus + step; i >= 0 && i < _items.Count; i += step)
                {
                    if (!_items[i].Interactive) continue;
                    SetFocusIndex(i);
                    EnsureFocusVisible(placed);
                    Repaint();
                    return true;
                }
                _scroll += step * ScrollStep;
                ClampScroll(placed);
                Repaint();
                return true;
            }
            if (ga == GameAction.FIRE && focused != null && focused.DefaultCommand != null)
            {
                DispatchItemCommand(focused, focused.DefaultCommand);
                return true;
            }
            return false;
        }

        internal override void OnTick(long ms)
        {
            foreach (Item item in _items) item.OnTick(ms);
        }

        private Item FocusedItem { get { return _focus >= 0 && _focus < _items.Count ? _items[_focus] : null; } }

        internal override System.Collections.Generic.List<Command> SoftKeyCommands()
        {
            Item focused = FocusedItem;
            if (focused == null || focused.Commands.Count == 0) return base.SoftKeyCommands();
            var all = new System.Collections.Generic.List<Command>(focused.Commands);
            all.AddRange(base.SoftKeyCommands());
            return SortByPriority(all);
        }

        internal override void DispatchCommand(Command c)
        {
            Item focused = FocusedItem;
            if (focused != null && focused.Commands.Contains(c))
            {
                DispatchItemCommand(focused, c);
                return;
            }
            base.DispatchCommand(c);
        }

        private void DispatchItemCommand(Item item, Command c)
        {
            var listener = item.CommandListener;
            if (listener != null) listener.CommandAction(c, item);
        }

        protected internal override void OnPointerPressed(int x, int y)
        {
            _pointerDownX = x;
            _pointerDownY = y;
            _dragStartScroll = _scroll;
            _dragging = false;
            _pointerItem = null;

            int contentY = y + _scroll;
            foreach (Placed p in Layout())
            {
                if (x >= p.X && x < p.X + p.W && contentY >= p.Y && contentY < p.Y + p.H)
                {
                    _pointerItem = p.Item;
                    _pointerItemX = p.X;
                    _pointerItemY = p.Y;
                    _pointerItemW = p.W;
                    var ci = p.Item as CustomItem;
                    if (ci != null && contentY >= p.Y + p.Item.LabelHeight)
                        ci.DispatchPointerPressed(x - p.X, contentY - (p.Y + p.Item.LabelHeight));
                    break;
                }
            }
        }

        protected internal override void OnPointerDragged(int x, int y)
        {
            var ci = _pointerItem as CustomItem;
            if (ci != null)
            {
                ci.DispatchPointerDragged(x - _pointerItemX, (y + _scroll) - (_pointerItemY + _pointerItem.LabelHeight));
                return;
            }
            var gauge = _pointerItem as Gauge;
            if (gauge != null && gauge.Interactive && Math.Abs(x - _pointerDownX) > Math.Abs(y - _pointerDownY) && Math.Abs(x - _pointerDownX) > 4)
            {
                _dragging = true;
                gauge.HandleTap(x - _pointerItemX, 0, _pointerItemW);
                return;
            }
            if (!_dragging && Math.Abs(y - _pointerDownY) > 4) _dragging = true;
            if (_dragging)
            {
                _scroll = _dragStartScroll - (y - _pointerDownY);
                ClampScroll(Layout());
                Repaint();
            }
        }

        protected internal override void OnPointerReleased(int x, int y)
        {
            var ci = _pointerItem as CustomItem;
            if (ci != null)
            {
                ci.DispatchPointerReleased(x - _pointerItemX, (y + _scroll) - (_pointerItemY + _pointerItem.LabelHeight));
                _pointerItem = null;
                return;
            }
            if (_dragging)
            {
                _dragging = false;
                _pointerItem = null;
                return;
            }
            _pointerItem = null;

            System.Collections.Generic.List<Placed> placed = Layout();
            int contentY = y + _scroll;
            foreach (Placed p in placed)
            {
                if (x < p.X || x >= p.X + p.W || contentY < p.Y || contentY >= p.Y + p.H) continue;
                int localX = x - p.X;
                int localBodyY = contentY - (p.Y + p.Item.LabelHeight);
                if (p.Item.Interactive)
                {
                    int idx = _items.IndexOf(p.Item);
                    if (idx >= 0) SetFocusIndex(idx);
                    p.Item.HandleTap(localX, localBodyY, p.W);
                    var tf = p.Item as TextField;
                    if (tf != null && tf.IsEditable) RequestTextInput(tf);
                    else DismissTextInput();
                    if (p.Item.DefaultCommand != null && !(p.Item is TextField) && !(p.Item is ChoiceGroup) && !(p.Item is Gauge) && !(p.Item is DateField))
                        DispatchItemCommand(p.Item, p.Item.DefaultCommand);
                    EnsureFocusVisible(placed);
                    Repaint();
                }
                else
                {
                    DismissTextInput();
                    if (p.Item.DefaultCommand != null)
                        DispatchItemCommand(p.Item, p.Item.DefaultCommand);
                }
                return;
            }
            DismissTextInput();
        }

        protected internal override void Paint(Graphics g)
        {
            System.Collections.Generic.List<Placed> placed = Layout();
            ClampScroll(placed);
            foreach (Placed p in placed)
            {
                int y = p.Y - _scroll;
                if (y + p.H <= 0 || y >= Height) continue;
                bool focused = _focus >= 0 && p.Item == _items[_focus];
                g.Translate(p.X, 0);
                p.Item.PaintAt(g, y, p.W, focused);
                g.Translate(-p.X, 0);
            }
        }

    }
}
