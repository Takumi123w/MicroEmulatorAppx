import java.util.Enumeration;
import java.util.Hashtable;
import java.util.Objects;
import java.util.Random;
import java.util.Stack;
import java.util.Vector;

// Oracle for the rt collection / StringBuffer / Objects / Random port. Uses only APIs the
// Runtime/src sources define, and nothing order-dependent on Hashtable.
public class RtCollections {
    static String dump(Vector v) {
        StringBuffer sb = new StringBuffer();
        for (int i = 0; i < v.size(); i++) sb.append(String.valueOf(v.elementAt(i))).append('|');
        return sb.toString();
    }

    static String run() {
        StringBuffer out = new StringBuffer();

        Vector v = new Vector();
        v.addElement("a");
        v.addElement("b");
        v.insertElementAt("z", 1);
        v.add("c");
        out.append(v.size()).append(',').append((String) v.elementAt(1)).append(',')
           .append(v.indexOf("c")).append(',').append(v.lastIndexOf("q")).append(';');
        out.append(dump(v)).append(';');
        v.setElementAt("B", 2);
        v.removeElementAt(0);
        out.append(v.removeElement("c")).append(v.removeElement("nope")).append(';');
        out.append(dump(v)).append(';');
        out.append(v.firstElement()).append(v.lastElement()).append(v.contains("z")).append(';');
        v.setSize(4);
        out.append(v.size()).append(v.isEmpty()).append(';');
        Object[] arr = new Object[v.size()];
        v.copyInto(arr);
        out.append(arr.length).append(';');
        Vector c = (Vector) v.clone();
        c.addElement("q");
        out.append(v.size()).append(c.size()).append(';');
        Enumeration en = v.elements();
        int n = 0;
        while (en.hasMoreElements()) { en.nextElement(); n++; }
        out.append(n).append(';');
        try { new Vector().firstElement(); out.append('X'); } catch (RuntimeException e) { out.append('E'); }
        try { v.elementAt(99); out.append('X'); } catch (RuntimeException e) { out.append('E'); }
        out.append(';');

        Stack st = new Stack();
        out.append(st.empty());
        st.push("x"); st.push("y"); st.push("z");
        out.append(st.search("x")).append(st.search("z")).append(st.search("nope"));
        out.append(st.peek()).append(st.pop()).append(st.size()).append(';');
        try { new Stack().pop(); out.append('X'); } catch (RuntimeException e) { out.append('E'); }
        out.append(';');

        Hashtable h = new Hashtable();
        out.append(h.isEmpty());
        h.put("k1", "v1");
        h.put("k2", "v2");
        out.append(h.put("k1", "v1b")).append(h.size());
        out.append(h.get("k1")).append(h.get("none") == null).append(h.containsKey("k2"));
        out.append(h.contains("v2")).append(h.remove("k2")).append(h.size());
        int kc = 0;
        Enumeration ke = h.keys();
        while (ke.hasMoreElements()) { ke.nextElement(); kc++; }
        out.append(kc).append(';');
        h.clear();
        out.append(h.size()).append(h.isEmpty()).append(';');

        StringBuffer s = new StringBuffer("abc");
        s.append('d').append(12).append(true).append(3L).append(2.5).append((Object) null);
        s.append(new char[] {'x', 'y', 'z'}).append(new char[] {'1', '2', '3'}, 1, 2);
        out.append(s.toString()).append(';');
        s.insert(0, "<").insert(1, 7).insert(2, 'Q').insert(3, false);
        s.delete(0, 2).deleteCharAt(0).reverse();
        out.append(s.toString()).append(s.length()).append(s.charAt(1)).append(';');
        s.setCharAt(0, 'Z');
        s.setLength(5);
        out.append(s.toString()).append(';');
        out.append(new StringBuffer(7).length()).append(new StringBuffer().length()).append(';');

        out.append(Objects.equals(null, null)).append(Objects.equals("a", "a"))
           .append(Objects.equals("a", null)).append(';');
        out.append((String) Objects.requireNonNull("ok")).append(';');
        try { Objects.requireNonNull(null, "msg"); out.append('X'); } catch (RuntimeException e) { out.append('N'); }
        try { Objects.requireNonNull(null); out.append('X'); } catch (RuntimeException e) { out.append('N'); }
        out.append(';');

        Random r = new Random(42L);
        out.append(r.nextInt()).append(',').append(r.nextInt(10)).append(',').append(r.nextLong())
           .append(',').append(r.nextBoolean()).append(',').append(r.nextFloat()).append(',')
           .append(r.nextDouble()).append(';');
        r.setSeed(42L);
        out.append(r.nextInt(100)).append(';');
        byte[] bs = new byte[5];
        new Random(7L).nextBytes(bs);
        for (int i = 0; i < bs.length; i++) out.append(bs[i]).append(' ');
        return out.toString();
    }
}
