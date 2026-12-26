// Fixture for the RegisterIR tier-1 optimizer: each method exercises one optimization
// (constant folding, strength reduction, branch folding, copy propagation, dead code
// elimination, switch folding) or an operation that tier 1 must not remove or reorder.
public class Tier1Bench {
    static int helper(int v) { return v * v - 1; }

    public static int constFold(int x) {
        int a = 3;
        int b = a * 5 + 2;
        int c = b << 2;
        return x + c - (b ^ 7) + (a & 1) - (a | 4);
    }

    public static int constBranch(int x) {
        int k = 10;
        if (k > 5) { x += 3; } else { x -= 100; }
        if (k == 3) return -1;
        return x;
    }

    public static int deadArith(int x) {
        int u = x * 9;
        int v = u / 3;
        int w = v + 77;
        x = x + 1;
        return x;
    }

    public static int divConstZero(int x) {
        int z = x / 0;
        return 5 + x;
    }

    public static int idivFold(int x) {
        return x / 7 + x % 7 + (-2147483647 - 1) / -1 + (-2147483647 - 1) % -1;
    }

    public static int arrDeadLoad(int[] a) {
        int t = a[7];
        return 1;
    }

    public static int shifts(int x) {
        int s = -1;
        int m = 33;
        return (x << s) + (x >> 33) + (x >>> 2) + (1 << 35) + (x << m) + (x >>> m) + (x >> -3);
    }

    public static long longMix(long a, int n) {
        long k = 1L << 40;
        long r = a;
        for (int i = 0; i < n; i++) {
            r = (r * 31L + k) ^ (r >>> 5);
        }
        return r + (k >> 3);
    }

    public static float floatMix(float f) {
        float g = f * 2.0f;
        float unused = g / 3.0f;
        return g + 1.5f;
    }

    public static int switchConst(int x) {
        int k = 2;
        switch (k) {
            case 1: return x + 1;
            case 2: return x + 2;
            default: return x;
        }
    }

    public static int switchVar(int x) {
        switch (x) {
            case -1000: return 1;
            case 0: return 2;
            case 7: return 3;
            case 99999: return 4;
            default: return x * 2;
        }
    }

    public static int loopSum(int n) {
        int s = 0;
        for (int i = 0; i < n; i++) {
            for (int j = 0; j < 8; j++) {
                s += i * j + 3;
            }
        }
        return s;
    }

    public static int copyProp(int a, int b) {
        int t = a;
        int u = t;
        t = b;
        return u + t;
    }

    public static int ifConstLeft(int x) {
        int c = 4;
        if (c < x) return 1;
        if (5 >= x) return 2;
        return 3;
    }

    public static int narrow(int x) {
        int k = 300;
        byte b = (byte) k;
        short s = (short) (k * 1000);
        char c = (char) (x - 1);
        return b + s + c + (x * 300);
    }

    public static int callConst(int x) {
        return helper(3) + helper(x) + helper(x + 2);
    }

    public static int boolOps(int x) {
        int a = 5;
        int b = a & 3;
        int c = b | 8;
        return (c ^ x) + (c & x);
    }

    public static int negs(int x) {
        int k = -7;
        int m = -k;
        return m + x - (-x);
    }

    public static int cmpLong(long a) {
        long k = 5L;
        return (int) ((a > k) ? 1L : (a == k ? 2L : 3L));
    }

    public static int whileIinc(int n) {
        int i = 0;
        int s = 0;
        while (i < n) {
            s += i;
            i += 2;
        }
        return s;
    }

    public static int deadBranchDiv(int x) {
        int k = 0;
        if (k != 0) {
            x = x / 0;
        }
        return x;
    }

    public static int chainJumps(int x) {
        int acc = 0;
        for (int i = 0; i < 10; i++) {
            if (x > i) { acc += i; } else { acc -= i; }
            if (acc > 1000) { break; }
        }
        return acc;
    }

    // Superinstruction patterns (multiply-add, constant reassociation) inside a loop.
    public static int fusePatterns(int n) {
        int s = 0;
        for (int i = 0; i < n; i++) {
            s = s + i * i + 7;
            s = s + (i * 5 + s);
            s = (s + 3) + 5;
            s = s * 3 + i;
            s = s + i * i * 2 - 9;
        }
        return s;
    }
}
