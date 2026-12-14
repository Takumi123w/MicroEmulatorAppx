package interp;

import java.io.*;
import java.util.*;
import java.util.zip.*;

/** Class model + class file parser for the interpreter (part 1 of 4). */
public final class Model {

    public static final class JClass {
        public final String name;
        public String superName;
        public JClass superClass;
        public final List<String> interfaces = new ArrayList<>();
        public Object[] cp;
        public int[] tags;
        public final List<String[]> instFields = new ArrayList<>();   // {name, desc}
        public final Map<String, Object> statics = new HashMap<>();
        public final List<JMethod> methods = new ArrayList<>();
        public boolean initialized;
        /** Lazily filled lookup of (name + descriptor) -> resolved method, including inherited ones. */
        final Map<String, JMethod> methodCache = new java.util.concurrent.ConcurrentHashMap<>();
        /** Lazily filled lookup of static field name -> class that declares it. */
        final Map<String, JClass> staticOwnerCache = new java.util.concurrent.ConcurrentHashMap<>();
        /** Lazily filled lookup of interface/class name -> subtype answer. */
        final Map<String, Boolean> subtypeCache = new java.util.concurrent.ConcurrentHashMap<>();

        JClass(String name) { this.name = name; }
    }

    public static final class JMethod {
        public JClass owner;
        public String name, desc;
        public boolean isStatic;
        public boolean isSynchronized;
        public int maxLocals, maxStack;
        public byte[] code;
        public int[][] handlers = new int[0][];   // {start, end, handler, catchTypeCpIdx}
        public String[] params;
        public String ret;
        /** Lazily resolved constant-pool references, indexed by constant-pool index (thread-safe). */
        java.util.concurrent.atomic.AtomicReferenceArray<Object> cpRefs;
    }

    public static final class JObject {
        public final JClass cls;
        public final Map<String, Object> fields = new HashMap<>();
        public Object host;   // host-side delegate when the class extends a host class (e.g. MIDlet)
        public JObject(JClass cls) { this.cls = cls; }
    }

    /** Placeholder for `new X` of a host class, replaced when its <init> runs. */
    public static final class Uninit {
        public final String cls;
        Uninit(String cls) { this.cls = cls; }
    }

    /** Wraps a Java/host throwable that is propagating through interpreted code. */
    public static final class JavaThrow extends RuntimeException {
        public final Object obj;
        public JavaThrow(Object obj) {
            super(describe(obj), (obj instanceof Throwable) ? (Throwable) obj : null, false, false);
            this.obj = obj;
        }

        /** Readable text for the wrapped throwable, so crash reports say what was actually thrown. */
        private static String describe(Object o) {
            if (o instanceof Throwable) return o.toString();
            if (o instanceof JObject) {
                JObject jo = (JObject) o;
                Object msg = jo.fields.get("detailMessage");
                return jo.cls.name.replace('/', '.') + (msg != null ? ": " + msg : "");
            }
            return String.valueOf(o);
        }
    }

    private final Map<String, JClass> classes = new HashMap<>();

    public JClass get(String internalName) { return classes.get(internalName); }

    public String jarPath;

    /** Bytes of a resource stored in the loaded jar (e.g. splash/0.png), or null. */
    public byte[] resourceBytes(String name) throws IOException {
        if (jarPath == null) return null;
        String n = name.startsWith("/") ? name.substring(1) : name;
        try (ZipFile zf = new ZipFile(jarPath)) {
            ZipEntry ze = zf.getEntry(n);
            if (ze == null) return null;
            try (InputStream in = zf.getInputStream(ze)) {
                ByteArrayOutputStream bo = new ByteArrayOutputStream();
                byte[] buf = new byte[4096];
                int r;
                while ((r = in.read(buf)) != -1) bo.write(buf, 0, r);
                return bo.toByteArray();
            }
        }
    }

    /** Names of the non-class entries in the loaded jar (for diagnosing missing resources). */
    public List<String> resourceNames() {
        List<String> out = new ArrayList<>();
        if (jarPath == null) return out;
        try (ZipFile zf = new ZipFile(jarPath)) {
            Enumeration<? extends ZipEntry> en = zf.entries();
            while (en.hasMoreElements()) {
                String n = en.nextElement().getName();
                if (!n.endsWith(".class")) out.add(n);
            }
        } catch (IOException e) {
            out.add("<unreadable: " + e + ">");
        }
        return out;
    }

    public void loadJar(String path) throws IOException {
        jarPath = path;
        try (ZipFile zf = new ZipFile(path)) {
            Enumeration<? extends ZipEntry> en = zf.entries();
            while (en.hasMoreElements()) {
                ZipEntry ze = en.nextElement();
                if (!ze.getName().endsWith(".class")) continue;
                try (InputStream in = zf.getInputStream(ze)) {
                    ByteArrayOutputStream bo = new ByteArrayOutputStream();
                    byte[] buf = new byte[4096];
                    int r;
                    while ((r = in.read(buf)) != -1) bo.write(buf, 0, r);
                    parseClass(bo.toByteArray());
                }
            }
        }
        for (JClass c : classes.values()) {
            if (c.superName != null) c.superClass = classes.get(c.superName);
        }
    }

    void parseClass(byte[] bytes) throws IOException {
        DataInputStream d = new DataInputStream(new ByteArrayInputStream(bytes));
        if (d.readInt() != 0xCAFEBABE) throw new IOException("not a class file");
        d.readUnsignedShort();
        d.readUnsignedShort();
        int n = d.readUnsignedShort();
        Object[] cp = new Object[n];
        int[] tags = new int[n];
        for (int i = 1; i < n; i++) {
            int tag = d.readUnsignedByte();
            tags[i] = tag;
            switch (tag) {
                case 1:  cp[i] = d.readUTF(); break;
                case 3:  cp[i] = d.readInt(); break;
                case 4:  cp[i] = d.readFloat(); break;
                case 5:  cp[i] = d.readLong(); i++; break;
                case 6:  cp[i] = d.readDouble(); i++; break;
                case 7:
                case 8:  cp[i] = d.readUnsignedShort(); break;
                case 9:
                case 10:
                case 11:
                case 12: cp[i] = new int[] { d.readUnsignedShort(), d.readUnsignedShort() }; break;
                case 15: d.readUnsignedByte(); d.readUnsignedShort(); break;
                case 16: d.readUnsignedShort(); break;
                case 17:
                case 18: d.readUnsignedShort(); d.readUnsignedShort(); break;
                default: throw new IOException("bad constant tag " + tag);
            }
        }
        d.readUnsignedShort(); // access flags
        String name = className(cp, d.readUnsignedShort());
        JClass c = new JClass(name);
        c.cp = cp;
        c.tags = tags;
        int sup = d.readUnsignedShort();
        c.superName = sup == 0 ? null : className(cp, sup);
        int ni = d.readUnsignedShort();
        for (int k = 0; k < ni; k++) c.interfaces.add(className(cp, d.readUnsignedShort()));

        int nf = d.readUnsignedShort();
        for (int k = 0; k < nf; k++) {
            int acc = d.readUnsignedShort();
            String fname = (String) cp[d.readUnsignedShort()];
            String fdesc = (String) cp[d.readUnsignedShort()];
            Object cv = null;
            int na = d.readUnsignedShort();
            for (int a = 0; a < na; a++) {
                String an = (String) cp[d.readUnsignedShort()];
                int len = d.readInt();
                byte[] ab = new byte[len];
                d.readFully(ab);
                if (an.equals("ConstantValue")) {
                    cv = constant(cp, tags, ((ab[0] & 0xff) << 8) | (ab[1] & 0xff));
                }
            }
            if ((acc & 0x0008) != 0) {
                c.statics.put(fname, cv != null ? cv : defaultValue(fdesc));
            } else {
                c.instFields.add(new String[] { fname, fdesc });
            }
        }

        int nm = d.readUnsignedShort();
        for (int k = 0; k < nm; k++) {
            int acc = d.readUnsignedShort();
            JMethod m = new JMethod();
            m.owner = c;
            m.name = (String) cp[d.readUnsignedShort()];
            m.desc = (String) cp[d.readUnsignedShort()];
            m.isStatic = (acc & 0x0008) != 0;
            m.isSynchronized = (acc & 0x0020) != 0;
            m.params = paramDescs(m.desc);
            m.ret = m.desc.substring(m.desc.indexOf(')') + 1);
            int na = d.readUnsignedShort();
            for (int a = 0; a < na; a++) {
                String an = (String) cp[d.readUnsignedShort()];
                int len = d.readInt();
                byte[] ab = new byte[len];
                d.readFully(ab);
                if (an.equals("Code")) readCode(m, ab);
            }
            m.cpRefs = new java.util.concurrent.atomic.AtomicReferenceArray<Object>(n);
            c.methods.add(m);
        }
        classes.put(name, c);
    }

    private static void readCode(JMethod m, byte[] ab) throws IOException {
        DataInputStream cd = new DataInputStream(new ByteArrayInputStream(ab));
        m.maxStack = cd.readUnsignedShort();
        m.maxLocals = cd.readUnsignedShort();
        m.code = new byte[cd.readInt()];
        cd.readFully(m.code);
        int ne = cd.readUnsignedShort();
        m.handlers = new int[ne][4];
        for (int i = 0; i < ne; i++)
            for (int k = 0; k < 4; k++) m.handlers[i][k] = cd.readUnsignedShort();
    }

    // ---------- helpers shared with the executor ----------

    static String className(Object[] cp, int idx) {
        return (String) cp[(Integer) cp[idx]];
    }

    static Object constant(Object[] cp, int[] tags, int idx) {
        switch (tags[idx]) {
            case 3: case 4: case 5: case 6: return cp[idx];
            case 8: return cp[(Integer) cp[idx]];
            case 7: return Host.cls(className(cp, idx));
            default: throw new IllegalStateException("bad ldc constant tag " + tags[idx]);
        }
    }

    static Object defaultValue(String d) {
        switch (d.charAt(0)) {
            case 'J': return 0L;
            case 'F': return 0f;
            case 'D': return 0d;
            case 'L': case '[': return null;
            default: return 0;
        }
    }

    private static final java.util.concurrent.ConcurrentMap<String, String[]> PARAM_DESCS =
            new java.util.concurrent.ConcurrentHashMap<>();

    /**
     * Parameter descriptors of a method descriptor. The result is immutable and shared: this is
     * called for every invoke instruction, so building a fresh ArrayList and substrings each time
     * was a significant source of garbage and CPU cost in long-running MIDlets.
     */
    public static String[] paramDescs(String desc) {
        String[] cached = PARAM_DESCS.get(desc);
        if (cached != null) return cached;
        List<String> out = new ArrayList<>();
        int i = 1;
        while (desc.charAt(i) != ')') {
            int start = i;
            while (desc.charAt(i) == '[') i++;
            if (desc.charAt(i) == 'L') i = desc.indexOf(';', i) + 1; else i++;
            out.add(desc.substring(start, i));
        }
        cached = out.toArray(new String[0]);
        PARAM_DESCS.put(desc, cached);
        return cached;
    }

    static boolean isWideDesc(String d) { return d.equals("J") || d.equals("D"); }
    static boolean cat2(Object v) { return v instanceof Long || v instanceof Double; }

    static int u2(byte[] c, int i) { return ((c[i] & 0xff) << 8) | (c[i + 1] & 0xff); }
    static int s16(byte[] c, int i) { return (short) u2(c, i); }
    static int s32(byte[] c, int i) {
        return (c[i] << 24) | ((c[i + 1] & 0xff) << 16) | ((c[i + 2] & 0xff) << 8) | (c[i + 3] & 0xff);
    }
}
