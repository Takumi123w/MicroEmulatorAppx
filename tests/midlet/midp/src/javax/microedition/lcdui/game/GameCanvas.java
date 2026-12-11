package javax.microedition.lcdui.game;
import javax.microedition.lcdui.Canvas;
import javax.microedition.lcdui.Graphics;
public abstract class GameCanvas extends Canvas {
    public static final int UP = 1, DOWN = 2, LEFT = 4, RIGHT = 8, FIRE = 16,
                           GAME_A = 32, GAME_B = 64, GAME_C = 128, GAME_D = 256;
    protected GameCanvas(boolean suppressCommands) {}
    public native Graphics getGraphics();
    public native void flushGraphics();
    public native int getKeyStates();
}
