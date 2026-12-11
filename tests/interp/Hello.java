public class Hello extends Base implements Runnable {
    static int counter = 42;
    static final String GREETING = "héllo \u0000 world";
    static long big = 1234567890123L;
    public void run() { counter++; }
    public static int add(int a, long b, String[] c) { return a + (int) b; }
}
class Base { }
