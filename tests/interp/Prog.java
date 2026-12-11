public class Prog {
    static int counter = 5;
    static final int LIMIT = 10;
    static long big;
    static { big = 1L << 40; counter += 2; }

    static int fib(int n) { return n < 2 ? n : fib(n - 1) + fib(n - 2); }

    static abstract class Shape { abstract int area(); String name() { return "shape"; } }
    static class Sq extends Shape { int s; Sq(int s) { this.s = s; } int area() { return s * s; } String name() { return "sq:" + super.name(); } }
    static class Rect extends Sq { int w; Rect(int s, int w) { super(s); this.w = w; } int area() { return s * w; } }

    static class MyEx extends RuntimeException { MyEx(String m) { super(m); } }

    static String sw(int k) {
        switch (k) {
            case 1: return "one";
            case 2: return "two";
            case 100: return "hundred";
            default: return "other";
        }
    }

    static String tryIt(int mode) {
        try {
            if (mode == 0) { int[] a = new int[2]; return "" + a[5]; }
            if (mode == 1) { String s = null; return "" + s.length(); }
            if (mode == 2) { int z = 0; return "" + (10 / z); }
            if (mode == 3) throw new MyEx("boom");
            if (mode == 4) throw new IllegalStateException("state");
            return "none";
        } catch (ArrayIndexOutOfBoundsException e) {
            return "aioobe";
        } catch (NullPointerException e) {
            return "npe";
        } catch (ArithmeticException e) {
            return "arith";
        } catch (MyEx e) {
            return "myex:" + e.getMessage();
        } catch (RuntimeException e) {
            return "rt:" + e.getMessage();
        } finally {
            counter++;
        }
    }

    public static String run() {
        StringBuilder sb = new StringBuilder();
        sb.append("fib=").append(fib(15)).append(';');
        int i = 0, acc = 0;
        for (i = 0; i < LIMIT; i++) { if (i % 3 == 0) continue; acc += i * i; }
        sb.append("acc=").append(acc).append(';');
        long l = 3000000000L;
        l = l * 3 + big;
        sb.append("long=").append(l).append(';');
        sb.append("cmp=").append(l > 5L).append(';');
        double d = 7.5;
        d = d / 2 + 1;
        float f = (float) d * 3;
        sb.append("dbl=").append((int) d).append(';');
        sb.append("flt=").append((int) f).append(';');
        sb.append("neg=").append(-acc >> 2).append(';');
        sb.append("ushr=").append(-1 >>> 28).append(';');
        sb.append("xor=").append(0xF0 ^ 0x3C).append(';');
        int[] arr = new int[5];
        for (int j = 0; j < arr.length; j++) arr[j] = j * 7;
        int total = 0;
        for (int v : arr) total += v;
        sb.append("arr=").append(total).append(';');
        int[][] grid = new int[3][4];
        grid[2][3] = 9;
        sb.append("grid=").append(grid[2][3] + grid.length * 10 + grid[0].length).append(';');
        byte[] bytes = new byte[3];
        bytes[0] = (byte) 200;
        sb.append("byte=").append(bytes[0]).append(';');
        char[] cs = "hey".toCharArray();
        sb.append("chars=").append(cs[1]).append(';');
        String s = "hello";
        sb.append("len=").append(s.length()).append(s.charAt(1)).append(';');
        Shape sh = new Rect(3, 4);
        sb.append("area=").append(sh.area()).append(';');
        sb.append("name=").append(sh.name()).append(';');
        sb.append("inst=").append(sh instanceof Sq).append(';');
        sb.append("sw=").append(sw(1)).append(sw(100)).append(sw(7)).append(';');
        for (int m = 0; m < 6; m++) sb.append(tryIt(m)).append('|');
        sb.append(';');
        sb.append("counter=").append(counter).append(';');
        int[] src = {1, 2, 3, 4};
        int[] dst = new int[6];
        System.arraycopy(src, 0, dst, 2, 4);
        sb.append("copy=").append(dst[2]).append(dst[5]).append(';');
        return sb.toString();
    }

    public static void main(String[] args) {
        System.out.println(run());
    }
}
