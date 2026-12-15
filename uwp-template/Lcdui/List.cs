// Port of javax.microedition.lcdui.List: a choice screen. UP and DOWN move the focus. FIRE toggles
// a MULTIPLE item or selects an EXCLUSIVE item; on an IMPLICIT list it selects and fires
// SELECT_COMMAND to the CommandListener.
using System;

namespace MicroEmu.Lcdui
{
    public class List : Screen, IChoice
    {
        public const int IMPLICIT = ChoiceType.IMPLICIT;
        public const int EXCLUSIVE = ChoiceType.EXCLUSIVE;
        public const int MULTIPLE = ChoiceType.MULTIPLE;

        public static readonly Command SELECT_COMMAND = new Command("", Command.SCREEN, 0);

        private const int RowPadding = 4;

        private sealed class Element
        {
            public string Text;
            public Image Image;
            public Font Font;
            public bool Selected;
        }

        private readonly System.Collections.Generic.List<Element> _elements = new System.Collections.Generic.List<Element>();
        private readonly int _type;
        private int _focus;
        private int _scroll;
        private int _pointerDownY;
        private int _dragStartScroll;
        private bool _dragging;
        private int _fitPolicy = FitPolicy.TEXT_WRAP_DEFAULT;

        public List(string title, int listType) : base(title)
        {
            if (listType != IMPLICIT && listType != EXCLUSIVE && listType != MULTIPLE)
                throw new ArgumentException("bad list type");
            _type = listType;
        }

        public List(string title, int listType, string[] stringElements, Image[] imageElements) : this(title, listType)
        {
            if (stringElements == null) return;
            for (int i = 0; i < stringElements.Length; i++)
                Append(stringElements[i], imageElements != null && i < imageElements.Length ? imageElements[i] : null);
        }

        public int GetListType() { return _type; }

        public int Size() { return _elements.Count; }

        public int Append(string stringPart, Image imagePart)
        {
            Insert(_elements.Count, stringPart, imagePart);
            return _elements.Count - 1;
        }

        public void Insert(int elementNum, string stringPart, Image imagePart)
        {
            if (stringPart == null) throw new ArgumentNullException("stringPart");
            if (elementNum < 0 || elementNum > _elements.Count) throw new ArgumentOutOfRangeException("elementNum");
            _elements.Insert(elementNum, new Element { Text = stringPart, Image = imagePart });
            Repaint();
        }

        public void Delete(int elementNum)
        {
            CheckIndex(elementNum);
            _elements.RemoveAt(elementNum);
            if (_focus >= _elements.Count) _focus = Math.Max(0, _elements.Count - 1);
            Repaint();
        }

        public void DeleteAll()
        {
            _elements.Clear();
            _focus = 0;
            Repaint();
        }

        public void Set(int elementNum, string stringPart, Image imagePart)
        {
            CheckIndex(elementNum);
            if (stringPart == null) throw new ArgumentNullException("stringPart");
            Element e = _elements[elementNum];
            e.Text = stringPart;
            e.Image = imagePart;
            Repaint();
        }

        public string GetString(int elementNum)
        {
            CheckIndex(elementNum);
            return _elements[elementNum].Text;
        }

        public Image GetImage(int elementNum)
        {
            CheckIndex(elementNum);
            return _elements[elementNum].Image;
        }

        public Font GetFont(int elementNum)
        {
            CheckIndex(elementNum);
            return _elements[elementNum].Font ?? Font.DefaultFont;
        }

        public void SetFont(int elementNum, Font font)
        {
            CheckIndex(elementNum);
            _elements[elementNum].Font = font;
            Repaint();
        }

        public int GetFitPolicy() { return _fitPolicy; }

        public void SetFitPolicy(int fitPolicy)
        {
            if (fitPolicy < FitPolicy.TEXT_WRAP_DEFAULT || fitPolicy > FitPolicy.TEXT_WRAP_OFF)
                throw new ArgumentException("bad fit policy");
            _fitPolicy = fitPolicy;
            Repaint();
        }

        public bool IsSelected(int elementNum)
        {
            CheckIndex(elementNum);
            return _elements[elementNum].Selected;
        }

        public void SetSelectedIndex(int elementNum, bool selected)
        {
            CheckIndex(elementNum);
            if (selected && _type != MULTIPLE)
                foreach (Element e in _elements) e.Selected = false;
            _elements[elementNum].Selected = selected;
            Repaint();
        }

        // Index of the selected item for IMPLICIT and EXCLUSIVE lists, or -1 when none is selected.
        public int GetSelectedIndex()
        {
            if (_type == MULTIPLE) throw new InvalidOperationException("MULTIPLE lists have no single selection");
            for (int i = 0; i < _elements.Count; i++)
                if (_elements[i].Selected) return i;
            return -1;
        }

        // Fills flags (one entry per item) and returns how many items are selected.
        public int GetSelectedFlags(bool[] selectedArray_return)
        {
            if (selectedArray_return == null || selectedArray_return.Length < _elements.Count)
                throw new ArgumentException("array too short");
            int count = 0;
            for (int i = 0; i < _elements.Count; i++)
            {
                selectedArray_return[i] = _elements[i].Selected;
                if (selectedArray_return[i]) count++;
            }
            return count;
        }

        public void SetSelectedFlags(bool[] selectedArray)
        {
            if (selectedArray == null || selectedArray.Length < _elements.Count)
                throw new ArgumentException("array too short");
            for (int i = 0; i < _elements.Count; i++) _elements[i].Selected = selectedArray[i];
            Repaint();
        }

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= _elements.Count) throw new IndexOutOfRangeException("elementNum");
        }

        private int RowHeight(Element e)
        {
            int textH = (e.Font ?? Font.DefaultFont).Height;
            int imgH = e.Image != null ? e.Image.Height : 0;
            return Math.Max(textH, imgH) + RowPadding;
        }

        private int ContentHeight()
        {
            int h = 0;
            foreach (Element e in _elements) h += RowHeight(e);
            return h;
        }

        private void ClampScroll()
        {
            int max = Math.Max(0, ContentHeight() - Height);
            _scroll = Math.Max(0, Math.Min(max, _scroll));
        }

        private void EnsureFocusVisible()
        {
            if (_elements.Count == 0 || _focus < 0 || _focus >= _elements.Count) return;
            int y = 0;
            for (int i = 0; i < _focus; i++) y += RowHeight(_elements[i]);
            int h = RowHeight(_elements[_focus]);
            if (y < _scroll) _scroll = y;
            else if (y + h > _scroll + Height) _scroll = y + h - Height;
            ClampScroll();
        }

        internal override bool HandleKey(int keyCode)
        {
            int ga = GameAction.FromKeyCode(keyCode);
            if (ga == GameAction.UP)
            {
                if (_focus > 0) _focus--;
                EnsureFocusVisible();
            }
            else if (ga == GameAction.DOWN)
            {
                if (_focus < _elements.Count - 1) _focus++;
                EnsureFocusVisible();
            }
            else if (ga == GameAction.FIRE)
            {
                if (_elements.Count == 0) return true;
                if (_type == MULTIPLE) _elements[_focus].Selected = !_elements[_focus].Selected;
                else SetSelectedIndex(_focus, true);
                if (_type == IMPLICIT) DispatchCommand(SELECT_COMMAND);
            }
            else return false;
            Repaint();
            return true;
        }

        protected internal override void OnPointerPressed(int x, int y)
        {
            _pointerDownY = y;
            _dragStartScroll = _scroll;
            _dragging = false;
        }

        protected internal override void OnPointerDragged(int x, int y)
        {
            if (!_dragging && Math.Abs(y - _pointerDownY) > 4) _dragging = true;
            if (_dragging)
            {
                _scroll = _dragStartScroll - (y - _pointerDownY);
                ClampScroll();
                Repaint();
            }
        }

        protected internal override void OnPointerReleased(int x, int y)
        {
            if (_dragging)
            {
                _dragging = false;
                return;
            }
            int contentY = y + _scroll;
            int top = 0;
            for (int i = 0; i < _elements.Count; i++)
            {
                int rh = RowHeight(_elements[i]);
                if (contentY >= top && contentY < top + rh)
                {
                    _focus = i;
                    if (_type == MULTIPLE) _elements[i].Selected = !_elements[i].Selected;
                    else SetSelectedIndex(i, true);
                    if (_type == IMPLICIT) DispatchCommand(SELECT_COMMAND);
                    Repaint();
                    return;
                }
                top += rh;
            }
        }

        protected internal override void Paint(Graphics g)
        {
            ClampScroll();
            int y = -_scroll;
            for (int i = 0; i < _elements.Count; i++)
            {
                Element e = _elements[i];
                int rowH = RowHeight(e);
                if (y + rowH > 0 && y < Height)
                    PaintRow(g, e, i == _focus, y, rowH);
                y += rowH;
            }
        }

        private void PaintRow(Graphics g, Element e, bool focused, int y, int rowH)
        {
            g.SetColor(unchecked((int)(focused ? 0xFF3399FF : 0xFFFFFFFF)));
            g.FillRect(0, y, Width, rowH);
            g.SetColor(unchecked((int)(focused ? 0xFFFFFFFF : 0xFF000000)));

            int x = 4;
            if (_type != IMPLICIT)
            {
                string mark;
                if (_type == MULTIPLE) mark = e.Selected ? "[x]" : "[ ]";
                else mark = e.Selected ? "(*)" : "( )";
                Font markFont = Font.DefaultFont;
                g.SetFont(markFont);
                g.DrawString(mark, x, y + RowPadding / 2, Graphics.LEFT | Graphics.TOP);
                x += markFont.StringWidth(mark) + 4;
            }
            if (e.Image != null)
            {
                g.DrawImage(e.Image, x, y + RowPadding / 2, Graphics.LEFT | Graphics.TOP);
                x += e.Image.Width + 4;
            }
            Font font = e.Font ?? Font.DefaultFont;
            g.SetFont(font);
            int maxW = Width - x - 4;
            string text = _fitPolicy == FitPolicy.TEXT_WRAP_ON ? e.Text : FitLabel(e.Text, font, maxW);
            g.DrawString(text, x, y + RowPadding / 2, Graphics.LEFT | Graphics.TOP);
        }
    }
}
