public class JavaLangFullTests {
    enum Color { RED, GREEN, BLUE }

    interface IntOp {
        int apply(int x);
    }

    public static class SampleBean {
        public int val = 42;
        public SampleBean() {}
    }

    public static String run() {
        StringBuilder out = new StringBuilder();

        // 1. Enum
        out.append("enum=").append(Color.GREEN.name()).append(':').append(Color.GREEN.ordinal())
           .append(':').append(Color.valueOf("BLUE").ordinal()).append(':').append(Color.values().length)
           .append(':').append(Color.RED.compareTo(Color.BLUE) < 0).append('\n');

        // 2. Class reflection
        try {
            Class c = Class.forName("JavaLangFullTests$SampleBean");
            SampleBean b = (SampleBean) c.newInstance();
            Class ic = IntOp.class;
            Class ac = int[].class;
            out.append("class=").append(b.val)
               .append(':').append(ic.isInterface())
               .append(':').append(ac.isArray())
               .append(':').append(c.isInstance(b))
               .append(':').append(Object.class.isAssignableFrom(c))
               .append(':').append(c.getSuperclass().getName()).append('\n');
        } catch (Throwable t) {
            out.append("class=ERR:").append(t).append('\n');
        }

        // 3. StringBuilder full API
        StringBuilder sb = new StringBuilder("hello");
        sb.insert(5, " world");
        sb.delete(5, 6);
        sb.insert(5, "_");
        sb.deleteCharAt(5);
        sb.replace(0, 5, "HI");
        sb.setCharAt(1, 'i');
        char[] chs = new char[4];
        sb.getChars(0, 4, chs, 0);
        String sub = sb.substring(2);
        sb.reverse();
        sb.setLength(4);
        sb.ensureCapacity(64);
        out.append("sb=").append(sb.toString()).append(':').append(new String(chs)).append(':').append(sub)
           .append(':').append(sb.indexOf("l")).append(':').append(sb.lastIndexOf("l"))
           .append(':').append(sb.capacity() >= 64).append('\n');

        // 4. String methods
        String s = "ab-cd-ef-ab";
        String[] parts = s.split("-");
        byte[] dst = new byte[3];
        "hello".getBytes(1, 4, dst, 0);
        out.append("str=").append(String.copyValueOf(new char[]{'x','y','z'}, 1, 2))
           .append(':').append(s.lastIndexOf("ab", 5))
           .append(':').append(s.regionMatches(true, 3, "CD", 0, 2))
           .append(':').append("aabb".replace("aa", "zz"))
           .append(':').append("a1b2".replaceAll("[0-9]", "#"))
           .append(':').append("a1b2".replaceFirst("[0-9]", "#"))
           .append(':').append(parts.length).append('/').append(parts[2])
           .append(':').append("abc123".matches("[a-z]+[0-9]+"))
           .append(':').append((char) dst[0]).append((char) dst[2]).append('\n');

        // 5. invokedynamic LambdaMetafactory
        final int offset = 10;
        IntOp addOff = x -> x + offset;
        out.append("lambda=").append(addOff.apply(5)).append('\n');

        // 6. Math & numeric/bit helpers
        out.append("math=").append((int) Math.log10(1000.0))
           .append(':').append((int) Math.cbrt(27.0))
           .append(':').append((int) Math.hypot(3.0, 4.0))
           .append(':').append((int) Math.signum(-5.5f))
           .append(':').append((int) Math.rint(2.6))
           .append(':').append(Float.floatToIntBits(1.5f))
           .append(':').append(Float.intBitsToFloat(0x3fc00000) == 1.5f)
           .append(':').append(Double.doubleToLongBits(2.5))
           .append(':').append(Double.longBitsToDouble(Double.doubleToLongBits(2.5)) == 2.5)
           .append(':').append(Double.isNaN(Double.NaN))
           .append(':').append(Double.isInfinite(Double.POSITIVE_INFINITY))
           .append(':').append(Float.SIZE).append('/').append(Double.BYTES)
           .append(':').append(Integer.TYPE.getName()).append('\n');

        // 7. Array.clone()
        int[] a1 = new int[]{1, 2, 3};
        int[] a2 = (int[]) a1.clone();
        a2[0] = 99;
        out.append("clone=").append(a1[0]).append(':').append(a2[0]).append('\n');

        // 8. Throwable cause
        Throwable root = new IllegalArgumentException("bad");
        Throwable wrap = new RuntimeException("wrap", root);
        out.append("cause=").append(wrap.getMessage()).append(':')
           .append(wrap.getCause() == root).append(':')
           .append(((Throwable) wrap.getCause()).getMessage()).append('\n');

        // 9. Monitors: synchronized + wait/notify
        final Object lock = new Object();
        final int[] state = new int[1];
        Thread t = new Thread(() -> {
            synchronized (lock) {
                state[0] = 77;
                lock.notifyAll();
            }
        });
        synchronized (lock) {
            t.start();
            while (state[0] == 0) {
                try { lock.wait(1000); } catch (InterruptedException e) {}
            }
        }
        try { t.join(); } catch (InterruptedException e) {}
        out.append("mon=").append(state[0]);

        return out.toString();
    }
}
