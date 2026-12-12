package javax.microedition.lcdui;
// Compile-time stub so fixtures can name Image. The port's runtime Image lives in C#.
public class Image {
    public static final native Image createImage(byte[] data);
    public static final native Image createImage(byte[] data, int offset, int length);
    public static final native Image createImage(String name);
    public static final native Image createImage(int width, int height);
    public static final native Image createImage(Image source);
    public native int getWidth();
    public native int getHeight();
    public native boolean isMutable();
    public native Graphics getGraphics();
}
