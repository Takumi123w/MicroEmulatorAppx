package javax.microedition.lcdui;
public class Graphics {
    public static final int SOLID = 0, DOTTED = 1, HCENTER = 1, VCENTER = 2, LEFT = 4, RIGHT = 8, TOP = 16, BOTTOM = 32, BASELINE = 64;
    public native void setColor(int rgb);
    public native void setColor(int r, int g, int b);
    public native void setGrayScale(int g);
    public native int getColor();
    public native void fillRect(int x, int y, int w, int h);
    public native void drawRect(int x, int y, int w, int h);
    public native void drawLine(int x1, int y1, int x2, int y2);
    public native void drawString(String s, int x, int y, int anchor);
    public native void drawChar(char c, int x, int y, int anchor);
    public native void translate(int x, int y);
    public native void setClip(int x, int y, int w, int h);
    public native void clipRect(int x, int y, int w, int h);
}
