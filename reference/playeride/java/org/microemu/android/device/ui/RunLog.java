package org.microemu.android.device.ui;

/**
 * Shared, capped text log of the running app's System.out/err. The MIDlet activity appends to it,
 * and the device frame shows its tail in the panel below the keypad.
 */
public final class RunLog {

    private static final int MAX_CHARS = 1024 * 1024;
    private static final StringBuilder buf = new StringBuilder();
    private static int version;

    private RunLog() {}

    public static synchronized void append(String s) {
        buf.append(s);
        if (buf.length() > MAX_CHARS) {
            buf.delete(0, buf.length() - MAX_CHARS);
        }
        version++;
    }

    public static synchronized void clear() {
        buf.setLength(0);
        version++;
    }

    public static synchronized String text() {
        return buf.toString();
    }

    public static synchronized int version() {
        return version;
    }
}
