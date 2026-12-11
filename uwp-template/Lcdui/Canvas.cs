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
