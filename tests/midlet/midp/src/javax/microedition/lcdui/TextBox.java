package javax.microedition.lcdui;
public class TextBox extends Displayable {
    public static final int ANY = 0x0000, EMAILADDR = 0x0001, NUMERIC = 0x0002, PHONENUMBER = 0x0003, URL = 0x0004, DECIMAL = 0x0005, PASSWORD = 0x10000;
    public TextBox(String title, String text, int maxSize, int constraints) {}
    public native int size();
    public native String getString();
    public native void setString(String text);
    public native void insert(String src, int position);
    public native void delete(int offset, int length);
    public native int getMaxSize();
    public native int setMaxSize(int maxSize);
    public native int getConstraints();
    public native void setConstraints(int constraints);
}
