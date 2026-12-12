package java.util;

// CLDC Timer: one background thread runs scheduled TimerTasks in time order.
public class Timer {
    private final Vector tasks = new Vector();
    private boolean cancelled;

    public Timer() {
        new Thread(new Runnable() {
            public void run() {
                loop();
            }
        }).start();
    }

    public void schedule(TimerTask task, long delay) {
        schedule(task, delay, 0);
    }

    public void schedule(TimerTask task, long delay, long period) {
        if (delay < 0) throw new IllegalArgumentException("Negative delay.");
        if (period < 0) throw new IllegalArgumentException("Non-positive period.");
        synchronized (this) {
            if (cancelled) throw new IllegalStateException("Timer already cancelled.");
            if (task.nextTime != 0 || task.cancelled) throw new IllegalStateException("Task already scheduled or cancelled");
            task.nextTime = System.currentTimeMillis() + delay;
            task.period = period;
            tasks.addElement(task);
        }
    }

    public void cancel() {
        synchronized (this) {
            cancelled = true;
            tasks.removeAllElements();
        }
    }

    private void loop() {
        while (true) {
            TimerTask due = null;
            long wait = 5;
            synchronized (this) {
                if (cancelled) return;
                long now = System.currentTimeMillis();
                for (int i = tasks.size() - 1; i >= 0; i--) {
                    TimerTask t = (TimerTask) tasks.elementAt(i);
                    if (t.cancelled) {
                        tasks.removeElementAt(i);
                        continue;
                    }
                    if (t.nextTime <= now) {
                        due = t;
                        break;
                    }
                    long untilDue = t.nextTime - now;
                    if (untilDue < wait) wait = untilDue;
                }
                if (due != null) {
                    if (due.period == 0) {
                        tasks.removeElement(due);
                        due.nextTime = 0;
                    } else {
                        due.nextTime = now + due.period;
                    }
                }
            }
            if (due != null) {
                if (!due.cancelled) due.run();
            } else {
                try {
                    Thread.sleep(wait);
                } catch (InterruptedException e) {
                    return;
                }
            }
        }
    }
}
