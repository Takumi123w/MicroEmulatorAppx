// Threads, synchronized blocks, and java.util.Timer. Outputs are deterministic: threads are joined by polling.
import java.util.Timer;
import java.util.TimerTask;

public class ThreadTests {
    static final Object LOCK = new Object();
    static int shared;

    static class Worker implements Runnable {
        final int loops;
        volatile boolean done;

        Worker(int loops) { this.loops = loops; }

        public void run() {
            for (int i = 0; i < loops; i++) {
                synchronized (LOCK) {
                    shared++;
                }
                if (i % 16 == 0) pause(1);
            }
            done = true;
        }
    }

    static void pause(long ms) {
        try {
            Thread.sleep(ms);
        } catch (InterruptedException e) {
        }
    }

    public static String run() {
        StringBuffer out = new StringBuffer();
        Worker a = new Worker(200);
        Worker b = new Worker(300);
        new Thread(a).start();
        new Thread(b).start();
        int polls = 0;
        while (!a.done || !b.done) {
            pause(2);
            polls++;
        }
        out.append("shared ").append(shared).append('\n');
        out.append("both done ").append(polls > 0).append('\n');

        final int[] ticks = new int[1];
        Timer timer = new Timer();
        timer.schedule(new TimerTask() {
            public void run() {
                synchronized (LOCK) {
                    ticks[0]++;
                }
            }
        }, 0, 5);
        pause(60);
        timer.cancel();
        pause(20);
        int atCancel;
        synchronized (LOCK) {
            atCancel = ticks[0];
        }
        pause(40);
        int later;
        synchronized (LOCK) {
            later = ticks[0];
        }
        out.append("ticked ").append(atCancel > 0).append('\n');
        out.append("stopped ").append(atCancel == later).append('\n');

        // A one-shot task runs exactly once.
        final int[] once = new int[1];
        Timer t2 = new Timer();
        t2.schedule(new TimerTask() {
            public void run() {
                synchronized (LOCK) {
                    once[0]++;
                }
            }
        }, 10);
        pause(80);
        t2.cancel();
        int onceCount;
        synchronized (LOCK) {
            onceCount = once[0];
        }
        out.append("once ").append(onceCount).append('\n');
        return out.toString();
    }
}
