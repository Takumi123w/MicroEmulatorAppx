// On-screen phone keypad in the spirit of J2ME Loader: two soft keys, a D-pad with fire, and the
// 3x4 phone keys (1-9, *, 0, #). A key sends a press when touched and a release when the pointer
// lifts, is cancelled or leaves the key. Each key sends each transition once.
using System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using MicroEmu.Lcdui;

namespace LumiaApp
{
    internal static class VirtualKeypad
    {
        private sealed class KeyTile
        {
            public int[] Codes;
            public bool Down;
            public Action<int, bool> Send;

            public void Press()
            {
                if (Down) return;
                Down = true;
                foreach (int c in Codes) Send(c, true);
            }

            public void Release()
            {
                if (!Down) return;
                Down = false;
                foreach (int c in Codes) Send(c, false);
            }
        }

        public static Grid Build(Action<int, bool> sendKey)
        {
            var root = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 4, 0, 0)
            };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var soft = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
            soft.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            soft.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var s1 = Key("Soft 1", GameAction.CODE_SOFT1, sendKey, 32);
            var s2 = Key("Soft 2", GameAction.CODE_SOFT2, sendKey, 32);
            Grid.SetColumn(s1, 0);
            Grid.SetColumn(s2, 1);
            soft.Children.Add(s1);
            soft.Children.Add(s2);
            Grid.SetRow(soft, 0);
            root.Children.Add(soft);

            var body = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 4, 0, 0)
            };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var num = PhonePad(sendKey);
            num.Margin = new Thickness(0, 0, 4, 0);
            Grid.SetColumn(num, 0);
            body.Children.Add(num);

            var dpad = DPad(sendKey);
            dpad.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(dpad, 1);
            body.Children.Add(dpad);

            Grid.SetRow(body, 1);
            root.Children.Add(body);
            return root;
        }

        // 8-way D-pad (cardinals + diagonals) with OK in the center.
        private static Grid DPad(Action<int, bool> send)
        {
            var g = NewGrid(3, 3);
            Place(g, Key("↖", new[] { GameAction.CODE_UP, GameAction.CODE_LEFT }, send, 42), 0, 0);
            Place(g, Key("▲", GameAction.CODE_UP, send, 42), 0, 1);
            Place(g, Key("↗", new[] { GameAction.CODE_UP, GameAction.CODE_RIGHT }, send, 42), 0, 2);
            Place(g, Key("◀", GameAction.CODE_LEFT, send, 42), 1, 0);
            Place(g, Key("OK", GameAction.CODE_SELECT, send, 42), 1, 1);
            Place(g, Key("▶", GameAction.CODE_RIGHT, send, 42), 1, 2);
            Place(g, Key("↙", new[] { GameAction.CODE_DOWN, GameAction.CODE_LEFT }, send, 42), 2, 0);
            Place(g, Key("▼", GameAction.CODE_DOWN, send, 42), 2, 1);
            Place(g, Key("↘", new[] { GameAction.CODE_DOWN, GameAction.CODE_RIGHT }, send, 42), 2, 2);
            return g;
        }

        // 1 2 3 / 4 5 6 / 7 8 9 / * 0 #
        private static Grid PhonePad(Action<int, bool> send)
        {
            var g = NewGrid(4, 3);
            string[] labels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "*", "0", "#" };
            for (int i = 0; i < labels.Length; i++)
            {
                int code;
                if (labels[i] == "*") code = GameAction.KEY_STAR;
                else if (labels[i] == "#") code = GameAction.KEY_POUND;
                else code = GameAction.KEY_NUM0 + (labels[i][0] - '0');
                Place(g, Key(labels[i], code, send, 31), i / 3, i % 3);
            }
            return g;
        }

        private static Grid NewGrid(int rows, int cols)
        {
            var g = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
            for (int r = 0; r < rows; r++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            return g;
        }

        private static void Place(Grid g, Button b, int row, int col)
        {
            Grid.SetRow(b, row);
            Grid.SetColumn(b, col);
            g.Children.Add(b);
        }

        private static readonly Brush BgPad = new SolidColorBrush(Color.FromArgb(255, 45, 45, 48));
        private static readonly Brush BgSoft1 = new SolidColorBrush(Color.FromArgb(255, 27, 138, 61));
        private static readonly Brush BgSoft2 = new SolidColorBrush(Color.FromArgb(255, 196, 43, 28));
        private static readonly Brush BgOk = new SolidColorBrush(Color.FromArgb(255, 0, 108, 195));
        private static readonly Brush BorderPad = new SolidColorBrush(Color.FromArgb(255, 78, 78, 84));
        private static readonly Brush BorderSoft1 = new SolidColorBrush(Color.FromArgb(255, 46, 184, 88));
        private static readonly Brush BorderSoft2 = new SolidColorBrush(Color.FromArgb(255, 224, 83, 68));
        private static readonly Brush BorderOk = new SolidColorBrush(Color.FromArgb(255, 40, 148, 235));

        private static Button Key(string label, int code, Action<int, bool> send, double height)
        {
            return Key(label, new[] { code }, send, height);
        }

        private static Button Key(string label, int[] codes, Action<int, bool> send, double height)
        {
            var tile = new KeyTile { Codes = codes, Send = send };
            bool isOk = label == "OK";
            bool isSoft1 = label == "Soft 1";
            bool isSoft2 = label == "Soft 2";
            var b = new Button
            {
                Content = label,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                MinWidth = 0,
                MinHeight = 0,
                Height = height,
                Margin = new Thickness(2),
                Padding = new Thickness(0),
                FontSize = 14,
                Background = isOk ? BgOk : (isSoft1 ? BgSoft1 : (isSoft2 ? BgSoft2 : BgPad)),
                BorderBrush = isOk ? BorderOk : (isSoft1 ? BorderSoft1 : (isSoft2 ? BorderSoft2 : BorderPad)),
                BorderThickness = new Thickness(1),
                IsTabStop = false
            };
            // handledEventsToo: Button marks some pointer events handled, and the keypad still needs them.
            b.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((s, e) =>
            {
                b.CapturePointer(e.Pointer);
                tile.Press();
                e.Handled = true;
            }), true);
            b.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((s, e) =>
            {
                tile.Release();
                e.Handled = true;
            }), true);
            b.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler((s, e) => tile.Release()), true);
            b.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((s, e) => tile.Release()), true);
            return b;
        }
    }
}
