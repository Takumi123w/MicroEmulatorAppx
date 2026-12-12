package javax.microedition.lcdui;
public class ChoiceGroup extends Item implements Choice {
    public ChoiceGroup(String label, int choiceType) { super(label); }
    public ChoiceGroup(String label, int choiceType, String[] stringElements, Image[] imageElements) { super(label); }
    public native int size();
    public native int append(String stringPart, Image imagePart);
    public native void insert(int elementNum, String stringPart, Image imagePart);
    public native void delete(int elementNum);
    public native void deleteAll();
    public native void set(int elementNum, String stringPart, Image imagePart);
    public native String getString(int elementNum);
    public native Image getImage(int elementNum);
    public native boolean isSelected(int elementNum);
    public native void setSelectedIndex(int elementNum, boolean selected);
    public native int getSelectedIndex();
    public native int getSelectedFlags(boolean[] selectedArray_return);
    public native void setSelectedFlags(boolean[] selectedArray);
    public native int getFitPolicy();
    public native void setFitPolicy(int fitPolicy);
}
