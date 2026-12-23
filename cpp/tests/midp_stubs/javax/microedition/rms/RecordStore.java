package javax.microedition.rms;

public class RecordStore {
    public static RecordStore openRecordStore(String recordStoreName, boolean createIfNecessary) throws RecordStoreException { return null; }
    public static void deleteRecordStore(String recordStoreName) throws RecordStoreException { }
    public int addRecord(byte[] data, int offset, int numBytes) throws RecordStoreException { return 0; }
    public byte[] getRecord(int recordId) throws RecordStoreException { return null; }
    public RecordEnumeration enumerateRecords(RecordFilter filter, RecordComparator comparator, boolean keepUpdated) throws RecordStoreException { return null; }
    public void closeRecordStore() throws RecordStoreException { }
}
