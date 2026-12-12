package java.util;

// CLDC TimerTask: a Runnable that a Timer runs once or repeatedly.
public abstract class TimerTask implements Runnable {
    boolean cancelled;
    long nextTime;
    long period;

    protected TimerTask() {
    }

    public abstract void run();

    public boolean cancel() {
        boolean wasScheduled = !cancelled && nextTime != 0;
        cancelled = true;
        return wasScheduled;
    }
}
