package javax.microedition.rms;

public interface RecordEnumeration {
    boolean hasNextElement();
    boolean hasPreviousElement();
    byte[] nextRecord() throws RecordStoreException;
    byte[] previousRecord() throws RecordStoreException;
    int nextRecordId() throws InvalidRecordIDException;
    int previousRecordId() throws InvalidRecordIDException;
    int numRecords();
    void reset();
    void rebuild();
    void destroy();
    boolean isKeptUpdated();
    void keepUpdated(boolean keepUpdated);
}
