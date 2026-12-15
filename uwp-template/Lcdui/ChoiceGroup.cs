// Port of javax.microedition.lcdui.ChoiceGroup: a set of choices in a Form. EXCLUSIVE shows radio
// marks, MULTIPLE shows check marks, POPUP shows the selected choice and opens on FIRE. UP and DOWN
// move between the choices while the group has the focus; FIRE selects or toggles the focused one.
using System;

namespace MicroEmu.Lcdui
{
    public class ChoiceGroup : Item, IChoice
    {
        public const int EXCLUSIVE = ChoiceType.EXCLUSIVE;
        public const int MULTIPLE = ChoiceType.MULTIPLE;
        public const int IMPLICIT = ChoiceType.IMPLICIT;
        public const int POPUP = ChoiceType.POPUP;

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
        private int _fitPolicy = FitPolicy.TEXT_WRAP_DEFAULT;
        private int _focus;
        private bool _focused;
        private bool _popupOpen;

        public ChoiceGroup(string label, int choiceType) : base(label)
        {
            if (choiceType != EXCLUSIVE && choiceType != MULTIPLE && choiceType != POPUP)
                throw new ArgumentException("bad choice type");
            _type = choiceType;
        }

        public ChoiceGroup(string label, int choiceType, string[] stringElements, Image[] imageElements) : this(label, choiceType)
        {
            if (stringElements == null) return;
            for (int i = 0; i < stringElements.Length; i++)
                Append(stringElements[i], imageElements != null && i < imageElements.Length ? imageElements[i] : null);
        }

        public int GetChoiceType() { return _type; }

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
            Changed();
        }

        public void Delete(int elementNum)
        {
            CheckIndex(elementNum);
            _elements.RemoveAt(elementNum);
            if (_focus >= _elements.Count) _focus = Math.Max(0, _elements.Count - 1);
            Changed();
        }

        public void DeleteAll()
        {
            _elements.Clear();
            _focus = 0;
            Changed();
        }

        public void Set(int elementNum, string stringPart, Image imagePart)
        {
            CheckIndex(elementNum);
            if (stringPart == null) throw new ArgumentNullException("stringPart");
            _elements[elementNum].Text = stringPart;
            _elements[elementNum].Image = imagePart;
            Changed();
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
            Changed();
        }

        public int GetFitPolicy() { return _fitPolicy; }

        public void SetFitPolicy(int fitPolicy)
        {
            if (fitPolicy < FitPolicy.TEXT_WRAP_DEFAULT || fitPolicy > FitPolicy.TEXT_WRAP_OFF)
                throw new ArgumentException("bad fit policy");
            _fitPolicy = fitPolicy;
            Changed();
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
            Changed();
        }

        public int GetSelectedIndex()
        {
            if (_type == MULTIPLE) throw new InvalidOperationException("MULTIPLE groups have no single selection");
            for (int i = 0; i < _elements.Count; i++)
                if (_elements[i].Selected) return i;
            return -1;
        }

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
            Changed();
        }

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= _elements.Count) throw new IndexOutOfRangeException("elementNum");
        }

        private int RowHeight(Element e)
        {
            return Math.Max((e.Font ?? Font.DefaultFont).Height, e.Image != null ? e.Image.Height : 0) + RowPadding;
        }

        internal override bool Interactive { get { return true; } }

        internal override void SetFocused(bool focused)
        {
            _focused = focused;
            if (!focused) _popupOpen = false;
        }

        internal override void HandleTap(int localX, int localBodyY, int width)
        {
            if (_elements.Count == 0) return;
            if (_type == POPUP && !_popupOpen)
            {
                _popupOpen = true;
                Changed();
                return;
            }
            int rowTop = 0;
            for (int i = 0; i < _elements.Count; i++)
            {
                int rh = RowHeight(_elements[i]);
                if (localBodyY >= rowTop && localBodyY < rowTop + rh)
                {
                    _focus = i;
                    if (_type == MULTIPLE) _elements[i].Selected = !_elements[i].Selected;
                    else SetSelectedIndex(i, true);
                    if (_type == POPUP) _popupOpen = false;
                    NotifyStateChanged();
                    Changed();
                    return;
                }
                rowTop += rh;
            }
        }

        internal override bool HandleKey(int keyCode)
        {
            int ga = GameAction.FromKeyCode(keyCode);
            if (_elements.Count == 0) return false;
            if (_type == POPUP && !_popupOpen)
            {
                if (ga == GameAction.FIRE)
                {
                    _popupOpen = true;
                    Changed();
                    return true;
                }
                return false;
            }
            if (ga == GameAction.UP)
            {
                if (_focus == 0) return false;
                _focus--;
            }
            else if (ga == GameAction.DOWN)
            {
                if (_focus >= _elements.Count - 1) return false;
                _focus++;
            }
            else if (ga == GameAction.FIRE)
            {
                if (_type == MULTIPLE) _elements[_focus].Selected = !_elements[_focus].Selected;
                else SetSelectedIndex(_focus, true);
                if (_type == POPUP) _popupOpen = false;
                NotifyStateChanged();
                return true;
            }
            else return false;
            Changed();
            return true;
        }

        internal override int BodyHeight(int width)
        {
            if (_type == POPUP && !_popupOpen)
            {
                int sel = FirstSelected();
                return sel < 0 ? RowHeight(new Element { Text = "" }) : RowHeight(_elements[sel]);
            }
            int h = 0;
            foreach (Element e in _elements) h += RowHeight(e);
            return h;
        }

        private int FirstSelected()
        {
            for (int i = 0; i < _elements.Count; i++)
                if (_elements[i].Selected) return i;
            return -1;
        }

        internal override void PaintBody(Graphics g, int y, int width, bool focused)
        {
            if (_type == POPUP && !_popupOpen)
            {
                int sel = FirstSelected();
                string text = sel < 0 ? "" : _elements[sel].Text;
                PaintRow(g, y, width, RowHeight(new Element()), text, null, false, true, focused);
                return;
            }
            int row = y;
            for (int i = 0; i < _elements.Count; i++)
            {
                Element e = _elements[i];
                int rowH = RowHeight(e);
                PaintRow(g, row, width, rowH, e.Text, e.Image, e.Selected, false, focused && i == _focus);
                row += rowH;
            }
        }

        private void PaintRow(Graphics g, int y, int width, int rowH, string text, Image image, bool selected,
                              bool popup, bool highlighted)
        {
            if (highlighted)
            {
                g.SetColor(unchecked((int)0xFFCCE5FF));
                g.FillRect(0, y, width, rowH);
            }
            g.SetColor(unchecked((int)0xFF000000));
            int x = 2;
            if (!popup && _type != IMPLICIT)
            {
                string mark = _type == MULTIPLE ? (selected ? "[x]" : "[ ]") : (selected ? "(*)" : "( )");
                g.SetFont(Font.DefaultFont);
                g.DrawString(mark, x, y + RowPadding / 2, Graphics.LEFT | Graphics.TOP);
                x += Font.DefaultFont.StringWidth(mark) + 4;
            }
            if (image != null)
            {
                g.DrawImage(image, x, y + RowPadding / 2, Graphics.LEFT | Graphics.TOP);
                x += image.Width + 4;
            }
            Font font = Font.DefaultFont;
            g.SetFont(font);
            string shown = popup ? text + " v" : text;
            g.DrawString(FitLabel(shown, font, width - x - 2), x, y + RowPadding / 2, Graphics.LEFT | Graphics.TOP);
        }
    }
}
