package javax.microedition.lcdui;

/** Drawing backend behind the Graphics stub. Desktop tests use Graphics2D; Android uses android.graphics.Canvas. */
public interface GfxBackend {
    void setColor(int rgb);
    void fillRect(int x, int y, int w, int h);
    void drawRect(int x, int y, int w, int h);
    void drawLine(int x1, int y1, int x2, int y2);
    void drawString(String s, int x, int y, int anchor);
}
