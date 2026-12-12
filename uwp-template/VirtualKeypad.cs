// On-screen phone keypad in the spirit of J2ME Loader: two soft keys, a D-pad with fire, and the
// 3x4 phone keys (1-9, *, 0, #). A key sends a press when touched and a release when the pointer
// lifts, is cancelled or leaves the key. Each key sends each transition once.
using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using MicroEmu.Lcdui;

namespace LumiaApp
{
    internal static class VirtualKeypad
    {
        private sealed class KeyTile
        {
            public int Code;
            public bool Down;
            public Action<int, bool> Send;

            public void Press()
            {
                if (Down) return;
                Down = true;
                Send(Code, true);
            }

            public void Release()
            {
                if (!Down) return;
                Down = false;
                Send(Code, false);
            }
        }

        public static StackPanel Build(Action<int, bool> sendKey)
        {
            var root = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 8, 0, 0)
            };

            var soft = new StackPanel { Orientation = Orientation.Horizontal };
            soft.Children.Add(Key("Soft 1", GameAction.CODE_SOFT1, sendKey, 112, 36));
            soft.Children.Add(Key("Soft 2", GameAction.CODE_SOFT2, sendKey, 112, 36));
            root.Children.Add(soft);

            var body = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            body.Children.Add(DPad(sendKey));
            body.Children.Add(PhonePad(sendKey));
            root.Children.Add(body);
            return root;
        }

        // Up, Left, Fire, Right and Down in a cross.
        private static Grid DPad(Action<int, bool> send)
        {
            var g = NewGrid(3, 3);
            Place(g, Key("▲", GameAction.CODE_UP, send, 56, 44), 0, 1);
            Place(g, Key("◀", GameAction.CODE_LEFT, send, 56, 44), 1, 0);
            Place(g, Key("OK", GameAction.CODE_SELECT, send, 56, 44), 1, 1);
            Place(g, Key("▶", GameAction.CODE_RIGHT, send, 56, 44), 1, 2);
            Place(g, Key("▼", GameAction.CODE_DOWN, send, 56, 44), 2, 1);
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
                Place(g, Key(labels[i], code, send, 56, 44), i / 3, i % 3);
            }
            return g;
        }

        private static Grid NewGrid(int rows, int cols)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 12, 0) };
            for (int r = 0; r < rows; r++) g.RowDefinitions.Add(new RowDefinition());
            for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition());
            return g;
        }

        private static void Place(Grid g, Button b, int row, int col)
        {
            Grid.SetRow(b, row);
            Grid.SetColumn(b, col);
            g.Children.Add(b);
        }

        private static Button Key(string label, int code, Action<int, bool> send, double width, double height)
        {
            var tile = new KeyTile { Code = code, Send = send };
            var b = new Button
            {
                Content = label,
                Width = width,
                Height = height,
                Margin = new Thickness(3),
                Padding = new Thickness(0),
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
