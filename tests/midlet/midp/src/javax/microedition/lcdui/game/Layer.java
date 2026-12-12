package javax.microedition.lcdui.game;
import javax.microedition.lcdui.Graphics;
public abstract class Layer {
    public native int getWidth();
    public native int getHeight();
    public native int getX();
    public native int getY();
    public native boolean isVisible();
    public native void setVisible(boolean visible);
    public native void move(int dx, int dy);
    public native void setPosition(int x, int y);
    public abstract void paint(Graphics g);
}
