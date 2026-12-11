package interp;

import java.lang.reflect.*;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.ConcurrentMap;

/**
 * Bridge to real (host) Java classes via reflection (part 2 of 4).
 *
 * Every lookup result is cached. A running MIDlet goes through this bridge for all library calls
 * (drawing, strings, collections, I/O...), so re-parsing descriptors and re-running getMethod/
 * getField for each call used to dominate emulator CPU time. The cached values are immutable, and
 * the maps are concurrent because interpreted threads run on independent host threads.
 */
public final class Host {

    private Host() {}

    private static final ConcurrentMap<String, Class<?>> CLASSES = new ConcurrentHashMap<>();
    private static final ConcurrentMap<String, Class<?>[]> PARAM_CLASSES = new ConcurrentHashMap<>();
    private static final ConcurrentMap<MethodKey, Method> METHODS = new ConcurrentHashMap<>();
    private static final ConcurrentMap<String, Field> FIELDS = new ConcurrentHashMap<>();

    public static Class<?> loadClass(String dotted) {
        Class<?> c = CLASSES.get(dotted);
        if (c != null) return c;
        try {
            c = Class.forName(dotted, false, Host.class.getClassLoader());
            CLASSES.put(dotted, c);
            return c;
        } catch (ClassNotFoundException e) {
            throw new NoClassDefFoundError(dotted);
        }
    }

    /** Internal name (java/lang/String) or array descriptor to a Class. */
    public static Class<?> cls(String internal) {
        // Cache with the internal name: the dotted form is only needed on a cache miss.
        Class<?> c = CLASSES.get(internal);
        if (c != null) return c;
        c = loadClass(internal.replace('/', '.'));
        CLASSES.put(internal, c);
        return c;
    }

    public static Class<?> clsOrNull(String internal) {
        try {
            return cls(internal);
        } catch (NoClassDefFoundError e) {
            return null;
        }
    }

    static Class<?> typeClass(String d) {
        switch (d.charAt(0)) {
            case 'I': return int.class;
            case 'J': return long.class;
            case 'F': return float.class;
            case 'D': return double.class;
            case 'Z': return boolean.class;
            case 'B': return byte.class;
            case 'C': return char.class;
            case 'S': return short.class;
            case '[': return loadClass(d.replace('/', '.'));
            default:  return loadClass(d.substring(1, d.length() - 1).replace('/', '.'));
        }
    }

    static Class<?>[] paramClasses(String desc) {
        Class<?>[] out = PARAM_CLASSES.get(desc);
        if (out != null) return out;
        String[] ps = Model.paramDescs(desc);
        out = new Class<?>[ps.length];
        for (int i = 0; i < ps.length; i++) out[i] = typeClass(ps[i]);
        PARAM_CLASSES.put(desc, out);
        return out;
    }

    /** Interpreter int-like values (Integer) become boolean/char/byte/short when the host needs them. */
    public static Object toHost(Object v, Class<?> t) {
        // Arguments may already be converted (e.g. Boolean from Interp.convertArg), so accept both forms
        if (t == boolean.class) return v instanceof Boolean ? v : intOf(v) != 0;
        if (t == char.class) return (char) intOf(v);
        if (t == byte.class) return (byte) intOf(v);
        if (t == short.class) return (short) intOf(v);
        if (t == int.class && v instanceof Boolean) return intOf(v);
        return v;
    }

    private static int intOf(Object v) {
        if (v instanceof Boolean) return ((Boolean) v) ? 1 : 0;
        if (v instanceof Character) return (Character) v;
        return (Integer) v;
    }

    /** Host results of boolean/char/byte/short are normalized back to Integer. */
    public static Object fromHost(Object v) {
        if (v instanceof Boolean) return ((Boolean) v) ? 1 : 0;
        if (v instanceof Character) return (int) ((Character) v).charValue();
        if (v instanceof Byte) return (int) ((Byte) v).byteValue();
        if (v instanceof Short) return (int) ((Short) v).shortValue();
        return v;
    }

    public static RuntimeException rethrow(Throwable t) {
        if (t instanceof RuntimeException) return (RuntimeException) t;
        if (t instanceof Error) throw (Error) t;
        return new Model.JavaThrow(t);
    }

    /** Identity of a reflected method: declaring/starting class plus name and descriptor. */
    private static final class MethodKey {
        final Class<?> cls;
        final String name, desc;
        final int hash;

        MethodKey(Class<?> cls, String name, String desc) {
            this.cls = cls;
            this.name = name;
            this.desc = desc;
            this.hash = 31 * (31 * System.identityHashCode(cls) + name.hashCode()) + desc.hashCode();
        }

        @Override public int hashCode() { return hash; }

        @Override public boolean equals(Object o) {
            if (!(o instanceof MethodKey)) return false;
            MethodKey k = (MethodKey) o;
            return cls == k.cls && name.equals(k.name) && desc.equals(k.desc);
        }
    }

    public static Method find(Class<?> c, String name, String desc) {
        MethodKey key = new MethodKey(c, name, desc);
        Method cached = METHODS.get(key);
        if (cached != null) return cached;
        Class<?>[] ps = paramClasses(desc);
        Method m;
        try {
            m = c.getMethod(name, ps);            // public, including inherited
        } catch (NoSuchMethodException e) {
            // protected or package methods (e.g. Observable.setChanged): walk the class chain
            m = null;
            for (Class<?> k = c; k != null; k = k.getSuperclass()) {
                try {
                    m = k.getDeclaredMethod(name, ps);
                    m.setAccessible(true);
                    break;
                } catch (NoSuchMethodException ignored) {
                    // try the superclass
                } catch (RuntimeException ignored) {
                    // setAccessible refused: keep looking
                    m = null;
                }
            }
            if (m == null) throw new NoSuchMethodError(c.getName() + "." + name + desc);
        }
        METHODS.put(key, m);
        return m;
    }

    public static Field field(String owner, String name) {
        String key = owner + '.' + name;
        Field cached = FIELDS.get(key);
        if (cached != null) return cached;
        try {
            Field f = cls(owner).getField(name);
            FIELDS.put(key, f);
            return f;
        } catch (NoSuchFieldException e) {
            throw new NoSuchFieldError(owner + "." + name);
        }
    }

    public static Object invoke(Method m, Object recv, Object[] args) {
        Class<?>[] pts = m.getParameterTypes();
        Object[] hargs = new Object[args.length];
        for (int i = 0; i < args.length; i++) hargs[i] = toHost(args[i], pts[i]);
        return invokeConverted(m, recv, hargs);
    }

    /** Invokes with arguments that Interp.hostArgs has already converted to host types. */
    public static Object invokeConverted(Method m, Object recv, Object[] hargs) {
        try {
            Object r = m.invoke(recv, hargs);
            if (r == null && java.io.InputStream.class.isAssignableFrom(m.getReturnType())) {
                // a null stream usually means a missing resource or file; the MIDlet then fails further on
                StringBuilder sb = new StringBuilder("[IDE] null stream from ").append(m.getDeclaringClass().getName())
                        .append('.').append(m.getName()).append('(');
                for (int i = 0; i < hargs.length; i++) sb.append(i > 0 ? ", " : "").append(hargs[i]);
                System.err.println(sb.append(')'));
            }
            return fromHost(r);
        } catch (InvocationTargetException e) {
            throw rethrow(e.getCause());
        } catch (IllegalAccessException e) {
            throw new IllegalStateException(e);
        }
    }

    public static Object newInstance(String owner, String desc, Object[] args) {
        Class<?> c = cls(owner);
        try {
            Constructor<?> k = c.getConstructor(paramClasses(desc));
            Class<?>[] pts = k.getParameterTypes();
            Object[] hargs = new Object[args.length];
            for (int i = 0; i < args.length; i++) hargs[i] = toHost(args[i], pts[i]);
            return k.newInstance(hargs);
        } catch (NoSuchMethodException e) {
            throw new NoSuchMethodError(owner + ".<init>" + desc);
        } catch (InvocationTargetException e) {
            throw rethrow(e.getCause());
        } catch (InstantiationException | IllegalAccessException e) {
            throw new IllegalStateException(e);
        }
    }
}
