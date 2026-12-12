package javax.microedition.lcdui;
public class TextField extends Item {
    public static final int ANY = 0;
    public static final int EMAILADDR = 1;
    public static final int NUMERIC = 2;
    public static final int PHONENUMBER = 3;
    public static final int URL = 4;
    public static final int DECIMAL = 5;
    public static final int PASSWORD = 0x10000;
    public TextField(String label, String text, int maxSize, int constraints) { super(label); }
    public native int size();
    public native String getString();
    public native void setString(String text);
    public native void insert(String src, int position);
    public native void delete(int offset, int length);
    public native int getChars(char[] data);
    public native void setChars(char[] data);
    public native int getMaxSize();
    public native int setMaxSize(int maxSize);
    public native int getCaretPosition();
    public native int getConstraints();
    public native void setConstraints(int constraints);
    public native void setInitialInputMode(String characterSubset);
}
