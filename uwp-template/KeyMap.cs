// Keyboard keymap: physical keys to MIDP key codes (see Lcdui/GameAction.cs). Keys not listed
// return 0 and are ignored by the page.
//   Arrows or W A S D  -> up, left, down, right
//   Enter              -> fire (select)
//   Q / F1             -> left soft key
//   E / F2 / Escape    -> right soft key
//   0-9 (top or numpad) -> keys 0-9
//   *                  -> *
//   # (the + key)      -> #
using Windows.System;
using MicroEmu.Lcdui;

namespace LumiaApp
{
    internal static class KeyMap
    {
        public static int Lookup(VirtualKey key)
        {
            switch (key)
            {
                case VirtualKey.Up:
                case VirtualKey.W: return GameAction.CODE_UP;
                case VirtualKey.Down:
                case VirtualKey.S: return GameAction.CODE_DOWN;
                case VirtualKey.Left:
                case VirtualKey.A: return GameAction.CODE_LEFT;
                case VirtualKey.Right:
                case VirtualKey.D: return GameAction.CODE_RIGHT;
                case VirtualKey.Enter: return GameAction.CODE_SELECT;
                case VirtualKey.Q:
                case VirtualKey.F1: return GameAction.CODE_SOFT1;
                case VirtualKey.E:
                case VirtualKey.F2:
                case VirtualKey.Escape: return GameAction.CODE_SOFT2;
                case VirtualKey.Multiply: return GameAction.KEY_STAR;
                case (VirtualKey)187: return GameAction.KEY_POUND; // '+' / '#' key on standard keyboards
            }
            if (key >= VirtualKey.Number0 && key <= VirtualKey.Number9) return (int)key;
            if (key >= VirtualKey.NumberPad0 && key <= VirtualKey.NumberPad9)
                return GameAction.KEY_NUM0 + ((int)key - (int)VirtualKey.NumberPad0);
            return 0;
        }
    }
}
