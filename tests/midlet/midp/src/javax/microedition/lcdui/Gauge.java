package javax.microedition.lcdui;
public class Gauge extends Item {
    public static final int INDEFINITE = -1;
    public static final int CONTINUOUS_IDLE = 0;
    public static final int INCREMENTAL_IDLE = 1;
    public static final int CONTINUOUS_RUNNING = 2;
    public static final int INCREMENTAL_UPDATING = 3;
    public Gauge(String label, boolean interactive, int maxValue, int initialValue) { super(label); }
    public native int getValue();
    public native void setValue(int value);
    public native int getMaxValue();
    public native void setMaxValue(int maxValue);
    public native boolean isInteractive();
}
