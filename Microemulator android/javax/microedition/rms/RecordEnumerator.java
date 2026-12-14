package javax.microedition.rms;

import java.util.Enumeration;

/** RecordEnumerator interface (MIDP). */
public interface RecordEnumerator extends Enumeration {
    boolean hasNextElement();
    boolean hasPreviousElement();
    byte[] nextRecord();
    int nextRecordId();
    byte[] previousRecord();
    int previousRecordId();
    int numRecords();
    void reset();
    void destroy();
    boolean isKeptUpdated();
    void keepUpdated(boolean keepUpdated);
    void rebuild();
}
