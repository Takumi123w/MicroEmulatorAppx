package interp;

import interp.Model.*;

/** Main dispatch loop: runs one interpreted method until it returns. */
final class Exec {

    private Exec() {}

    static Object run(Interp ip, JMethod m, Object[] locals) {
        // a synchronized method holds the monitor of `this` (or of its class when static) for the whole call
        Object lock = m.isSynchronized ? (m.isStatic ? m.owner : locals[0]) : null;
        if (lock == null) return runFrame(ip, m, locals);
        Monitors.enter(lock);
        try {
            return runFrame(ip, m, locals);
        } finally {
            Monitors.exit(lock);
        }
    }

    private static Object runFrame(Interp ip, JMethod m, Object[] locals) {
        Frame f = new Frame(m, locals);
        while (!f.returned) {
            f.ipc = f.pc;
            try {
                int op = f.code[f.pc] & 0xff;
                if (op <= 152) DataOps.step(f, op);
                else Flow.step(ip, f, op);
            } catch (Throwable t) {
                Object ex = (t instanceof JavaThrow) ? ((JavaThrow) t).obj : t;
                int h = ip.findHandler(m, f.ipc, ex);
                if (h < 0) {
                    // an exception no interpreted handler caught: log the MIDlet method it leaves
                    System.err.println("[IDE]   in " + m.owner.name + "." + m.name + m.desc
                            + " at pc " + f.ipc + " (" + (ex == null ? "null" : ex.getClass().getName()) + ")");
                    if (t instanceof NullPointerException) t.printStackTrace();
                    throw t;
                }
                f.sp = 0;
                f.push(ex);
                f.pc = h;
            }
        }
        return f.ret;
    }
}
