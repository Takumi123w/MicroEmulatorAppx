package interp;

import java.lang.ref.Reference;
import java.lang.ref.ReferenceQueue;
import java.lang.ref.WeakReference;
import java.util.HashMap;
import java.util.Map;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.locks.Condition;
import java.util.concurrent.locks.ReentrantLock;

/**
 * Object monitors for interpreted code.
 *
 * The interpreter executes monitorenter/monitorexit as separate steps, which the JVM's own
 * synchronized cannot express, so every lock is a reentrant lock kept in an identity-keyed weak map.
 * Object.wait/notify/notifyAll called from interpreted code are routed here too, so they follow the
 * same rules as the real thing (IllegalMonitorStateException when the lock is not held).
 */
final class Monitors {

    private Monitors() {}

    private static final class Mon {
        final ReentrantLock lock = new ReentrantLock();
        final Condition cond = lock.newCondition();
    }

    /** Weak, identity-based key: equals/hashCode of the locked object (Vector, String...) are never used. */
    private static final class Key extends WeakReference<Object> {
        final int hash;

        Key(Object o, ReferenceQueue<Object> q) {
            super(o, q);
            hash = System.identityHashCode(o);
        }

        Key(Object o) {
            super(o);
            hash = System.identityHashCode(o);
        }

        @Override public int hashCode() { return hash; }

        @Override public boolean equals(Object x) {
            if (this == x) return true;
            if (!(x instanceof Key)) return false;
            Object a = get();
            return a != null && a == ((Key) x).get();
        }
    }

    private static final Map<Key, Mon> MONS = new HashMap<>();
    private static final ReferenceQueue<Object> QUEUE = new ReferenceQueue<>();

    private static Mon mon(Object o) {
        synchronized (MONS) {
            Reference<?> dead;
            while ((dead = QUEUE.poll()) != null) MONS.remove(dead);
            Mon m = MONS.get(new Key(o));
            if (m == null) {
                m = new Mon();
                MONS.put(new Key(o, QUEUE), m);
            }
            return m;
        }
    }

    static void enter(Object o) {
        if (o == null) throw new NullPointerException("monitorenter");
        mon(o).lock.lock();
    }

    static void exit(Object o) {
        if (o == null) throw new NullPointerException("monitorexit");
        mon(o).lock.unlock();   // throws IllegalMonitorStateException when not held, like the JVM
    }

    /** True for the Object.wait/notify/notifyAll methods (all final, so they cannot be overridden). */
    static boolean isMonitorCall(String name, String desc) {
        switch (name + desc) {
            case "wait()V": case "wait(J)V": case "wait(JI)V":
            case "notify()V": case "notifyAll()V":
                return true;
            default:
                return false;
        }
    }

    /** Runs wait/notify/notifyAll on `recv`; the caller has checked isMonitorCall. */
    static Object call(Object recv, String name, Object[] args) {
        Mon m = mon(recv);
        if (name.equals("wait")) {
            if (!m.lock.isHeldByCurrentThread())
                throw new IllegalMonitorStateException("object not locked by thread before wait()");
            long ms = args.length > 0 ? ((Number) args[0]).longValue() : 0L;
            int ns = args.length > 1 ? ((Number) args[1]).intValue() : 0;
            if (ms < 0) throw new IllegalArgumentException("timeout value is negative");
            try {
                if (ms == 0 && ns == 0) {
                    m.cond.await();
                } else {
                    long n = TimeUnit.MILLISECONDS.toNanos(ms);
                    if (n < Long.MAX_VALUE - ns) n += ns;
                    m.cond.awaitNanos(n);
                }
            } catch (InterruptedException e) {
                throw Host.rethrow(e);
            }
            return null;
        }
        if (!m.lock.isHeldByCurrentThread())
            throw new IllegalMonitorStateException("object not locked by thread before " + name + "()");
        if (name.equals("notifyAll")) m.cond.signalAll(); else m.cond.signal();
        return null;
    }
}
