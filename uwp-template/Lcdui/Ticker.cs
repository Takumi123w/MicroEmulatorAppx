// Port of javax.microedition.lcdui.Ticker: a line of text that scrolls across the top of a screen.
// The display moves it along when the host calls Display.Tick.
using System;

namespace MicroEmu.Lcdui
{
    public class Ticker
    {
        private const int Gap = 32; // blank space between repeats of the text, in pixels

        private string _text;
        private int _offset;

        public Ticker(string str)
        {
            SetString(str);
        }

        public string GetString() { return _text; }

        public void SetString(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            _text = str;
            _offset = 0;
        }

        // Distance between two copies of the text, in pixels. Always positive.
        internal int Period { get { return Font.DefaultFont.StringWidth(_text) + Gap; } }

        internal int Offset { get { return _offset; } }

        internal void Advance(int pixels)
        {
            int period = Period;
            _offset = (_offset + pixels) % period;
        }
    }
}
