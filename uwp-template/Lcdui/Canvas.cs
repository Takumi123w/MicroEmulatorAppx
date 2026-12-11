using System;

// Port of javax.microedition.lcdui.Canvas: key and pointer events, game actions, paint().
namespace MicroEmu.Lcdui
{
    public abstract class Canvas : Displayable
    {
        public const int UP = GameAction.UP;
        public const int DOWN = GameAction.DOWN;
        public const int LEFT = GameAction.LEFT;
        public const int RIGHT = GameAction.RIGHT;
        public const int FIRE = GameAction.FIRE;
        public const int GAME_A = GameAction.GAME_A;
        public const int GAME_B = GameAction.GAME_B;
        public const int GAME_C = GameAction.GAME_C;
        public const int GAME_D = GameAction.GAME_D;

        protected Canvas() : base(null)
        {
        }

        public int GetGameAction(int keyCode) { return GameAction.FromKeyCode(keyCode); }

        public int GetKeyCode(int gameAction) { return GameAction.ToKeyCode(gameAction); }

        public bool IsDoubleBuffered() { return true; }

        public void SetFullScreenMode(bool mode)
        {
            if (FullScreenMode == mode) return;
            FullScreenMode = mode;
            SizeChanged(Width, Height);
            Repaint();
        }

        public string GetKeyName(int keyCode)
        {
            switch (keyCode)
            {
                case GameAction.CODE_UP: return "UP";
                case GameAction.CODE_DOWN: return "DOWN";
                case GameAction.CODE_LEFT: return "LEFT";
                case GameAction.CODE_RIGHT: return "RIGHT";
                case GameAction.CODE_SELECT: return "SELECT";
                case GameAction.CODE_SOFT1: return "SOFT1";
                case GameAction.CODE_SOFT2: return "SOFT2";
                case GameAction.KEY_STAR: return "*";
                case GameAction.KEY_POUND: return "#";
            }
            if (keyCode >= GameAction.KEY_NUM0 && keyCode <= GameAction.KEY_NUM9)
                return ((char)keyCode).ToString();
            throw new ArgumentException("no name for key code " + keyCode);
        }

        // The host supplies a touch screen and key repeat events.
        public bool HasPointerEvents() { return true; }

        public bool HasPointerMotionEvents() { return true; }

        public bool HasRepeatEvents() { return true; }

        public void Repaint(int x, int y, int width, int height)
        {
            Repaint();
        }

        // Paints any pending repaint now instead of waiting for the host's next frame.
        public void ServiceRepaints()
        {
            if (CurrentDisplay != null) CurrentDisplay.Render();
        }

        // Key and pointer callbacks, invoked by Display from the host's input events.
        protected virtual void KeyPressed(int keyCode) { }
        protected virtual void KeyReleased(int keyCode) { }
        protected virtual void KeyRepeated(int keyCode) { }
        protected virtual void PointerPressed(int x, int y) { }
        protected virtual void PointerReleased(int x, int y) { }
        protected virtual void PointerDragged(int x, int y) { }

        internal void DispatchKeyPressed(int keyCode) { KeyPressed(keyCode); }
        internal void DispatchKeyReleased(int keyCode) { KeyReleased(keyCode); }
        internal void DispatchKeyRepeated(int keyCode) { KeyRepeated(keyCode); }
        internal void DispatchPointerPressed(int x, int y) { PointerPressed(x, y); }
        internal void DispatchPointerReleased(int x, int y) { PointerReleased(x, y); }
        internal void DispatchPointerDragged(int x, int y) { PointerDragged(x, y); }

    }
}
