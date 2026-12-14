package interp;

/**
 * Maps Android key codes to MIDP key codes. Pure Java, no Android dependency, so it can be tested on the desktop.
 * Convention: digits and '*' '#' use their ASCII codes; D-pad uses -1..-4; fire is -5.
 * Returns 0 for unmapped keys.
 */
public final class KeyMap {

    private KeyMap() {}

    // android.view.KeyEvent values
    static final int KEYCODE_0 = 7, KEYCODE_9 = 16;
    static final int KEYCODE_STAR = 17, KEYCODE_POUND = 18;
    static final int KEYCODE_DPAD_UP = 19, KEYCODE_DPAD_DOWN = 20;
    static final int KEYCODE_DPAD_LEFT = 21, KEYCODE_DPAD_RIGHT = 22;
    static final int KEYCODE_DPAD_CENTER = 23, KEYCODE_ENTER = 66;

    public static int toMidp(int androidKeyCode) {
        if (androidKeyCode >= KEYCODE_0 && androidKeyCode <= KEYCODE_9) return '0' + (androidKeyCode - KEYCODE_0);
        switch (androidKeyCode) {
            case KEYCODE_STAR: return '*';
            case KEYCODE_POUND: return '#';
            case KEYCODE_DPAD_UP: return -1;
            case KEYCODE_DPAD_DOWN: return -2;
            case KEYCODE_DPAD_LEFT: return -3;
            case KEYCODE_DPAD_RIGHT: return -4;
            case KEYCODE_DPAD_CENTER:
            case KEYCODE_ENTER: return -5;
            default: return 0;
        }
    }
}
