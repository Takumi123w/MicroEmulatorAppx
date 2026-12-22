// Test programs for the bytecode interpreter. Compiled with javac --release 8 by gen_vm_fixtures.py.
public class Calc {
    static final int K = 3;
    static int counter = 5;

    static int fib(int n) { return n < 2 ? n : fib(n - 1) + fib(n - 2); }

    static long sum_to(int n) {
        long s = 0;
        for (int i = 0; i < n; i++) s += i;
        return s;
    }

    static int divide(int a, int b) {
        try { return a / b; } catch (ArithmeticException e) { return -1; }
    }

    static int[] fill(int n) {
        int[] a = new int[n];
        for (int i = 0; i < n; i++) a[i] = i * i;
        return a;
    }

    static int oob() {
        int[] a = new int[2];
        try { return a[5]; } catch (ArrayIndexOutOfBoundsException e) { return -2; }
    }

    static int sw(int k) {
        switch (k) {
            case 1: return 10;
            case 2: return 20;
            case 100: return 7;
            default: return 0;
        }
    }

    static String greet() { return "h\u00e9llo"; }

    static int field() { Box b = new Box(); b.v = 5; return b.get() + Calc.K; }

    static double dm(double x) { return x * x / 2.0 + 1.5; }

    static int shifts(int x) { return (x << 3) ^ (x >>> 1) ^ (x >> 2); }

    static int idivm(int a, int b) { return a / b; }

    static int d2i(double d) { return (int) d; }

    static int virt() { Shape s = new Square(); return s.area(); }

    static int bump() { return ++counter; }

    static int npe() { String s = null; try { return s.length(); } catch (NullPointerException e) { return -3; } }

    static int boom(int d) { return 10 / d; }

    static class Box {
        int v;
        int get() { return v; }
    }
}

interface Shape {
    int area();
}

class Square implements Shape {
    public int area() { return 4; }
}
