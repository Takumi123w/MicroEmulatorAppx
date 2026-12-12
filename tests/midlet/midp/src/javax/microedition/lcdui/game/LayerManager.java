package javax.microedition.lcdui.game;
import javax.microedition.lcdui.Graphics;
public class LayerManager {
    public LayerManager() {}
    public native void append(Layer layer);
    public native void insert(Layer layer, int index);
    public native void remove(Layer layer);
    public native Layer getLayerAt(int index);
    public native int getSize();
    public native void setViewWindow(int x, int y, int width, int height);
    public native void paint(Graphics g, int x, int y);
}
