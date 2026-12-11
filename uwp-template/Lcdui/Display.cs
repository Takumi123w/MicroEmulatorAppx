// Port of javax.microedition.lcdui.Display (the current screen, key routing, repaint).
// Frame output: the host reads Frame (ARGB, ScreenWidth x ScreenHeight) after FrameReady
// and copies it into a WriteableBitmap.
using System;

namespace MicroEmu.Lcdui
{
    public class Display
    {
        private Displayable _current;
        private bool _repaintPending;

        public int[] Frame { get; private set; }

        // Raised on the thread that calls Render() when a new frame is ready.
        public event Action FrameReady;

        public Display()
        {
            Frame = new int[Displayable.ScreenWidth * Displayable.ScreenHeight];
        }

        public Displayable Current { get { return _current; } }

        public void SetCurrent(Displayable next)
        {
            if (_current == next) return;
            if (_current != null) _current.HideNotifyInternal();
            _current = next;
            if (next != null)
            {
                next.ShowNotifyInternal(this);
            }
            RequestRepaint();
        }

        public bool IsShown(Displayable d) { return _current == d; }

        internal void RequestRepaint()
        {
            _repaintPending = true;
        }

        // Paints the current screen into Frame if a repaint was requested.
        public void Render()
        {
            if (!_repaintPending || _current == null) return;
            _repaintPending = false;

            int w = Displayable.ScreenWidth;
            int h = Displayable.ScreenHeight;
            for (int i = 0; i < Frame.Length; i++) Frame[i] = unchecked((int)0xFFFFFFFF);

            var g = new Graphics(Frame, w, h);
            _current.Paint(g);

            var handler = FrameReady;
            if (handler != null) handler();
        }

        // Key input, routed to the current Canvas (the host calls these from its key events).
        public void KeyPressed(int keyCode)
        {
            var g = _current as GameCanvas;
            if (g != null) g.SetKeyState(keyCode, true);
            var c = _current as Canvas;
            if (c != null) c.DispatchKeyPressed(keyCode);
        }

        public void KeyReleased(int keyCode)
        {
            var g = _current as GameCanvas;
            if (g != null) g.SetKeyState(keyCode, false);
            var c = _current as Canvas;
            if (c != null) c.DispatchKeyReleased(keyCode);
        }

        public void KeyRepeated(int keyCode)
        {
            var c = _current as Canvas;
            if (c != null) c.DispatchKeyRepeated(keyCode);
        }

        public void PointerPressed(int x, int y)
        {
            var c = _current as Canvas;
            if (c != null) c.DispatchPointerPressed(x, y);
        }

        public void PointerReleased(int x, int y)
        {
            var c = _current as Canvas;
            if (c != null) c.DispatchPointerReleased(x, y);
        }

        public void PointerDragged(int x, int y)
        {
            var c = _current as Canvas;
            if (c != null) c.DispatchPointerDragged(x, y);
        }
    }
}
