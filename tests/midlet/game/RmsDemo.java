import javax.microedition.midlet.MIDlet;
import javax.microedition.midlet.MIDletStateChangeException;
import javax.microedition.rms.RecordStore;

public class RmsDemo extends MIDlet {
    static String outcome;

    protected void startApp() throws MIDletStateChangeException {
        try {
            RecordStore rs = RecordStore.openRecordStore("test", true);
            int a = rs.addRecord(new byte[] { 1, 2, 3 }, 0, 3);
            int b = rs.addRecord("xy".getBytes(), 0, 2);
            byte[] got = rs.getRecord(a);
            rs.setRecord(b, "z".getBytes(), 0, 1);
            outcome = "n=" + rs.getNumRecords() + " id=" + a + "," + b
                    + " first=" + got[0] + got[1] + got[2]
                    + " second=" + new String(rs.getRecord(b))
                    + " next=" + rs.getNextRecordID();
            rs.closeRecordStore();
            RecordStore.deleteRecordStore("test");
            outcome += " deleted=" + RecordStore.listRecordStores().length;
        } catch (Exception e) {
            outcome = "ERR:" + e;
        }
        notifyDestroyed();
    }

    public static String result() { return outcome; }
    protected void pauseApp() {}
    protected void destroyApp(boolean unconditional) {}
}
