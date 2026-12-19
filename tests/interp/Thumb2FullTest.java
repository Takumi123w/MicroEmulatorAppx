public class Thumb2FullTest {
    public static int staticAcc;
    private int instVal;

    public Thumb2FullTest() {
        this.instVal = 7;
    }

    public static int intOpsAndEdge(int a, int b) {
        int sum = (a + b) - (a ^ b);
        int mul = sum * 31 + (a & 0xFF00FF) - (b | 0x0F0F);
        int sh = (mul << (b & 7)) + (mul >> 3) + (mul >>> 5);
        int n = -sh;
        int narrow = (byte)n + (char)n + (short)n;
        int q = (a / b) + (a % b);
        return narrow + q;
    }

    public static int intDivByZero(int a, int b) {
        return (a + 1) / b;
    }

    public static long longFull(long a, long b, int s) {
        long r = (a + b) - (a ^ b);
        r = (r & 0x00FFFFFFFFFFFFFFL) | 0x0100000000000000L;
        r = -r;
        r = r + (a * b);
        r = r + (a / b) + (a % b);
        r = r + (a << (s & 15)) + (a >> (s & 7)) + (a >>> (s & 7));
        int cmp = (r > 0L) ? 10 : ((r == 0L) ? 0 : -10);
        return r + (long)cmp;
    }

    public static int floatDoubleFull(float fa, float fb, double da, double db) {
        float f = ((fa + fb) * (fa - fb)) / (fb + 1.5f);
        f = -(f % 3.25f);
        double d = ((da + db) * (da - db)) / (db + 2.5);
        d = -(d % 5.5);
        int cmp = 0;
        if (f > 0.0f) cmp += 1;
        if (f < 0.0f) cmp += 2;
        if (d > 0.0) cmp += 4;
        if (d < 0.0) cmp += 8;
        float nan = 0.0f / 0.0f;
        if (nan < 1.0f) cmp += 16;   // must be false (fcmpg)
        if (nan > 1.0f) cmp += 32;   // must be false (fcmpl)
        if (!(nan == nan)) cmp += 64;// must be true
        double dnan = 0.0 / 0.0;
        int satF = (int)1e30f;
        int satD = (int)-1e30;
        int nanI = (int)nan + (int)dnan;
        long satFL = (long)1e30f + (long)-1e30f;
        long satDL = (long)1e30 + (long)-1e30;
        return (int)(f * 100.0f) + (int)(d * 100.0) + cmp + (satF & 15) + (satD & 15) + nanI + (int)(satFL + satDL);
    }

    public static int bigLookupSwitch(int k) {
        switch (k) {
            case -100: return 11;
            case -23:  return 22;
            case 0:    return 33;
            case 7:    return 44;
            case 42:   return 55;
            case 109:  return 66;
            case 500:  return 77;
            case 9999: return 88;
            case 70000:return 99;
            default:   return -1;
        }
    }

    public static int typedArrays() {
        byte[] ba = new byte[8];
        char[] ca = new char[8];
        short[] sa = new short[8];
        long[] la = new long[8];
        float[] fa = new float[8];
        double[] da = new double[8];
        Object[] oa = new Object[4];
        byte[] cast = null;
        int i = 0;
        for (i = 0; i < 8; i++) {
            ba[i] = (byte)(-10 + i * 3);
            ca[i] = (char)(65 + i);
            sa[i] = (short)(-200 + i * 50);
            la[i] = 10000000000L + (long)i;
            fa[i] = i * 1.5f;
            da[i] = i * 2.25;
        }
        oa[0] = ba;
        oa[1] = null;
        int acc = ba.length + ca.length + sa.length + la.length + fa.length + da.length + oa.length;
        for (int j = 0; j < 8; j++) {
            acc += ba[j] + ca[j] + sa[j] + (int)(la[j] & 0xFFL) + (int)fa[j] + (int)da[j];
        }
        if (oa[0] != null && oa[1] == null && oa[0] != oa[1]) acc += 100;
        if (oa[0] instanceof byte[]) acc += 200;
        cast = (byte[])oa[0];
        acc += cast[2];
        return acc;
    }

    public static int spillManyRegs(int n) {
        int a = 1, b = 2, c = 3, d = 4, e = 5, f = 6, g = 7, h = 8, j = 9, k = 10;
        for (int i = 0; i < n; i++) {
            a = a + b;
            b = b ^ c;
            c = c + d;
            d = d - e;
            e = e + f;
            f = f ^ g;
            g = g + h;
            h = h - j;
            j = j + k;
            k = k + (i & 7);
        }
        return a + b + c + d + e + f + g + h + j + k;
    }

    private static int helperAdd(int x, int y) {
        return x * 3 + y;
    }

    public int callsAndStatics(int n) {
        int acc = this.instVal;
        staticAcc = 10;
        for (int i = 0; i < n; i++) {
            acc += helperAdd(i, staticAcc);
            staticAcc += 1;
        }
        return acc + staticAcc;
    }
}
