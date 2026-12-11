// Port of javax.microedition.lcdui.Spacer: empty space in a Form, at least minWidth x minHeight.
using System;

namespace MicroEmu.Lcdui
{
    public class Spacer : Item
    {
        private int _minWidth;
        private int _minHeight;

        public Spacer(int minWidth, int minHeight) : base(null)
        {
            SetMinimumSize(minWidth, minHeight);
        }

        public void SetMinimumSize(int minWidth, int minHeight)
        {
            if (minWidth < 0 || minHeight < 0) throw new ArgumentException("negative size");
            _minWidth = minWidth;
            _minHeight = minHeight;
            Changed();
        }

        // A spacer has no label (MIDP).
        public new void SetLabel(string label)
        {
            if (label != null) throw new InvalidOperationException("a Spacer has no label");
        }

        internal override int MinimumWidth() { return _minWidth; }

        internal override int MinimumHeight() { return _minHeight; }

        internal override int BodyHeight(int width) { return _minHeight; }

        internal override void PaintBody(Graphics g, int y, int width, bool focused) { }
    }
}
