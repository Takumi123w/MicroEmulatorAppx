package javax.microedition.lcdui;
public class List extends Displayable {
    public static final int IMPLICIT = 2, EXCLUSIVE = 1, MULTIPLE = 3;
    public List(String title, int listType) {}
    public List(String title, int listType, String[] stringElements, Image[] imageElements) {}
    public native int size();
    public native int append(String stringPart, Image imagePart);
    public native void insert(int elementNum, String stringPart, Image imagePart);
    public native void delete(int elementNum);
    public native void deleteAll();
    public native void set(int elementNum, String stringPart, Image imagePart);
    public native String getString(int elementNum);
    public native boolean isSelected(int elementIndex);
    public native void setSelectedIndex(int elementIndex, boolean selected);
    public native int getSelectedIndex();
    public native int getSelectedFlags(boolean[] selectedArray_return);
}
