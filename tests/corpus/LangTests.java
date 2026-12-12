// Language features a CLDC game uses. Each run() returns a deterministic report.
public class LangTests {
    static int counter;
    static final String[] NAMES;
    static {
        NAMES = new String[] { "alpha", "beta" };
        counter = NAMES.length * 10;
    }

    static abstract class Shape {
        protected String label;
        Shape(String label) { this.label = label; }
        abstract int area();
        public String toString() { return label + ":" + area(); }
    }
    static class Rect extends Shape {
        int w, h;
        Rect(int w, int h) { super("rect"); this.w = w; this.h = h; }
        int area() { return w * h; }
    }
    static class Square extends Rect {
        Square(int s) { super(s, s); label = "square"; }
        public String toString() { return "[" + super.toString() + "]"; }
    }
    interface Greeter { String greet(String who); }

    class Inner {
        int bump() { return ++instanceCount; }
    }
    int instanceCount = 100;

    static class AppException extends Exception {
        int code;
        AppException(String msg, int code) { super(msg); this.code = code; }
    }

    static int finallyOrder(StringBuffer log) {
        try {
            log.append("t");
            return 1;
        } finally {
            log.append("f");
        }
    }

    static void thrower(int n) throws AppException {
        if (n > 2) throw new AppException("too big " + n, n);
    }

    static int fib(int n) { return n < 2 ? n : fib(n - 1) + fib(n - 2); }

    public static String run() {
        StringBuffer out = new StringBuffer();

        // Virtual dispatch and super calls.
        Shape[] shapes = { new Rect(3, 4), new Square(5) };
        for (int i = 0; i < shapes.length; i++) out.append(shapes[i]).append(' ');
        out.append('\n');

        // Interfaces and anonymous classes.
        Greeter g = new Greeter() {
            public String greet(String who) { return "hi " + who; }
        };
        out.append(g.greet("bob")).append('\n');

        // Inner class touching outer state.
        LangTests outer = new LangTests();
        LangTests.Inner in = outer.new Inner();
        in.bump();
        out.append("inner ").append(in.bump()).append(' ').append(outer.instanceCount).append('\n');

        // Static init and static fields.
        counter += 5;
        out.append("static ").append(counter).append(' ').append(NAMES[1]).append('\n');

        // Integer arithmetic: overflow, division, remainder, shifts.
        int big = Integer.MAX_VALUE;
        out.append("ovf ").append(big + 1).append(' ').append(-7 / 2).append(' ')
           .append(-7 % 3).append(' ').append(-16 >> 2).append(' ').append(-16 >>> 28).append(' ')
           .append(1 << 33).append('\n');
        // Long arithmetic.
        long L = 1L << 40;
        out.append("long ").append(L * 3).append(' ').append(L / 7).append(' ').append(-L >>> 3).append('\n');
        // Conversions and narrowing.
        out.append("conv ").append((int) 3.99).append(' ').append((int) -3.99).append(' ')
           .append((byte) 200).append(' ').append((short) 70000).append(' ').append((char) 66)
           .append(' ').append((int) 1e20).append(' ').append((int) Double.NaN).append(' ')
           .append((long) -1e30).append('\n');
        // Float and double.
        float f = 1.1f;
        double d = 0.1 + 0.2;
        out.append("fp ").append(f * 3).append(' ').append(d).append(' ').append(1.0 / 0).append(' ')
           .append(0.0 / 0.0 != 0.0 / 0.0).append(' ').append(10.0 / 4).append(' ').append(1e-5).append('\n');
        // Char arithmetic.
        char c = 'a';
        c += 2;
        out.append("char ").append(c).append(' ').append((int) c).append(' ').append((char) (c + 1)).append('\n');
        // Compound assignment with implicit narrowing.
        byte b = 120;
        b += 10;
        short sh = 1;
        sh <<= 14;
        out.append("compound ").append(b).append(' ').append(sh).append('\n');
        // Increments on arrays and fields.
        int[] arr = new int[4];
        arr[1]++;
        arr[2] += 5;
        arr[3] = arr[2]-- + ++arr[1];
        out.append("arr ").append(arr[0]).append(arr[1]).append(arr[2]).append(arr[3]).append('\n');

        // Multi-dimensional and default-initialised arrays.
        int[][] grid = new int[3][4];
        grid[2][3] = 9;
        String[] names = new String[2];
        boolean[] flags = new boolean[2];
        out.append("grid ").append(grid.length).append(grid[0].length).append(grid[2][3])
           .append(names[0] == null).append(flags[1]).append('\n');

        // Control flow: switch, labelled loops, ternary.
        StringBuffer sw = new StringBuffer();
        for (int i = 0; i < 6; i++) {
            switch (i) {
                case 0: sw.append("zero "); break;
                case 1:
                case 2: sw.append("small "); break;
                case 4: sw.append("four "); // fall through
                default: sw.append("d" + i + " ");
            }
        }
        out.append("switch ").append(sw).append('\n');
        String cmd = "stop";
        switch (cmd.length()) { case 4: out.append("len4 "); break; default: out.append("other "); }
        switch (cmd) {
            case "go": out.append("go"); break;
            case "stop": out.append("stopped"); break;
            default: out.append("?");
        }
        out.append('\n');
        int found = -1;
        outerLoop:
        for (int i = 0; i < 5; i++) {
            for (int j = 0; j < 5; j++) {
                if (j == 3) continue outerLoop;
                if (i * j == 6) { found = i * 10 + j; break outerLoop; }
            }
        }
        out.append("label ").append(found).append(' ').append(fib(15)).append('\n');

        // Exceptions: catch order, finally, rethrow with state.
        StringBuffer log = new StringBuffer();
        out.append("fin ").append(finallyOrder(log)).append(log).append('\n');
        for (int n = 1; n <= 4; n++) {
            try {
                thrower(n);
                out.append("ok").append(n).append(' ');
            } catch (AppException e) {
                out.append(e.getMessage()).append('/').append(e.code).append(' ');
            } finally {
                out.append("f").append(n).append(' ');
            }
        }
        out.append('\n');
        try {
            int zero = 0;
            out.append(5 / zero);
        } catch (ArithmeticException e) {
            out.append("arith ");
        }
        try {
            int[] small = new int[2];
            small[2] = 1;
        } catch (ArrayIndexOutOfBoundsException e) {
            out.append("aioobe ");
        }
        try {
            Object o = "text";
            Integer bad = (Integer) o;
            out.append(bad);
        } catch (ClassCastException e) {
            out.append("cce ");
        }
        try {
            String s = null;
            s.length();
        } catch (NullPointerException e) {
            out.append("npe ");
        }
        try {
            throw new IllegalStateException("state");
        } catch (RuntimeException e) {
            out.append(e.getMessage()).append(' ');
        }
        out.append('\n');

        // instanceof and casts.
        Object sq = new Square(2);
        out.append("types ").append(sq instanceof Shape).append(sq instanceof Rect).append(sq instanceof Greeter)
           .append(sq instanceof String).append('\n');

        // String concatenation with mixed types, including null.
        String s = "";
        for (int i = 0; i < 3; i++) s += i + ",";
        String nul = null;
        out.append("concat ").append(s).append(' ').append(nul).append(' ').append('x' + 1).append(' ')
           .append("" + 'x' + 1).append(' ').append(1 + 2 + "3").append('\n');

        // Synchronized blocks run inline in the single-threaded interpreter.
        Object lock = new Object();
        int locked = 0;
        synchronized (lock) { locked++; }
        out.append("sync ").append(locked).append('\n');
        return out.toString();
    }
}
