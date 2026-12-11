package interp;

/** Arithmetic, conversion, comparison and array-creation helpers (part 3 of 4). */
final class Ops {

    private Ops() {}

    /** k: 0 add, 1 sub, 2 mul, 3 div, 4 rem. t: 0 int, 1 long, 2 float, 3 double. */
    static Object arith(int k, int t, Object a, Object b) {
        switch (t) {
            case 0: {
                int x = (Integer) a, y = (Integer) b;
                switch (k) {
                    case 0: return x + y;
                    case 1: return x - y;
                    case 2: return x * y;
                    case 3: return x / y;
                    default: return x % y;
                }
            }
            case 1: {
                long x = (Long) a, y = (Long) b;
                switch (k) {
                    case 0: return x + y;
                    case 1: return x - y;
                    case 2: return x * y;
                    case 3: return x / y;
                    default: return x % y;
                }
            }
            case 2: {
                float x = (Float) a, y = (Float) b;
                switch (k) {
                    case 0: return x + y;
                    case 1: return x - y;
                    case 2: return x * y;
                    case 3: return x / y;
                    default: return x % y;
                }
            }
            default: {
                double x = (Double) a, y = (Double) b;
                switch (k) {
                    case 0: return x + y;
                    case 1: return x - y;
                    case 2: return x * y;
                    case 3: return x / y;
                    default: return x % y;
                }
            }
        }
    }

    static Object neg(int t, Object a) {
        switch (t) {
            case 0: return -((Integer) a);
            case 1: return -((Long) a);
            case 2: return -((Float) a);
            default: return -((Double) a);
        }
    }

    /** kind: 0 shl, 1 shr, 2 ushr. t: 0 int, 1 long. */
    static Object shift(int kind, int t, Object a, int s) {
        if (t == 0) {
            int x = (Integer) a;
            switch (kind) {
                case 0: return x << s;
                case 1: return x >> s;
                default: return x >>> s;
            }
        }
        long x = (Long) a;
        switch (kind) {
            case 0: return x << s;
            case 1: return x >> s;
            default: return x >>> s;
        }
    }

    /** kind: 0 and, 1 or, 2 xor. t: 0 int, 1 long. */
    static Object bitop(int kind, int t, Object a, Object b) {
        if (t == 0) {
            int x = (Integer) a, y = (Integer) b;
            switch (kind) {
                case 0: return x & y;
                case 1: return x | y;
                default: return x ^ y;
            }
        }
        long x = (Long) a, y = (Long) b;
        switch (kind) {
            case 0: return x & y;
            case 1: return x | y;
            default: return x ^ y;
        }
    }

    /** Conversion opcodes 133..147. */
    static Object conv(int op, Object v) {
        switch (op) {
            case 133: return (long) (Integer) v;
            case 134: return (float) (Integer) v;
            case 135: return (double) (Integer) v;
            case 136: return (int) (long) (Long) v;
            case 137: return (float) (Long) v;
            case 138: return (double) (Long) v;
            case 139: return (int) (float) (Float) v;
            case 140: return (long) (float) (Float) v;
            case 141: return (double) (Float) v;
            case 142: return (int) (double) (Double) v;
            case 143: return (long) (double) (Double) v;
            case 144: return (float) (double) (Double) v;
            case 145: return (int) (byte) (int) (Integer) v;
            case 146: return (int) (char) (int) (Integer) v;
            case 147: return (int) (short) (int) (Integer) v;
            default: throw new IllegalStateException("bad conversion " + op);
        }
    }

    /** Integer comparisons: 0 eq, 1 ne, 2 lt, 3 ge, 4 gt, 5 le. */
    static boolean cmpI(int k, int a, int b) {
        switch (k) {
            case 0: return a == b;
            case 1: return a != b;
            case 2: return a < b;
            case 3: return a >= b;
            case 4: return a > b;
            default: return a <= b;
        }
    }

    static Object newPrimArray(int atype, int n) {
        switch (atype) {
            case 4: case 8: return new byte[n];   // boolean is stored as byte internally
            case 5: return new char[n];
            case 6: return new float[n];
            case 7: return new double[n];
            case 9: return new short[n];
            case 10: return new int[n];
            case 11: return new long[n];
            default: throw new IllegalStateException("bad newarray type " + atype);
        }
    }

    static Object primOrRefArray(char c, int n) {
        switch (c) {
            case 'Z': case 'B': return new byte[n];
            case 'C': return new char[n];
            case 'S': return new short[n];
            case 'I': return new int[n];
            case 'J': return new long[n];
            case 'F': return new float[n];
            case 'D': return new double[n];
            default: return new Object[n];
        }
    }

    static Object multiArray(String desc, int[] sizes, int level) {
        String elem = desc.substring(1);
        int n = sizes[level];
        if (level == sizes.length - 1) return primOrRefArray(elem.charAt(0), n);
        Object[] arr = new Object[n];
        for (int i = 0; i < n; i++) arr[i] = multiArray(elem, sizes, level + 1);
        return arr;
    }
}
