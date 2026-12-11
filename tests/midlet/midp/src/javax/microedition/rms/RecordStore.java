package javax.microedition.rms;
public class RecordStore {
    public static final int AUTHMODE_PRIVATE = 0, AUTHMODE_ANY = 1;
    private RecordStore() {}
    public static native RecordStore openRecordStore(String name, boolean createIfNecessary);
    public static native RecordStore openRecordStore(String name, boolean createIfNecessary, int authMode, boolean encrypted);
    public static native String[] listRecordStores();
    public static native void deleteRecordStore(String name);
    public native int addRecord(byte[] data, int offset, int length);
    public native byte[] getRecord(int id);
    public native void setRecord(int id, byte[] data, int offset, int length);
    public native void deleteRecord(int id);
    public native int getNumRecords();
    public native int getRecordSize(int id);
    public native int getNextRecordID();
    public native int getSize();
    public native int getSizeAvailable();
    public native String getName();
    public native void closeRecordStore();
}
