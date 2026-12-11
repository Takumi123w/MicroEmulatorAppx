package javax.microedition.lcdui;
public abstract class Item {
    protected Item(String label) {}
    public native String getLabel();
    public native void setLabel(String label);
}
