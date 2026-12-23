import java.util.Timer;
import java.util.TimerTask;

// Timing behaviour of Runtime/src Timer: a periodic task runs on the timer thread until cancelled.
// Counts depend on scheduling, so the test asserts properties: several runs happen, and none after cancel.
public class RtTimerRun {
    static int ticks;

    public static String run() throws InterruptedException {
        Timer t = new Timer();
        t.schedule(new TimerTask() {
            public void run() {
                ticks++;
            }
        }, 0L, 20L);
        Thread.sleep(300);
        int before = ticks;
        t.cancel();
        Thread.sleep(60);
        int settled = ticks;
        Thread.sleep(150);
        int later = ticks;
        return (before >= 3 ? "ran" : "few") + ":" + (settled == later ? "stopped" : "still");
    }
}
