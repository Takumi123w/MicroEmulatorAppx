// Custom in-app on-screen keyboard for J2ME TextField and TextBox input.
// Avoids relying on the system InputPane so touch typing works reliably on Windows 10 Mobile and Desktop.
using System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using MicroEmu.Lcdui;

namespace LumiaApp
{
    internal sealed class SoftKeyboard
    {
        private enum Mode
        {
            Letters,
            Symbols,
            Numeric
        }

        private readonly Grid _root;
        private readonly Action<char> _onChar;
        private readonly Action _onBackspace;
        private readonly Action<int> _onMoveCaret;
        private readonly Action _onEnter;
        private readonly Action _onClose;

        private Mode _mode = Mode.Letters;
        private bool _shift;
        private int _constraints;
        private bool _multiLine;

        private static readonly Brush BgPanel = new SolidColorBrush(Color.FromArgb(255, 22, 22, 22));
        private static readonly Brush BgKey = new SolidColorBrush(Color.FromArgb(255, 52, 52, 52));
        private static readonly Brush BgSpecial = new SolidColorBrush(Color.FromArgb(255, 36, 36, 36));
        private static readonly Brush BgAccent = new SolidColorBrush(Color.FromArgb(255, 0, 120, 215));
        private static readonly Brush FgText = new SolidColorBrush(Colors.White);

        public SoftKeyboard(
            Action<char> onChar,
            Action onBackspace,
            Action<int> onMoveCaret,
            Action onEnter,
            Action onClose)
        {
            _onChar = onChar;
            _onBackspace = onBackspace;
            _onMoveCaret = onMoveCaret;
            _onEnter = onEnter;
            _onClose = onClose;

            _root = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = BgPanel,
                Padding = new Thickness(2, 4, 2, 4),
                Margin = new Thickness(0, 4, 0, 0)
            };
            Rebuild();
        }

        public UIElement Root { get { return _root; } }

        public void SetConstraints(int constraints, bool multiLine)
        {
            _constraints = constraints;
            _multiLine = multiLine;
            int mask = constraints & TextField.CONSTRAINT_MASK;
            if (mask == TextField.NUMERIC || mask == TextField.DECIMAL || mask == TextField.PHONENUMBER)
                _mode = Mode.Numeric;
            else
                _mode = Mode.Letters;
            _shift = (constraints & TextField.INITIAL_CAPS_WORD) != 0 || (constraints & TextField.INITIAL_CAPS_SENTENCE) != 0;
            Rebuild();
        }

        private void Rebuild()
        {
            _root.Children.Clear();
            _root.RowDefinitions.Clear();

            if (_mode == Mode.Numeric)
            {
                BuildNumeric();
                return;
            }
            if (_mode == Mode.Symbols)
            {
                BuildSymbols();
                return;
            }
            BuildLetters();
        }

        private void BuildNumeric()
        {
            int mask = _constraints & TextField.CONSTRAINT_MASK;
            string extraLeft = mask == TextField.PHONENUMBER ? "*" : (mask == TextField.DECIMAL ? "." : "");
            string extraRight = mask == TextField.PHONENUMBER ? "#" : (mask == TextField.DECIMAL ? "-" : "");
            bool canSwitchLetters = mask != TextField.NUMERIC && mask != TextField.DECIMAL && mask != TextField.PHONENUMBER;

            AddRow(new[] { "1", "2", "3" }, 38);
            AddRow(new[] { "4", "5", "6" }, 38);
            AddRow(new[] { "7", "8", "9" }, 38);

            var r4 = NewRowGrid();
            if (!string.IsNullOrEmpty(extraLeft))
                AddGridBtn(r4, extraLeft, () => EmitChar(extraLeft[0]), BgSpecial, 38);
            else if (mask == TextField.PHONENUMBER)
                AddGridBtn(r4, "+", () => EmitChar('+'), BgSpecial, 38);
            else
                AddGridBtn(r4, "◀", () => _onMoveCaret(-1), BgSpecial, 38);

            AddGridBtn(r4, "0", () => EmitChar('0'), BgKey, 38);

            if (!string.IsNullOrEmpty(extraRight))
                AddGridBtn(r4, extraRight, () => EmitChar(extraRight[0]), BgSpecial, 38);
            else
                AddGridBtn(r4, "▶", () => _onMoveCaret(1), BgSpecial, 38);
            AppendRow(r4);

            var r5 = NewRowGrid();
            if (canSwitchLetters)
                AddGridBtn(r5, "ABC", () => { _mode = Mode.Letters; Rebuild(); }, BgSpecial, 36);
            else if (mask == TextField.PHONENUMBER)
                AddGridBtn(r5, "+", () => EmitChar('+'), BgSpecial, 36);
            else
                AddGridBtn(r5, "◀", () => _onMoveCaret(-1), BgSpecial, 36);

            AddGridBtn(r5, "⌫", () => _onBackspace(), BgSpecial, 36);
            AddGridBtn(r5, "Done", () => _onClose(), BgAccent, 36);
            AppendRow(r5);
        }

        private void BuildLetters()
        {
            AddCharRow("1234567890", 32);
            AddCharRow(_shift ? "QWERTYUIOP" : "qwertyuiop", 34);

            var r3 = NewRowGrid();
            string row3 = _shift ? "ASDFGHJKL" : "asdfghjkl";
            foreach (char ch in row3)
            {
                char c = ch;
                AddGridBtn(r3, c.ToString(), () => { EmitChar(c); if (_shift) { _shift = false; Rebuild(); } }, BgKey, 34);
            }
            AppendRow(r3);

            var r4 = NewRowGrid();
            AddGridBtn(r4, "⇧", () => { _shift = !_shift; Rebuild(); }, _shift ? BgAccent : BgSpecial, 34, 1.3);
            string row4 = _shift ? "ZXCVBNM" : "zxcvbnm";
            foreach (char ch in row4)
            {
                char c = ch;
                AddGridBtn(r4, c.ToString(), () => { EmitChar(c); if (_shift) { _shift = false; Rebuild(); } }, BgKey, 34);
            }
            AddGridBtn(r4, "⌫", () => _onBackspace(), BgSpecial, 34, 1.3);
            AppendRow(r4);

            BuildBottomBar();
        }

        private void BuildSymbols()
        {
            AddCharRow("1234567890", 32);
            AddCharRow("@#$_&-+()/", 34);
            AddCharRow("*\"':;!?,.\\", 34);

            var r4 = NewRowGrid();
            AddGridBtn(r4, "ABC", () => { _mode = Mode.Letters; Rebuild(); }, BgSpecial, 34, 1.4);
            foreach (char ch in "=~[]{}<>")
            {
                char c = ch;
                AddGridBtn(r4, c.ToString(), () => EmitChar(c), BgKey, 34);
            }
            AddGridBtn(r4, "⌫", () => _onBackspace(), BgSpecial, 34, 1.4);
            AppendRow(r4);

            BuildBottomBar();
        }

        private void BuildBottomBar()
        {
            var r = NewRowGrid();
            if (_mode == Mode.Symbols)
                AddGridBtn(r, "ABC", () => { _mode = Mode.Letters; Rebuild(); }, BgSpecial, 34, 1.3);
            else
                AddGridBtn(r, "?123", () => { _mode = Mode.Symbols; Rebuild(); }, BgSpecial, 34, 1.3);

            AddGridBtn(r, "◀", () => _onMoveCaret(-1), BgSpecial, 34, 0.8);
            AddGridBtn(r, "Space", () => EmitChar(' '), BgKey, 34, 2.8);
            AddGridBtn(r, ".", () => EmitChar('.'), BgKey, 34, 0.8);
            AddGridBtn(r, "▶", () => _onMoveCaret(1), BgSpecial, 34, 0.8);
            if (_multiLine)
                AddGridBtn(r, "↵", () => _onEnter(), BgSpecial, 34, 1.0);
            AddGridBtn(r, "Done", () => _onClose(), BgAccent, 34, 1.3);
            AppendRow(r);
        }

        private void AddCharRow(string chars, double height)
        {
            var g = NewRowGrid();
            foreach (char ch in chars)
            {
                char c = ch;
                AddGridBtn(g, c.ToString(), () => EmitChar(c), BgKey, height);
            }
            AppendRow(g);
        }

        private void AddRow(string[] labels, double height)
        {
            var g = NewRowGrid();
            foreach (string lbl in labels)
            {
                string s = lbl;
                AddGridBtn(g, s, () => EmitChar(s[0]), BgKey, height);
            }
            AppendRow(g);
        }

        private void EmitChar(char c)
        {
            if (_onChar != null) _onChar(c);
        }

        private static Grid NewRowGrid()
        {
            return new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 1, 0, 1)
            };
        }

        private void AppendRow(Grid rowGrid)
        {
            int r = _root.RowDefinitions.Count;
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(rowGrid, r);
            _root.Children.Add(rowGrid);
        }

        private static void AddGridBtn(Grid rowGrid, string label, Action onClick, Brush bg, double height, double weight = 1.0)
        {
            int col = rowGrid.ColumnDefinitions.Count;
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(weight, GridUnitType.Star) });
            var btn = new Button
            {
                Content = label,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                MinWidth = 0,
                MinHeight = 0,
                Height = height,
                Margin = new Thickness(1.5, 0, 1.5, 0),
                Padding = new Thickness(0),
                FontSize = 13,
                Background = bg,
                Foreground = FgText,
                IsTabStop = false
            };
            btn.Click += (s, e) => { if (onClick != null) onClick(); };
            Grid.SetColumn(btn, col);
            rowGrid.Children.Add(btn);
        }
    }
}
