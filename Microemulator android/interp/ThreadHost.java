package interp;

import interp.Model.*;

/**
 * Host-side Thread for an interpreted class that extends Thread.
 * run() calls the interpreted run() when the class defines one, otherwise the Runnable target.
 * Created by Interp when an interpreted class's constructor chain reaches Thread.<init>.
 */
final class ThreadHost extends Thread {

    private final Interp ip;
    final JObject o;
    private final Object target;   // interpreted object, host Runnable, or null

    ThreadHost(Interp ip, JObject o, Object target) {
        this.ip = ip;
        this.o = o;
        this.target = target;
    }

    @Override
    public void run() {
        if (ip.findMethod(o.cls, "run", "()V") != null) {
            ip.invokeVirtual(182, o, o.cls.name, "run", "()V", new Object[0]);
        } else if (target instanceof JObject) {
            JObject t = (JObject) target;
            ip.invokeVirtual(182, t, t.cls.name, "run", "()V", new Object[0]);
        } else if (target instanceof Runnable) {
            ((Runnable) target).run();
        }
    }
}
