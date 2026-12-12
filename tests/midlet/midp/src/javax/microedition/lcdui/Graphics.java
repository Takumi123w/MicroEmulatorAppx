package javax.microedition.lcdui;
public class Graphics {
    public static final int SOLID = 0, DOTTED = 1, HCENTER = 1, VCENTER = 2, LEFT = 4, RIGHT = 8, TOP = 16, BOTTOM = 32, BASELINE = 64;
    public native void setColor(int rgb);
    public native void setColor(int r, int g, int b);
    public native void setGrayScale(int g);
    public native int getColor();
    public native int getRedComponent();
    public native int getGreenComponent();
    public native int getBlueComponent();
    public native int getGrayScale();
    public native void setStrokeStyle(int style);
    public native int getStrokeStyle();
    public native void fillRect(int x, int y, int w, int h);
    public native void drawRect(int x, int y, int w, int h);
    public native void drawLine(int x1, int y1, int x2, int y2);
    public native void drawRoundRect(int x, int y, int w, int h, int arcWidth, int arcHeight);
    public native void fillRoundRect(int x, int y, int w, int h, int arcWidth, int arcHeight);
    public native void drawArc(int x, int y, int w, int h, int startAngle, int arcAngle);
    public native void fillArc(int x, int y, int w, int h, int startAngle, int arcAngle);
    public native void fillTriangle(int x1, int y1, int x2, int y2, int x3, int y3);
    public native void drawString(String s, int x, int y, int anchor);
    public native void drawSubstring(String s, int offset, int len, int x, int y, int anchor);
    public native void drawChar(char c, int x, int y, int anchor);
    public native void drawChars(char[] data, int offset, int length, int x, int y, int anchor);
    public native Font getFont();
    public native void setFont(Font font);
    public native void translate(int x, int y);
    public native int getTranslateX();
    public native int getTranslateY();
    public native void setClip(int x, int y, int w, int h);
    public native void clipRect(int x, int y, int w, int h);
    public native int getClipX();
    public native int getClipY();
    public native int getClipWidth();
    public native int getClipHeight();
    public native void drawImage(Image img, int x, int y, int anchor);
    public native void drawRegion(Image img, int srcX, int srcY, int srcWidth, int srcHeight,
                                  int transform, int x, int y, int anchor);
    public native void drawRGB(int[] rgbData, int offset, int scanlength, int x, int y,
                               int width, int height, boolean processAlpha);
}
