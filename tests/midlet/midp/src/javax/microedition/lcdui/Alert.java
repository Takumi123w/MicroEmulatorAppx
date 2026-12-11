package javax.microedition.lcdui;
public class Alert extends Displayable {
    public static final int FOREVER = -2;
    public Alert(String title) {}
    public Alert(String title, String alertText, Image alertImage, AlertType alertType) {}
    public native String getString();
    public native void setString(String str);
    public native AlertType getType();
    public native void setType(AlertType type);
    public native int getTimeout();
    public native void setTimeout(int time);
    public native int getDefaultTimeout();
}
