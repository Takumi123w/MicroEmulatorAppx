import java.util.Hashtable;
import java.util.Vector;

// Differential test for the hand-written java.lang / java.util subset in Interp/Libraries.cs.
public class LibraryProg {
    public static String run() {
        StringBuilder sb = new StringBuilder();
        sb.append(Math.abs(-7)).append(',');
        sb.append(Math.max(3, 9)).append(',');
        sb.append((int) Math.sqrt(81)).append(',');
        sb.append(Math.round(2.6)).append(',');
        sb.append(Integer.parseInt("42")).append(',');
        sb.append(Integer.toHexString(255)).append(',');
        sb.append("hello".substring(1, 4)).append(',');
        sb.append("AbC".toLowerCase()).append(',');
        sb.append("a,b,c".indexOf(',', 2)).append(',');
        sb.append("  x ".trim()).append(',');
        sb.append("foo".startsWith("fo") ? 1 : 0).append(',');
        sb.append(String.valueOf(123)).append(',');
        sb.append(Long.parseLong("12345678901")).append(',');
        sb.append(Character.isDigit('7') ? 1 : 0).append(',');
        sb.append(Character.toUpperCase('q')).append(',');
        Vector v = new Vector();
        v.addElement("a");
        v.addElement("b");
        sb.append(v.size()).append(':').append(v.elementAt(1)).append(',');
        Hashtable h = new Hashtable();
        h.put("k", "v");
        sb.append(h.get("k")).append(',');
        // Unknown keys return null on both a desktop JVM and the runtime. microedition.* is intentionally
        // defined by the runtime (Lumia_J2ME), so it cannot be compared against a plain JVM.
        sb.append(System.getProperty("no.such.property") == null ? 1 : 0);
        return sb.toString();
    }

    public static void main(String[] args) {
        System.out.println(run());
    }
}
