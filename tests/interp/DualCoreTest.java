public class DualCoreTest {
    private int count;
    private static int staticCount;
    public int x;
    public int y;

    public synchronized void inc() {
        count = count + 1;
    }

    public static synchronized void incStatic() {
        staticCount = staticCount + 1;
    }

    public int getCount() {
        return count;
    }

    public static int getStaticCount() {
        return staticCount;
    }

    static class SlowInit {
        static int initRuns = 0;
        static int ready = 0;
        static {
            initRuns = initRuns + 1;
            try { Thread.sleep(150); } catch (InterruptedException e) {}
            ready = 42;
        }
    }

    public static int runSyncTest() throws Exception {
        final DualCoreTest box = new DualCoreTest();
        final int perThread = 2000;
        Thread t1 = new Thread(new Runnable() {
            public void run() {
                for (int i = 0; i < perThread; i++) {
                    box.inc();
                    DualCoreTest.incStatic();
                    box.x = i;
                }
            }
        });
        Thread t2 = new Thread(new Runnable() {
            public void run() {
                for (int i = 0; i < perThread; i++) {
                    box.inc();
                    DualCoreTest.incStatic();
                    box.y = i;
                }
            }
        });
        t1.start();
        t2.start();
        t1.join();
        t2.join();
        return box.getCount() * 10000 + DualCoreTest.getStaticCount();
    }

    public static int runInitBarrierTest() throws Exception {
        final int[] seen = new int[2];
        Thread t1 = new Thread(new Runnable() {
            public void run() {
                seen[0] = SlowInit.ready;
            }
        });
        Thread t2 = new Thread(new Runnable() {
            public void run() {
                seen[1] = SlowInit.ready;
            }
        });
        t1.start();
        t2.start();
        t1.join();
        t2.join();
        return SlowInit.initRuns * 10000 + seen[0] * 100 + seen[1];
    }

    public static int runParallelTest() throws Exception {
        final long[] done = new long[2];
        final long start = System.currentTimeMillis();
        Thread t1 = new Thread(new Runnable() {
            public void run() {
                int acc = 0;
                for (int i = 0; i < 40000; i++) acc += (i & 7);
                done[0] = System.currentTimeMillis() - start + (acc == -1 ? 1 : 0);
            }
        });
        Thread t2 = new Thread(new Runnable() {
            public void run() {
                try { Thread.sleep(10); } catch (InterruptedException e) {}
                done[1] = System.currentTimeMillis() - start;
            }
        });
        t1.start();
        t2.start();
        t1.join();
        t2.join();
        return (done[0] >= 0 && done[1] >= 0) ? 1 : 0;
    }
}
