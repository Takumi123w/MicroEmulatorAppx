// Port of javax.microedition.lcdui.Display: the current screen, key and pointer routing, repaint,
// callSerially and alerts. Frame output: the host reads Frame (ARGB, ScreenWidth x ScreenHeight)
// after FrameReady and copies it into a WriteableBitmap. The host calls Tick from its timer.
using System;
using System.Collections.Generic;

namespace MicroEmu.Lcdui
{
    public class Display
    {
        // Ticker speed, in pixels per second.
        private const int TickerPixelsPerSecond = 40;

        private Displayable _current;
        private volatile bool _repaintPending;
        private int _renderQueued;
        private bool _paintedOnce;
        private long _tickerRemainder;
        private readonly Queue<Action> _serial = new Queue<Action>();
        private int[] _whiteFrame;

        public int[] Frame { get; private set; }

        // Raised when a repaint is requested. The host should call Render() soon (on its UI thread).
        public event Action RepaintRequested;

        // Raised on the thread that calls Render() when a new frame is ready.
        public event Action FrameReady;

        // Raised when a non-Canvas text input (TextField or TextBox) is tapped/activated.
        public event Action<object> TextInputRequested;

        // Raised when text input should be dismissed (e.g. screen changed or non-text area tapped).
        public event Action TextInputDismissed;

        internal void NotifyTextInputRequested(object target)
        {
            var handler = TextInputRequested;
            if (handler != null) handler(target);
        }

        internal void NotifyTextInputDismissed()
        {
            var handler = TextInputDismissed;
            if (handler != null) handler();
        }

        public Display()
        {
            Frame = new int[Displayable.ScreenWidth * Displayable.ScreenHeight];
        }

        public void Reset()
        {
            NotifyTextInputDismissed();
            if (_current != null) _current.HideNotifyInternal();
            _current = null;
            _repaintPending = false;
            _paintedOnce = false;
            _tickerRemainder = 0;
            _serial.Clear();
            _whiteFrame = null;
            Frame = new int[Displayable.ScreenWidth * Displayable.ScreenHeight];
        }

        public Displayable Current { get { return _current; } }

        public bool IsShown(Displayable d) { return _current == d; }

        public bool IsFullScreenMode { get { return _current != null && _current.IsFullScreenMode; } }

        public bool IsColor { get { return true; } }

        public int NumColors { get { return 1 << 24; } }

        public int NumAlphaLevels { get { return 256; } }

        public void SetCurrent(Displayable next)
        {
            if (_current == next) return;
            NotifyTextInputDismissed();
            if (_current != null) _current.HideNotifyInternal();
            _current = next;
            _paintedOnce = false;
            if (next != null) next.ShowNotifyInternal(this);
            RequestRepaint();
        }

        // MIDP setCurrentItem: shows the Form that owns the item (or nothing for a free item).
        public void SetCurrentItem(Item item)
        {
            SetCurrent(item == null ? null : (Displayable)item.Owner);
        }

        // Shows an alert for its timeout, then shows next (MIDP setCurrent(Alert, Displayable)).
        public void SetCurrent(Alert alert, Displayable next)
        {
            if (alert == null) throw new ArgumentNullException("alert");
            if (next == null) throw new ArgumentNullException("next");
            alert.Next = next;
            alert.ResetTimer();
            SetCurrent(alert);
        }

        // Runs action on the display's thread, during the next Tick. Calls are run in order.
        public void CallSerially(Action action)
        {
            if (action == null) throw new ArgumentNullException("action");
            _serial.Enqueue(action);
        }

        // Asks the host to render now instead of waiting for the next timer tick (up to 16 ms).
        // Coalesced: at most one render is queued until Render() runs.
        internal void RequestRepaint()
        {
            _repaintPending = true;
            var handler = RepaintRequested;
            if (handler != null && System.Threading.Interlocked.Exchange(ref _renderQueued, 1) == 0)
                handler();
        }

        // Runs queued calls, moves tickers and times out alerts. The host calls this from its timer
        // with the milliseconds since the last call.
        public void Tick(long ms)
        {
            while (_serial.Count > 0) _serial.Dequeue()();
            if (ms <= 0 || _current == null) return;

            var alert = _current as Alert;
            if (alert != null && alert.Next != null && alert.Advance(ms))
            {
                SetCurrent(alert.Next);
                return;
            }

            if (_current.Ticker != null)
            {
                _tickerRemainder += ms * TickerPixelsPerSecond;
                int pixels = (int)(_tickerRemainder / 1000);
                _tickerRemainder %= 1000;
                if (pixels > 0)
                {
                    _current.Ticker.Advance(pixels);
                    RequestRepaint();
                }
            }
        }

        private void ClearFrameWhite(int len)
        {
            if (_whiteFrame == null || _whiteFrame.Length != len)
            {
                _whiteFrame = new int[len];
                for (int i = 0; i < len; i++) _whiteFrame[i] = unchecked((int)0xFFFFFFFF);
            }
            Array.Copy(_whiteFrame, 0, Frame, 0, len);
        }

        // Paints the current screen into Frame if a repaint was requested: the content first, then
        // the title, ticker, soft keys and command menu on top.
        public void Render()
        {
            // Allow the next repaint request to queue another render.
            System.Threading.Interlocked.Exchange(ref _renderQueued, 0);
            if (!_repaintPending || _current == null) return;
            _repaintPending = false;

            int w = Displayable.ScreenWidth;
            int h = Displayable.ScreenHeight;
            if (Frame.Length != w * h)
            {
                Frame = new int[w * h];
                _paintedOnce = false;
            }

            int top = _current.ContentTop;
            var gc = _current as GameCanvas;
            if (gc != null && gc.ShowsFrontBuffer)
            {
                // A GameCanvas shows the last frame it flushed.
                int[] front = gc.FrontBuffer.Pixels;
                int rows = Math.Min(_current.Height, h - top);
                if (top == 0 && rows == h)
                {
                    // The front buffer fills the whole screen, so the white clear would
                    // only be overwritten immediately. The decoration pass is a no-op here.
                    Array.Copy(front, 0, Frame, 0, w * h);
                }
                else
                {
                    ClearFrameWhite(Frame.Length);
                    for (int r = 0; r < rows; r++)
                        Array.Copy(front, r * w, Frame, (top + r) * w, w);
                }
                _paintedOnce = true;
            }
            else
            {
                if (!(_current is Canvas) || !_paintedOnce)
                    ClearFrameWhite(Frame.Length);
                var content = new Graphics(Frame, w, h);
                content.Translate(0, top);
                content.SetClip(0, 0, _current.Width, _current.Height);
                if (!_current.TryPaint(content))
                {
                    _repaintPending = true;
                    return;
                }
                _paintedOnce = true;
            }

            _current.PaintDecorations(new Graphics(Frame, w, h));

            var handler = FrameReady;
            if (handler != null) handler();
        }

        // Key input. Soft keys and the command menu are handled first; then the Canvas or screen.
        public void KeyPressed(int keyCode)
        {
            if (_current == null) return;
            var gc = _current as GameCanvas;
            if (gc != null) gc.SetKeyState(keyCode, true);
            if (_current.HandleCommandKey(keyCode))
            {
                RequestRepaint();
                return;
            }
            var c = _current as Canvas;
            if (c != null) c.DispatchKeyPressed(keyCode);
            else _current.HandleKey(keyCode);
        }

        public void KeyReleased(int keyCode)
        {
            var gc = _current as GameCanvas;
            if (gc != null) gc.SetKeyState(keyCode, false);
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
            if (_current == null) return;
            var c = _current as Canvas;
            if (c != null) c.DispatchPointerPressed(x, y);
            else _current.HandlePointerPressed(x, y);
        }

        public void PointerReleased(int x, int y)
        {
            if (_current == null) return;
            var c = _current as Canvas;
            if (c != null) c.DispatchPointerReleased(x, y);
            else _current.HandlePointerReleased(x, y);
        }

        public void PointerDragged(int x, int y)
        {
            if (_current == null) return;
            var c = _current as Canvas;
            if (c != null) c.DispatchPointerDragged(x, y);
            else _current.HandlePointerDragged(x, y);
        }
    }
}
