package javax.microedition.lcdui;
public class DateField extends Item {
    public static final int DATE = 1;
    public static final int TIME = 2;
    public static final int DATE_TIME = 3;
    public DateField(String label, int mode) { super(label); }
    public native int getInputMode();
    public native void setInputMode(int mode);
}
