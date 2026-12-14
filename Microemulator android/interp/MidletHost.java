package interp;

import javax.microedition.midlet.MIDlet;
import javax.microedition.midlet.MIDletStateChangeException;

import interp.Model.*;

/**
 * Host-side MIDlet that forwards lifecycle calls into an interpreted subclass.
 * Created by Interp when an interpreted class's constructor chain reaches MIDlet.<init>.
 */
final class MidletHost extends MIDlet {

    private final Interp ip;
    final JObject o;

    MidletHost(Interp ip, JObject o) {
        this.ip = ip;
        this.o = o;
    }

    private Object call(String name, String desc, Object... args) {
        return ip.invokeVirtual(182, o, o.cls.name, name, desc, args);
    }

    @Override
    protected void startApp() throws MIDletStateChangeException {
        call("startApp", "()V");
    }

    @Override
    protected void pauseApp() {
        call("pauseApp", "()V");
    }

    @Override
    protected void destroyApp(boolean unconditional) throws MIDletStateChangeException {
        // boolean travels as Integer on the interpreter stack
        call("destroyApp", "(Z)V", Integer.valueOf(unconditional ? 1 : 0));
    }
}
