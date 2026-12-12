package javax.microedition.lcdui;
import javax.microedition.midlet.MIDlet;
public class Display {
    public static native Display getDisplay(MIDlet m);
    public native void setCurrent(Displayable d);
    public native void setCurrent(Alert alert, Displayable nextDisplayable);
    public native Displayable getCurrent();
    public native boolean isColor();
    public native int numColors();
    public native void flashBacklight(int duration);
    public native void vibrate(int duration);
}
