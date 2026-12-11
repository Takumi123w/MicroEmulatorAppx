package javax.microedition.lcdui;
public abstract class Displayable {
    public native int getWidth();
    public native int getHeight();
    public native void addCommand(Command cmd);
    public native void removeCommand(Command cmd);
    public native void setCommandListener(CommandListener l);
    public native String getTitle();
    public native void setTitle(String s);
    public native Ticker getTicker();
    public native void setTicker(Ticker ticker);
    public native boolean isShown();
}
