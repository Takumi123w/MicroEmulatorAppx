package javax.microedition.lcdui;
public class Form extends Displayable {
    public Form(String title) {}
    public Form(String title, Item[] items) {}
    public native int size();
    public native int append(Item item);
    public native int append(String str);
    public native int append(Image img);
    public native void insert(int index, Item item);
    public native void delete(int index);
    public native void deleteAll();
    public native Item get(int index);
    public native void set(int index, Item item);
    public native void setItemStateListener(ItemStateListener l);
}
