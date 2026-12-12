// java.util classes that CLDC games use: Vector, Stack, Hashtable, Enumeration, Random.
import java.util.Enumeration;
import java.util.Hashtable;
import java.util.Random;
import java.util.Stack;
import java.util.Vector;

public class UtilTests {
    // CLDC's Vector has no toString, so games join the elements themselves.
    static String join(Vector v) {
        StringBuffer b = new StringBuffer("[");
        for (int i = 0; i < v.size(); i++) {
            if (i > 0) b.append(", ");
            b.append(v.elementAt(i));
        }
        return b.append(']').toString();
    }

    public static String run() {
        StringBuffer out = new StringBuffer();

        Vector v = new Vector();
        v.addElement("b");
        v.addElement("c");
        v.insertElementAt("a", 0);
        v.addElement("d");
        v.setElementAt("C", 2);
        v.removeElementAt(3);
        out.append(v.size()).append(' ').append(v.elementAt(2)).append(' ').append(v.indexOf("b"))
           .append(' ').append(v.contains("zz")).append(' ').append(v.firstElement()).append(v.lastElement())
           .append(' ').append(join(v)).append('\n');
        v.removeElement("b");
        v.insertElementAt("z", 1);
        out.append(v.size()).append(' ').append(join(v)).append(' ').append(v.isEmpty()).append('\n');
        // Sort with a hand-written loop, as games often do.
        Vector nums = new Vector();
        int[] seeds = { 42, 7, 19, 3, 88, 1 };
        for (int i = 0; i < seeds.length; i++) nums.addElement(new Integer(seeds[i]));
        for (int i = 0; i < nums.size(); i++) {
            for (int j = 0; j < nums.size() - 1 - i; j++) {
                int a = ((Integer) nums.elementAt(j)).intValue();
                int b = ((Integer) nums.elementAt(j + 1)).intValue();
                if (a > b) {
                    nums.setElementAt(new Integer(b), j);
                    nums.setElementAt(new Integer(a), j + 1);
                }
            }
        }
        out.append("sorted ").append(join(nums)).append('\n');
        nums.removeAllElements();
        out.append("cleared ").append(nums.size()).append('\n');
        try {
            v.elementAt(99);
            out.append("noex ");
        } catch (ArrayIndexOutOfBoundsException e) {
            out.append("aioobe ");
        }

        Stack st = new Stack();
        st.push("one");
        st.push("two");
        st.push("three");
        out.append(st.peek()).append(' ').append(st.pop()).append(' ').append(st.size()).append(' ')
           .append(st.empty()).append(' ').append(st.search("one")).append(' ').append(st.pop())
           .append(st.pop()).append(' ').append(st.empty()).append('\n');
        try {
            st.pop();
        } catch (java.util.EmptyStackException e) {
            out.append("empty-stack\n");
        }

        Hashtable h = new Hashtable();
        h.put("apple", "red");
        h.put("pear", "green");
        Object old = h.put("apple", "green");
        out.append(h.size()).append(' ').append(old).append(' ').append(h.get("apple")).append(' ')
           .append(h.get("kiwi")).append(' ').append(h.containsKey("pear")).append(' ')
           .append(h.remove("pear")).append(' ').append(h.size()).append(' ').append(h.isEmpty())
           .append('\n');
        h.put(new Integer(1), "one");
        h.put(new Integer(2), "two");
        // Enumeration order is not part of the contract, so sum the keys instead.
        Enumeration keys = h.keys();
        int keySum = 0;
        int keyCount = 0;
        while (keys.hasMoreElements()) {
            Object k = keys.nextElement();
            if (k instanceof Integer) keySum += ((Integer) k).intValue();
            keyCount++;
        }
        out.append("keys ").append(keyCount).append(' ').append(keySum).append(' ')
           .append(h.get(new Integer(2))).append('\n');

        // Random with fixed seeds must give the same sequence as the JDK.
        Random r = new Random(12345L);
        out.append("rnd ").append(r.nextInt()).append(' ').append((r.nextInt() & 0x7fffffff) % 100).append(' ')
           .append(r.nextLong()).append(' ').append(r.nextBoolean())
           .append('\n');
        out.append("rnd2 ").append(r.nextDouble()).append(' ').append(r.nextFloat()).append('\n');
        r.setSeed(99L);
        int total = 0;
        for (int i = 0; i < 1000; i++) total += (r.nextInt() & 0x7fffffff) % 50;
        out.append("rnd3 ").append(total).append('\n');
        return out.toString();
    }
}
