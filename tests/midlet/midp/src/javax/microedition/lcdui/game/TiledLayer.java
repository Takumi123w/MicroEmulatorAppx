package javax.microedition.lcdui.game;
import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.Image;
public class TiledLayer extends Layer {
    public TiledLayer(int columns, int rows, Image image, int tileWidth, int tileHeight) {}
    public native int createAnimatedTile(int staticTileIndex);
    public native int getAnimatedTile(int animatedTileIndex);
    public native void setAnimatedTile(int animatedTileIndex, int staticTileIndex);
    public native int getCell(int col, int row);
    public native void setCell(int col, int row, int tileIndex);
    public native void fillCells(int col, int row, int numCols, int numRows, int tileIndex);
    public native void setStaticTileSet(Image image, int tileWidth, int tileHeight);
    public native int getColumns();
    public native int getRows();
    public native int getCellWidth();
    public native int getCellHeight();
    public native void paint(Graphics g);
}
