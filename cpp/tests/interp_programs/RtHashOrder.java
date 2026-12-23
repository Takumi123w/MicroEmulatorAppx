import java.util.Enumeration;
import java.util.Hashtable;

public class RtHashOrder {
    static final class K {
        final int v;
        K(int v) { this.v = v; }
        public int hashCode() { return v * 7; }
        public boolean equals(Object o) { return o instanceof K && ((K) o).v == v; }
        public String toString() { return "K" + v; }
    }

    static String dump(Hashtable h) {
        StringBuffer sb = new StringBuffer();
        Enumeration e = h.keys();
        while (e.hasMoreElements()) sb.append(String.valueOf(e.nextElement())).append(',');
        sb.append('/');
        Enumeration v = h.elements();
        while (v.hasMoreElements()) sb.append(String.valueOf(v.nextElement())).append(',');
        return sb.toString();
    }

    public static String run() {
        StringBuffer out = new StringBuffer();
        Hashtable h = new Hashtable();
        for (int i = 0; i < 30; i++) h.put(new Integer(i * 5), "v" + i);
        out.append(h.size()).append(':').append(dump(h)).append(';');
        h.remove(new Integer(10));
        h.remove(new Integer(999));
        h.put(new Integer(7), "x");
        h.put(new Integer(7), "y");
        out.append(h.size()).append(':').append(dump(h)).append(';');
        Hashtable s = new Hashtable(3);
        String[] words = {"alpha", "beta", "gamma", "delta", "epsilon", "zeta", "eta", "theta"};
        for (int i = 0; i < words.length; i++) s.put(words[i], "w" + i);
        out.append(s.size()).append(':').append(dump(s)).append(';');
        Hashtable u = new Hashtable();
        for (int i = 0; i < 12; i++) u.put(new K(i), "k" + i);
        out.append(u.size()).append(':').append(dump(u)).append(';');
        out.append(u.containsKey(new K(3))).append(u.containsKey(new K(40))).append(u.contains("k5")).append(';');
        out.append(u.get(new K(11))).append(';');
        try { h.put(null, "z"); out.append('X'); } catch (NullPointerException e) { out.append('N'); }
        try { h.put(new Integer(1), null); out.append('X'); } catch (NullPointerException e) { out.append('N'); }
        try { new Hashtable(-1); out.append('X'); } catch (IllegalArgumentException e) { out.append(e.getMessage()); }
        out.append(';');
        h.clear();
        out.append(h.size()).append(h.isEmpty()).append(dump(h));
        return out.toString();
    }
}
