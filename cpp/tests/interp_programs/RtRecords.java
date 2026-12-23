import javax.microedition.rms.RecordComparator;
import javax.microedition.rms.RecordEnumeration;
import javax.microedition.rms.RecordFilter;
import javax.microedition.rms.RecordStore;
import javax.microedition.rms.RecordStoreNotOpenException;

// MIDlet-side callbacks through RMS: a RecordFilter and RecordComparator written in bytecode are
// called by the enumeration, and the enumeration reports closed-store errors after the handle closes.
public class RtRecords {
    static class DropNinetyNine implements RecordFilter {
        int calls;
        public boolean matches(byte[] r) {
            calls++;
            return r[0] != 99;
        }
    }

    static class Ascending implements RecordComparator {
        int calls;
        public int compare(byte[] a, byte[] b) {
            calls++;
            return (a[0] & 0xFF) - (b[0] & 0xFF);
        }
    }

    public static String run() throws Exception {
        RecordStore rs = RecordStore.openRecordStore("rt_callbacks_store", true);
        rs.addRecord(new byte[] {30}, 0, 1);
        rs.addRecord(new byte[] {10}, 0, 1);
        rs.addRecord(new byte[] {99}, 0, 1);
        rs.addRecord(new byte[] {20}, 0, 1);
        DropNinetyNine f = new DropNinetyNine();
        Ascending c = new Ascending();
        RecordEnumeration en = rs.enumerateRecords(f, c, false);
        StringBuffer sb = new StringBuffer();
        sb.append(en.numRecords()).append(':');
        while (en.hasNextElement()) sb.append(en.nextRecord()[0]).append(',');
        sb.append(f.calls > 0).append(c.calls > 0).append(';');
        rs.closeRecordStore();
        try {
            en.nextRecord();
            sb.append('X');
        } catch (RecordStoreNotOpenException e) {
            sb.append('N');
        }
        RecordStore.deleteRecordStore("rt_callbacks_store");
        return sb.toString();
    }
}
