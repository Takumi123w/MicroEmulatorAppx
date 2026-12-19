public class JitBench {
    private int acc;

    public JitBench() {
        this.acc = 7;
    }

    public static int sumLoop(int n) {
        int s = 0;
        for (int i = 0; i < n; i++) {
            s += (i * 3) ^ (i >>> 1);
        }
        return s;
    }

    public static int arrayMix(int[] a) {
        int s = 0;
        for (int i = 0; i < a.length; i++) {
            a[i] = (a[i] + i * 7) & 0xFFFF;
            s += a[i];
        }
        return s;
    }

    public static long longArith(long x, int n) {
        long r = x;
        for (int i = 1; i <= n; i++) {
            r = (r * 31L + i) ^ (r >>> 5);
        }
        return r;
    }

    public static int floatDoubleConv(float f, double d) {
        float ff = f * 1.5f + 2.25f;
        double dd = d / 3.0 - 0.5;
        return (int) ff + (int) dd;
    }

    public static int switchTest(int x) {
        switch (x) {
            case 0: return 10;
            case 1: return 20;
            case 2: return 30;
            case 3: return 40;
            default: return -x;
        }
    }

    public int instanceFieldAccum(int n) {
        for (int i = 0; i < n; i++) {
            acc = acc + i;
        }
        return acc;
    }
}
