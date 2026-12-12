package javax.microedition.lcdui.game;
import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;
public class Sprite extends Layer {
    public static final int TRANS_NONE = 0;
    public static final int TRANS_MIRROR_ROT180 = 1;
    public static final int TRANS_MIRROR = 2;
    public static final int TRANS_ROT180 = 3;
    public static final int TRANS_MIRROR_ROT270 = 4;
    public static final int TRANS_ROT90 = 5;
    public static final int TRANS_ROT270 = 6;
    public static final int TRANS_MIRROR_ROT90 = 7;
    public Sprite(Image image) {}
    public Sprite(Image image, int frameWidth, int frameHeight) {}
    public Sprite(Sprite s) {}
    public native void defineReferencePixel(int x, int y);
    public native int getRefPixelX();
    public native int getRefPixelY();
    public native void setRefPixelPosition(int x, int y);
    public native void defineCollisionRectangle(int x, int y, int width, int height);
    public native boolean collidesWith(Image image, int x, int y, boolean pixelLevel);
    public native boolean collidesWith(TiledLayer tiledLayer, boolean pixelLevel);
    public native boolean collidesWith(Sprite sprite, boolean pixelLevel);
    public native void setFrameSequence(int[] sequence);
    public native int getFrame();
    public native void setFrame(int frame);
    public native void nextFrame();
    public native void prevFrame();
    public native int getFrameSequenceLength();
    public native int getRawFrameCount();
    public native void setImage(Image img, int frameWidth, int frameHeight);
    public native void setTransform(int transform);
    public native void paint(Graphics g);
}
