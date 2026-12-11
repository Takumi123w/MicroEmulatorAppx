package javax.microedition.lcdui;
public class Command {
    public static final int SCREEN = 1, BACK = 2, CANCEL = 3, OK = 4, HELP = 5, STOP = 6, EXIT = 7, ITEM = 8;
    public Command(String label, int commandType, int priority) {}
    public Command(String shortLabel, String longLabel, int commandType, int priority) {}
    public native String getLabel();
    public native String getLongLabel();
    public native int getCommandType();
    public native int getPriority();
}
