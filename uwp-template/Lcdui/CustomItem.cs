// Port of javax.microedition.lcdui.CustomItem: an item whose content and input the subclass draws
// and handles. The Form calls the protected callbacks; the subclass supplies sizes and paint.
using System;

namespace MicroEmu.Lcdui
{
    public abstract class CustomItem : Item
    {
        protected CustomItem(string label) : base(label) { }

        protected abstract int GetMinContentWidth();

        protected abstract int GetMinContentHeight();

        protected abstract int GetPrefContentWidth(int height);

        protected abstract int GetPrefContentHeight(int width);

        protected abstract void Paint(Graphics g, int w, int h);

        protected virtual void SizeChanged(int w, int h) { }

        protected virtual bool Traverse(int dir, int viewportWidth, int viewportHeight, int[] visRect_inout)
        {
            return false;
        }

        protected virtual void HideNotify() { }

        protected virtual void ShowNotify() { }

        protected virtual void KeyPressed(int keyCode) { }

        protected virtual void KeyReleased(int keyCode) { }

        protected virtual void PointerPressed(int x, int y) { }

        protected virtual void PointerReleased(int x, int y) { }

        protected virtual void PointerDragged(int x, int y) { }

        protected void Repaint(int x, int y, int w, int h)
        {
            Changed();
        }

        protected void InvalidateSize()
        {
            Changed();
        }

        internal override int MinimumWidth() { return GetMinContentWidth(); }

        internal override int MinimumHeight() { return GetMinContentHeight(); }

        internal override bool Interactive { get { return true; } }

        internal override bool HandleKey(int keyCode)
        {
            KeyPressed(keyCode);
            return true;
        }

        internal void DispatchPointerPressed(int x, int y) { PointerPressed(x, y); }
        internal void DispatchPointerDragged(int x, int y) { PointerDragged(x, y); }
        internal void DispatchPointerReleased(int x, int y) { PointerReleased(x, y); }

        internal override int BodyHeight(int width)
        {
            int pref = GetPrefContentHeight(width);
            return Math.Max(pref, GetMinContentHeight());
        }

        internal override void PaintBody(Graphics g, int y, int width, bool focused)
        {
            int h = BodyHeight(width);
            int cx = g.ClipX, cy = g.ClipY, cw = g.ClipWidth, ch = g.ClipHeight;
            g.Translate(0, y);
            g.SetClip(0, 0, width, h);
            Paint(g, width, h);
            g.Translate(0, -y);
            g.SetClip(cx, cy, cw, ch);
        }
    }
}
