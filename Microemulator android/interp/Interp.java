package interp;

import java.io.IOException;
import java.lang.reflect.*;
import java.util.*;

import interp.Model.*;

/** Runtime: invocation, objects, statics, exceptions (part 4 of 4). Opcode loop is in Exec. */
public final class Interp {

    final Model model = new Model();

    public void loadJar(String path) throws IOException { model.loadJar(path); }

    /** Resource from the midlet jar as a stream, or null when the jar has no such entry. */
    public java.io.InputStream openResource(String name) throws IOException {
        byte[] b = model.resourceBytes(name);
        if (b != null) return new java.io.ByteArrayInputStream(b);
        // not in the jar: look for a loose file next to it (e.g. Download/l/en for /l/en)
        if (model.jarPath != null) {
            java.io.File dir = new java.io.File(model.jarPath).getParentFile();
            java.io.File f = new java.io.File(dir, name.startsWith("/") ? name.substring(1) : name);
            if (dir != null && f.isFile()) {
                System.err.println("[IDE] resource " + name + " read from " + f);
                return new java.io.FileInputStream(f);
            }
        }
        return null;
    }

    public void runMain(String className, String[] args) {
        JClass c = model.get(className.replace('.', '/'));
        if (c == null) throw new IllegalArgumentException("class not found: " + className);
        ensureInit(c);
        JMethod m = findMethod(c, "main", "([Ljava/lang/String;)V");
        if (m == null) throw new NoSuchMethodError("main");
        Exec.run(this, m, makeLocals(m, null, new Object[] { args }));
    }

    /**
     * Looks up a MIDlet class by its manifest name. A manifest built from a folder path
     * (e.g. "src.Class1" for a class compiled into the default package) will not match the class
     * in the jar, so leading segments are dropped one at a time until a class is found.
     */
    private JClass findMainClass(String className) {
        String name = className.trim().replace('\\', '.').replace('/', '.');
        while (true) {
            JClass c = model.get(name.replace('.', '/'));
            if (c != null) return c;
            int dot = name.indexOf('.');
            if (dot < 0) return null;
            name = name.substring(dot + 1);
        }
    }

    /** Creates the interpreted MIDlet and calls startApp only; the host keeps it running. */
    public void launchMidlet(String className) throws Exception {
        JClass c = findMainClass(className);
        if (c == null) throw new IllegalArgumentException("class not found: " + className);
        ensureInit(c);
        JObject o = newObject(c);
        JMethod init = findDeclared(c, "<init>", "()V");
        if (init == null) throw new NoSuchMethodError(className + ".<init>()V");
        Exec.run(this, init, makeLocals(init, o, new Object[0]));
        if (!(o.host instanceof MidletHost)) throw new IllegalStateException(className + " is not a MIDlet");
        // start through the core so MIDletBridge knows the current MIDlet
        org.microemu.MIDletBridge.getMIDletAccess((javax.microedition.midlet.MIDlet) o.host).startApp();
    }

    /** Creates the interpreted MIDlet, then drives startApp / pauseApp / destroyApp through the host side. */
    public void startMidlet(String className) throws Exception {
        JClass c = findMainClass(className);
        if (c == null) throw new IllegalArgumentException("class not found: " + className);
        ensureInit(c);
        JObject o = newObject(c);
        JMethod init = findDeclared(c, "<init>", "()V");
        if (init == null) throw new NoSuchMethodError(className + ".<init>()V");
        Exec.run(this, init, makeLocals(init, o, new Object[0]));
        if (!(o.host instanceof MidletHost)) throw new IllegalStateException(className + " is not a MIDlet");
        MidletHost h = (MidletHost) o.host;
        h.startApp();
        h.pauseApp();
        h.destroyApp(false);
    }

    // ---------- method lookup ----------

    /** Sentinel stored in methodCache for "no such method", so negative lookups are cached too. */
    private static final JMethod NO_METHOD = new JMethod();

    /** Walks superclasses; returns the first method with a body. Results are cached per class. */
    JMethod findMethod(JClass c, String name, String desc) {
        String key = name + desc;
        JMethod cached = c.methodCache.get(key);
        if (cached != null) return cached == NO_METHOD ? null : cached;
        JMethod found = null;
        for (JClass k = c; k != null && found == null; k = k.superClass)
            for (JMethod m : k.methods)
                if (m.code != null && m.name.equals(name) && m.desc.equals(desc)) { found = m; break; }
        // default methods inherited from interfaces (searched after the class chain)
        if (found == null) {
            for (JClass k = c; k != null && found == null; k = k.superClass)
                for (String i : k.interfaces) {
                    JClass ic = model.get(i);
                    if (ic == null) continue;
                    JMethod m = findMethod(ic, name, desc);
                    if (m != null && !m.isStatic) { found = m; break; }
                }
        }
        c.methodCache.put(key, found == null ? NO_METHOD : found);
        return found;
    }

    /** Only the class itself (used for constructors and clinit). */
    static JMethod findDeclared(JClass c, String name, String desc) {
        for (JMethod m : c.methods)
            if (m.name.equals(name) && m.desc.equals(desc)) return m;
        return null;
    }

    static Object[] makeLocals(JMethod m, Object recv, Object[] args) {
        Object[] locals = new Object[Math.max(m.maxLocals, 1)];
        int idx = 0;
        if (!m.isStatic) locals[idx++] = recv;
        for (int i = 0; i < args.length; i++) {
            locals[idx] = args[i];
            idx += Model.isWideDesc(m.params[i]) ? 2 : 1;
        }
        return locals;
    }

    // ---------- class init and objects ----------

    void ensureInit(JClass c) {
        if (c.initialized) return;
        c.initialized = true;
        if (c.superClass != null) ensureInit(c.superClass);
        JMethod clinit = findDeclared(c, "<clinit>", "()V");
        if (clinit != null) Exec.run(this, clinit, makeLocals(clinit, null, new Object[0]));
    }

    JObject newObject(JClass c) {
        JObject o = new JObject(c);
        for (JClass k = c; k != null; k = k.superClass)
            for (String[] f : k.instFields) o.fields.put(f[0], Model.defaultValue(f[1]));
        return o;
    }

    /** invokespecial <init>. Replaces an Uninit placeholder with the real host object. */
    void initObject(Object recv, String owner, String desc, Object[] args,
                    Object[] stack, int sp, Object[] locals) {
        if (recv instanceof JObject) {
            JClass c = model.get(owner);
            if (c == null) {
                if (owner.equals("java/lang/Object")) return;
                if (owner.equals("javax/microedition/lcdui/Canvas")
                        || owner.equals("javax/microedition/lcdui/game/GameCanvas")) {
                    JObject jo = (JObject) recv;
                    jo.host = new CanvasHost(this, jo);
                    return;
                }
                if (owner.equals("javax/microedition/midlet/MIDlet")) {
                    JObject jo = (JObject) recv;
                    jo.host = new MidletHost(this, jo);
                    return;
                }
                if (owner.equals("java/lang/Thread")) {
                    JObject jo = (JObject) recv;
                    // Thread(Runnable) passes its target along; other constructors ignore arguments
                    Object target = desc.equals("(Ljava/lang/Runnable;)V") ? args[0] : null;
                    jo.host = new ThreadHost(this, jo, target);
                    return;
                }
                if (owner.equals("java/util/TimerTask")) {
                    JObject jo = (JObject) recv;
                    jo.host = new TimerTaskHost(this, jo);
                    return;
                }
                // Abstract library superclasses (e.g. java.io.Reader) cannot be instantiated as a delegate.
                // The interpreted subclass implements its own methods, so no host is needed.
                if (java.lang.reflect.Modifier.isAbstract(Host.cls(owner).getModifiers())) {
                    return;
                }
                // Any other library superclass: build a host delegate from the matching constructor.
                // Calls the interpreted code makes on inherited methods pass through to it.
                // Classes the library calls back into (e.g. run()) need an explicit host like ThreadHost.
                JObject jo = (JObject) recv;
                jo.host = newHostObject(owner, desc, args);
                return;
            }
            JMethod m = findDeclared(c, "<init>", desc);
            if (m == null) throw new NoSuchMethodError(owner + ".<init>" + desc);
            Exec.run(this, m, makeLocals(m, recv, args));
            return;
        }
        if (recv instanceof Uninit) {
            Object obj = newHostObject(((Uninit) recv).cls, desc, args);
            replaceRef(stack, sp, locals, recv, obj);
            return;
        }
        throw new IllegalStateException("bad constructor receiver: " + recv);
    }

    /** `new` of a host class. Constructor arguments get the same conversion as method calls. */
    Object newHostObject(String owner, String desc, Object[] args) {
        Class<?> c = Host.cls(owner);
        try {
            Constructor<?> k;
            try {
                k = c.getConstructor(Host.paramClasses(desc));
            } catch (NoSuchMethodException pub) {
                // protected constructors are used by subclasses; the interpreter acts as the subclass
                k = c.getDeclaredConstructor(Host.paramClasses(desc));
                k.setAccessible(true);
            }
            return k.newInstance(hostArgs(k.getParameterTypes(), args));
        } catch (NoSuchMethodException e) {
            throw new NoSuchMethodError(owner + ".<init>" + desc);
        } catch (InvocationTargetException e) {
            // name the host constructor that failed and keep the real cause visible in the log
            Throwable cause = e.getCause() != null ? e.getCause() : e;
            System.err.println("[IDE] host constructor failed: " + owner + ".<init>" + desc + " -> " + cause);
            cause.printStackTrace();
            throw Host.rethrow(cause);
        } catch (InstantiationException | IllegalAccessException e) {
            throw new IllegalStateException(e);
        }
    }

    static void replaceRef(Object[] stack, int sp, Object[] locals, Object oldRef, Object newRef) {
        for (int i = 0; i < sp; i++) if (stack[i] == oldRef) stack[i] = newRef;
        for (int i = 0; i < locals.length; i++) if (locals[i] == oldRef) locals[i] = newRef;
    }

    // ---------- statics and fields ----------

    /** Class that actually declares a static field (walks the superclass chain once per field). */
    private JClass staticOwner(JClass c, String name) {
        JClass owner = c.staticOwnerCache.get(name);
        if (owner != null) return owner == NO_CLASS ? null : owner;
        for (JClass k = c; k != null; k = k.superClass) {
            if (k.statics.containsKey(name)) {
                c.staticOwnerCache.put(name, k);
                return k;
            }
        }
        c.staticOwnerCache.put(name, NO_CLASS);
        return null;
    }

    private static final JClass NO_CLASS = new JClass("<no field>");

    Object getStatic(String owner, String name) {
        JClass c = model.get(owner);
        if (c != null) {
            ensureInit(c);
            JClass decl = staticOwner(c, name);
            if (decl != null) return decl.statics.get(name);
            throw new NoSuchFieldError(owner + "." + name);
        }
        try {
            return Host.fromHost(Host.field(owner, name).get(null));
        } catch (IllegalAccessException e) {
            throw new IllegalStateException(e);
        }
    }

    void putStatic(String owner, String name, Object v) {
        JClass c = model.get(owner);
        if (c != null) {
            ensureInit(c);
            JClass decl = staticOwner(c, name);
            if (decl != null) { decl.statics.put(name, v); return; }
            throw new NoSuchFieldError(owner + "." + name);
        }
        Field f = Host.field(owner, name);
        try {
            f.set(null, Host.toHost(v, f.getType()));
        } catch (IllegalAccessException e) {
            throw new IllegalStateException(e);
        }
    }

    static Object getField(Object o, String name) {
        if (o == null) throw new NullPointerException(name);
        if (o instanceof JObject) return ((JObject) o).fields.get(name);
        try {
            return Host.fromHost(o.getClass().getField(name).get(o));
        } catch (NoSuchFieldException | IllegalAccessException e) {
            throw new IllegalStateException(e);
        }
    }

    static void putField(Object o, String name, Object v) {
        if (o == null) throw new NullPointerException(name);
        if (o instanceof JObject) { ((JObject) o).fields.put(name, v); return; }
        try {
            Field f = o.getClass().getField(name);
            f.set(o, Host.toHost(v, f.getType()));
        } catch (NoSuchFieldException | IllegalAccessException e) {
            throw new IllegalStateException(e);
        }
    }

    // ---------- invocation ----------

    Object invokeStatic(String owner, String name, String desc, Object[] args) {
        JClass c = model.get(owner);
        if (c != null) {
            ensureInit(c);
            JMethod m = findMethod(c, name, desc);
            if (m == null) throw new NoSuchMethodError(owner + "." + name + desc);
            return Exec.run(this, m, makeLocals(m, null, args));
        }
        Method hm = Host.find(Host.cls(owner), name, desc);
        return Host.invokeConverted(hm, null, hostArgs(hm, args));
    }

    Object invokeVirtual(int op, Object recv, String owner, String name, String desc, Object[] args) {
        if (recv == null) throw new NullPointerException(owner + "." + name);
        // wait/notify/notifyAll use the interpreter's own monitors (monitorenter/exit are not real JVM locks)
        if (Monitors.isMonitorCall(name, desc)) return Monitors.call(recv, name, args);
        if (recv instanceof JObject) {
            JObject o = (JObject) recv;
            JClass start = (op == 183) ? model.get(owner) : o.cls;   // invokespecial starts at owner
            if (start != null) {
                JMethod m = findMethod(start, name, desc);
                if (m != null) return Exec.run(this, m, makeLocals(m, recv, args));
            }
            if (o.host != null) {
                Method hm = Host.find(o.host.getClass(), name, desc);
                return Host.invokeConverted(hm, o.host, hostArgs(hm, args));
            }
            return objectMethod(o, name, desc);
        }
        // Class.getResourceAsStream must read from the MIDlet jar; the host Class only sees the Android app
        if (recv instanceof Class && name.equals("getResourceAsStream")
                && desc.equals("(Ljava/lang/String;)Ljava/io/InputStream;") && args[0] instanceof String) {
            try {
                java.io.InputStream in = openResource((String) args[0]);
                if (in != null) return in;
                List<String> names = model.resourceNames();
                System.err.println("[IDE] resource " + args[0] + " not found in " + model.jarPath
                        + " (" + names.size() + " non-class entries): "
                        + (names.size() > 60 ? names.subList(0, 60) : names));
                // Lenient mode: a missing data resource reads as an empty file instead of null, so a MIDlet whose
                // jar lost a file (e.g. a locale table) still starts. Images and classes are left alone.
                String rn = ((String) args[0]).toLowerCase();
                if (!rn.endsWith(".png") && !rn.endsWith(".jpg") && !rn.endsWith(".gif") && !rn.endsWith(".class")) {
                    System.err.println("[IDE] returning an empty stream for missing resource " + args[0]);
                    return new java.io.ByteArrayInputStream(new byte[0]);
                }
            } catch (IOException e) {
                System.err.println("[IDE] resource " + args[0] + " unreadable: " + e);
            }
        }
        Class<?> hc = Host.clsOrNull(owner);
        if (hc == null) hc = recv.getClass();
        Method hm = Host.find(hc, name, desc);
        return Host.invokeConverted(hm, recv, hostArgs(hm, args));
    }

    /**
     * Converts interpreted arguments for a host call. An interpreted object is passed as its host
     * delegate when the parameter is a class the delegate extends. When the parameter is an interface
     * the object implements (e.g. CommandListener), a Proxy forwards the host's calls back into it.
     */
    Object[] hostArgs(Method m, Object[] a) {
        return hostArgs(m.getParameterTypes(), a);
    }

    Object[] hostArgs(Class<?>[] pts, Object[] a) {
        Object[] r = new Object[a.length];
        for (int i = 0; i < a.length; i++) {
            Object v = a[i];
            Class<?> pt = pts[i];
            // interpreted arrays are Object[]; host methods need the declared element type (e.g. String[])
            if (v instanceof Object[] && pt.isArray() && !pt.isInstance(v)) {
                r[i] = typedArray((Object[]) v, pt.getComponentType());
                continue;
            }
            // bytecode creates boolean[] as byte[] (newarray T_BOOLEAN), so host code needs a real boolean[]
            if (v instanceof byte[] && pt == boolean[].class) {
                byte[] src = (byte[]) v;
                boolean[] dst = new boolean[src.length];
                for (int j = 0; j < src.length; j++) dst[j] = src[j] != 0;
                r[i] = dst;
                continue;
            }
            r[i] = Host.toHost(convertArg(v, pt), pt);
        }
        return r;
    }

    private Object typedArray(Object[] src, Class<?> elementType) {
        Object dst = java.lang.reflect.Array.newInstance(elementType, src.length);
        for (int j = 0; j < src.length; j++) {
            java.lang.reflect.Array.set(dst, j, convertArg(src[j], elementType));
        }
        return dst;
    }

    private Object convertArg(Object v, Class<?> pt) {
        // Bytecode has no boolean on the operand stack: booleans arrive as Integer 0/1.
        // Host constructors and methods declare boolean parameters, so convert to match.
        if ((pt == boolean.class || pt == Boolean.class) && v instanceof Integer) {
            return ((Integer) v) != 0;
        }
        if (pt == int.class && v instanceof Boolean) {
            return ((Boolean) v) ? 1 : 0;
        }
        if (!(v instanceof JObject)) return v;
        JObject jo = (JObject) v;
        if (jo.host != null && pt.isInstance(jo.host)) return jo.host;
        if (pt.isInterface() && isSubclassName(jo.cls, pt.getName().replace('.', '/'))) return proxyFor(jo, pt);
        return (jo.host != null) ? jo.host : v;
    }

    /** A host-side implementation of `iface` whose calls run the interpreted methods of jo. */
    private Object proxyFor(final JObject jo, Class<?> iface) {
        return Proxy.newProxyInstance(iface.getClassLoader(), new Class<?>[] { iface }, new InvocationHandler() {
            public Object invoke(Object proxy, Method method, Object[] margs) {
                if (method.getDeclaringClass() == Object.class) {
                    switch (method.getName()) {
                        case "hashCode": return System.identityHashCode(proxy);
                        case "equals": return proxy == margs[0];
                        default: return jo.cls.name + "@proxy";
                    }
                }
                Object[] args = new Object[margs == null ? 0 : margs.length];
                for (int i = 0; i < args.length; i++) args[i] = Host.fromHost(margs[i]);
                Object r = invokeVirtual(182, jo, jo.cls.name, method.getName(), descOf(method), args);
                if (method.getReturnType() == void.class) return null;
                return Host.toHost(r, method.getReturnType());
            }
        });
    }

    /** JVM method descriptor of a reflective method, e.g. (Ljava/lang/String;)V. */
    static String descOf(Method m) {
        StringBuilder sb = new StringBuilder("(");
        for (Class<?> p : m.getParameterTypes()) sb.append(descOf(p));
        return sb.append(')').append(descOf(m.getReturnType())).toString();
    }

    static String descOf(Class<?> c) {
        if (c == void.class) return "V";
        if (c == int.class) return "I";
        if (c == long.class) return "J";
        if (c == float.class) return "F";
        if (c == double.class) return "D";
        if (c == boolean.class) return "Z";
        if (c == byte.class) return "B";
        if (c == char.class) return "C";
        if (c == short.class) return "S";
        if (c.isArray()) return "[" + descOf(c.getComponentType());
        return "L" + c.getName().replace('.', '/') + ";";
    }

    /** Methods a JObject inherits from java.lang.Object (no interpreted body). */
    static Object objectMethod(JObject o, String name, String desc) {
        switch (name + desc) {
            case "hashCode()I": return System.identityHashCode(o);
            case "toString()Ljava/lang/String;":
                return o.cls.name + "@" + Integer.toHexString(System.identityHashCode(o));
            default:
                throw new AbstractMethodError(o.cls.name + "." + name + desc
                        + " (inherited from a host class; not supported yet)");
        }
    }

    // ---------- instanceof / exceptions ----------

    boolean isInstance(Object o, String cn) {
        if (cn.equals("java/lang/Object")) return true;
        if (o instanceof JObject) return isSubclassName(((JObject) o).cls, cn);
        Class<?> c = Host.clsOrNull(cn);
        return c != null && c.isInstance(o);
    }

    boolean isSubclassName(JClass c, String cn) {
        Boolean cached = c.subtypeCache.get(cn);
        if (cached != null) return cached;
        boolean found = false;
        for (JClass k = c; k != null && !found; k = k.superClass) {
            if (k.name.equals(cn)) { found = true; break; }
            for (String i : k.interfaces) {
                if (i.equals(cn)) { found = true; break; }
                JClass ic = model.get(i);
                if (ic != null && isSubclassName(ic, cn)) { found = true; break; }
            }
        }
        c.subtypeCache.put(cn, found);
        return found;
    }

    /** Returns the handler pc for an exception thrown at pc `at`, or -1. */
    int findHandler(JMethod m, int at, Object ex) {
        for (int[] h : m.handlers) {
            if (at >= h[0] && at < h[1]) {
                if (h[3] == 0 || isInstance(ex, Model.className(m.owner.cp, h[3]))) return h[2];
            }
        }
        return -1;
    }
}
