package javax.microedition.lcdui;
public class Spacer extends Item {
    public Spacer(int minWidth, int minHeight) { super(null); }
    public native void setMinimumSize(int minWidth, int minHeight);
}
