package javax.microedition.lcdui;
public class ImageItem extends Item {
    public static final int PLAIN = 0;
    public static final int HYPERLINK = 1;
    public static final int BUTTON = 2;
    public ImageItem(String label, Image img, int layout, String altText) { super(label); }
    public ImageItem(String label, Image img, int layout, String altText, int appearanceMode) { super(label); }
    public native String getAltText();
    public native void setAltText(String text);
    public native int getAppearanceMode();
    public native Image getImage();
    public native void setImage(Image img);
}
