package interp;

import java.util.TimerTask;

import interp.Model.*;

/**
 * Host-side TimerTask that forwards run() into an interpreted subclass.
 * Created by Interp when an interpreted class's constructor chain reaches TimerTask.<init>.
 */
final class TimerTaskHost extends TimerTask {

    private final Interp ip;
    final JObject o;

    TimerTaskHost(Interp ip, JObject o) {
        this.ip = ip;
        this.o = o;
    }

    @Override
    public void run() {
        ip.invokeVirtual(182, o, o.cls.name, "run", "()V", new Object[0]);
    }
}
