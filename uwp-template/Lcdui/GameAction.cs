// Port of javax.microedition.lcdui.Canvas key constants and the default key bindings
// from org.microemu.device.impl.ButtonDetaultDeviceKeyCodes (PlayerIDE).
namespace MicroEmu.Lcdui
{
    public static class GameAction
    {
        public const int UP = 1;
        public const int DOWN = 6;
        public const int LEFT = 2;
        public const int RIGHT = 5;
        public const int FIRE = 8;
        public const int GAME_A = 9;
        public const int GAME_B = 10;
        public const int GAME_C = 11;
        public const int GAME_D = 12;

        public const int KEY_NUM0 = 48;
        public const int KEY_NUM1 = 49;
        public const int KEY_NUM2 = 50;
        public const int KEY_NUM3 = 51;
        public const int KEY_NUM4 = 52;
        public const int KEY_NUM5 = 53;
        public const int KEY_NUM6 = 54;
        public const int KEY_NUM7 = 55;
        public const int KEY_NUM8 = 56;
        public const int KEY_NUM9 = 57;
        public const int KEY_STAR = 42;
        public const int KEY_POUND = 35;

        // Logical codes the emulator uses for the on-screen / hardware d-pad and soft keys.
        public const int CODE_UP = -1;
        public const int CODE_DOWN = -2;
        public const int CODE_LEFT = -3;
        public const int CODE_RIGHT = -4;
        public const int CODE_SELECT = -5;
        public const int CODE_SOFT1 = -6;
        public const int CODE_SOFT2 = -7;

        // Game action for a key code, as Canvas.getGameAction() reports it.
        // The d-pad wins; number keys 2/4/6/8/5 also report arrows and FIRE (real Nokia behaviour).
        public static int FromKeyCode(int keyCode)
        {
            switch (keyCode)
            {
                case CODE_SELECT: return FIRE;
                case CODE_UP: return UP;
                case CODE_DOWN: return DOWN;
                case CODE_LEFT: return LEFT;
                case CODE_RIGHT: return RIGHT;
                case KEY_NUM2: return UP;
                case KEY_NUM4: return LEFT;
                case KEY_NUM6: return RIGHT;
                case KEY_NUM8: return DOWN;
                case KEY_NUM5: return FIRE;
                case KEY_NUM1: return GAME_A;
                case KEY_NUM3: return GAME_B;
                case KEY_NUM7: return GAME_C;
                case KEY_NUM9: return GAME_D;
                default: return 0;
            }
        }

        // Key code reported for a game action, as Canvas.getKeyCode() does.
        public static int ToKeyCode(int gameAction)
        {
            switch (gameAction)
            {
                case FIRE: return CODE_SELECT;
                case UP: return CODE_UP;
                case DOWN: return CODE_DOWN;
                case LEFT: return CODE_LEFT;
                case RIGHT: return CODE_RIGHT;
                case GAME_A: return KEY_NUM1;
                case GAME_B: return KEY_NUM3;
                case GAME_C: return KEY_NUM7;
                case GAME_D: return KEY_NUM9;
                default: return 0;
            }
        }
    }
}
