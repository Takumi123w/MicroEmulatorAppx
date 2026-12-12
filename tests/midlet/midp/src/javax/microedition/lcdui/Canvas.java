package javax.microedition.lcdui;
public abstract class Canvas extends Displayable {
    public static final int UP = 1, DOWN = 6, LEFT = 2, RIGHT = 5, FIRE = 8, GAME_A = 9, GAME_B = 10, GAME_C = 11, GAME_D = 12;
    public static final int KEY_NUM0 = 48, KEY_NUM5 = 53, KEY_STAR = 42, KEY_POUND = 35;
    protected Canvas() {}
    protected abstract void paint(Graphics g);
    protected void keyPressed(int keyCode) {}
    protected void keyReleased(int keyCode) {}
    protected void keyRepeated(int keyCode) {}
    protected void pointerPressed(int x, int y) {}
    protected void pointerReleased(int x, int y) {}
    protected void pointerDragged(int x, int y) {}
    public native void repaint();
    public native void serviceRepaints();
    public native void setFullScreenMode(boolean mode);
    public native int getGameAction(int keyCode);
    public native int getKeyCode(int gameAction);
    public native String getKeyName(int keyCode);
    public native boolean hasPointerEvents();
    public native boolean hasPointerMotionEvents();
    public native boolean hasRepeatEvents();
    public native boolean isDoubleBuffered();
}
