// Every CLDC 1.1 java.lang member a game is likely to call, one check each. The JVM output is the
// expected output; the C# interpreter must match it line for line.
public class LangApiTests {
    interface C { Object run() throws Throwable; }
    static StringBuffer out = new StringBuffer();

    static void chk(String label, C c) {
        try {
            String v = String.valueOf(c.run());
            out.append(label).append(' ').append(v).append('\n');
        } catch (Throwable e) {
            out.append(label).append(" EX ").append(e.getClass().getName()).append('\n');
        }
    }

    public static String run() {
        out = new StringBuffer();
        // Object and Class
        chk("obj.getClass", new C() { public Object run() throws Exception { return "x".getClass().getName(); } });
        chk("obj.equals", new C() { public Object run() throws Exception { Object o = new Object(); return o.equals(o) + " " + o.equals(new Object()); } });
        chk("obj.hashCode.stable", new C() { public Object run() throws Exception { Object o = new Object(); return o.hashCode() == o.hashCode(); } });
        chk("obj.toString.prefix", new C() { public Object run() throws Exception { return new Object().toString().startsWith("java.lang.Object@"); } });
        chk("class.userName", new C() { public Object run() throws Exception { return new Node().getClass().getName(); } });

        // Boolean
        chk("bool.consts", new C() { public Object run() throws Exception { return Boolean.TRUE + " " + Boolean.FALSE; } });
        chk("bool.booleanValue", new C() { public Object run() throws Exception { return new Boolean(true).booleanValue(); } });
        chk("bool.valueOf", new C() { public Object run() throws Exception { return Boolean.valueOf(true) + " " + Boolean.valueOf("TRUE") + " " + Boolean.valueOf("yes"); } });
        chk("bool.ctorString", new C() { public Object run() throws Exception { return new Boolean("true") + " " + new Boolean("x"); } });
        chk("bool.hash", new C() { public Object run() throws Exception { return Boolean.TRUE.hashCode() + " " + Boolean.FALSE.hashCode(); } });
        chk("bool.equals", new C() { public Object run() throws Exception { return Boolean.TRUE.equals(Boolean.TRUE) + " " + Boolean.TRUE.equals("true"); } });

        // Byte and Short
        chk("byte.consts", new C() { public Object run() throws Exception { return Byte.MIN_VALUE + " " + Byte.MAX_VALUE; } });
        chk("byte.value", new C() { public Object run() throws Exception { Byte b = new Byte((byte) -5); return b.byteValue() + " " + b.intValue() + " " + b.shortValue() + " " + b.longValue(); } });
        chk("byte.valueOf", new C() { public Object run() throws Exception { return Byte.valueOf((byte) 3) + " " + Byte.valueOf("12") + " " + Byte.parseByte("-12"); } });
        chk("byte.hash.eq", new C() { public Object run() throws Exception { Byte a = new Byte((byte) 7); return a.hashCode() + " " + a.equals(new Byte((byte) 7)) + " " + a.toString(); } });
        chk("short.consts", new C() { public Object run() throws Exception { return Short.MIN_VALUE + " " + Short.MAX_VALUE; } });
        chk("short.value", new C() { public Object run() throws Exception { Short s = new Short((short) 300); return s.shortValue() + " " + s.intValue() + " " + s.byteValue(); } });
        chk("short.valueOf", new C() { public Object run() throws Exception { return Short.valueOf((short) 9) + " " + Short.valueOf("-44") + " " + Short.parseShort("1000"); } });
        chk("short.hash.eq", new C() { public Object run() throws Exception { Short s = new Short((short) 7); return s.hashCode() + " " + s.equals(new Short((short) 7)); } });

        // Character
        chk("char.isDigit", new C() { public Object run() throws Exception { return Character.isDigit('5') + " " + Character.isDigit('x'); } });
        chk("char.isLetter", new C() { public Object run() throws Exception { return Character.isLetter('a') + " " + Character.isLetter('1') + " " + Character.isLetterOrDigit('1'); } });
        chk("char.isWhitespace", new C() { public Object run() throws Exception { return Character.isWhitespace(' ') + " " + Character.isWhitespace('a'); } });
        chk("char.case", new C() { public Object run() throws Exception { return Character.isUpperCase('A') + " " + Character.isLowerCase('A') + " " + Character.toUpperCase('q') + " " + Character.toLowerCase('Q'); } });
        chk("char.digit", new C() { public Object run() throws Exception { return Character.digit('f', 16) + " " + Character.digit('9', 8) + " " + Character.forDigit(11, 16); } });
        chk("char.consts", new C() { public Object run() throws Exception { return (int) Character.MIN_VALUE + " " + (int) Character.MAX_VALUE; } });
        chk("char.instance", new C() { public Object run() throws Exception { Character c = new Character('x'); return c.charValue() + " " + c.toString() + " " + c.hashCode() + " " + c.equals(new Character('x')); } });
        chk("char.valueOf", new C() { public Object run() throws Exception { return Character.valueOf('k') + " " + Character.toString('m'); } });

        // Integer
        chk("int.parse", new C() { public Object run() throws Exception { return Integer.parseInt("-42") + " " + Integer.parseInt("ff", 16) + " " + Integer.parseInt("+7"); } });
        chk("int.parse.bad", new C() { public Object run() throws Exception { return Integer.parseInt("12x"); } });
        chk("int.parse.overflow", new C() { public Object run() throws Exception { return Integer.parseInt("2147483648"); } });
        chk("int.valueOf", new C() { public Object run() throws Exception { return Integer.valueOf(7) + " " + Integer.valueOf("8"); } });
        chk("int.toString", new C() { public Object run() throws Exception { return Integer.toString(255, 16) + " " + Integer.toString(-5) + " " + Integer.toString(35, 36); } });
        chk("int.hex.bin.oct", new C() { public Object run() throws Exception { return Integer.toHexString(255) + " " + Integer.toBinaryString(5) + " " + Integer.toOctalString(8) + " " + Integer.toHexString(-1); } });
        chk("int.consts", new C() { public Object run() throws Exception { return Integer.MAX_VALUE + " " + Integer.MIN_VALUE; } });
        chk("int.instance", new C() { public Object run() throws Exception { Integer i = new Integer(-3); return i.intValue() + " " + i.longValue() + " " + i.doubleValue() + " " + i.floatValue() + " " + i.hashCode() + " " + i.equals(new Integer(-3)) + " " + i.toString(); } });
        chk("int.compare", new C() { public Object run() throws Exception { return new Integer(3).compareTo(new Integer(9)) + " " + new Integer(9).compareTo(new Integer(9)); } });

        // Long
        chk("long.parse", new C() { public Object run() throws Exception { return Long.parseLong("-9000000000") + " " + Long.parseLong("7f", 16); } });
        chk("long.valueOf", new C() { public Object run() throws Exception { return Long.valueOf(12L) + " " + Long.valueOf("13") + " " + Long.toString(-77L); } });
        chk("long.consts", new C() { public Object run() throws Exception { return Long.MAX_VALUE + " " + Long.MIN_VALUE; } });
        chk("long.instance", new C() { public Object run() throws Exception { Long l = new Long(5000000000L); return l.longValue() + " " + l.intValue() + " " + l.hashCode() + " " + l.equals(new Long(5000000000L)) + " " + l.compareTo(new Long(1L)); } });

        // Float and Double
        chk("double.parse", new C() { public Object run() throws Exception { return Double.parseDouble("2.5") + " " + Double.valueOf("1e3"); } });
        chk("double.toString", new C() { public Object run() throws Exception { return String.valueOf(1.0E10) + " " + String.valueOf(0.001) + " " + String.valueOf(1.0 / 3.0); } });
        chk("double.instance", new C() { public Object run() throws Exception { Double d = new Double(2.75); return d.doubleValue() + " " + d.intValue() + " " + d.longValue() + " " + d.floatValue() + " " + d.equals(new Double(2.75)); } });
        chk("double.consts", new C() { public Object run() throws Exception { return Double.MAX_VALUE + " " + Double.MIN_VALUE; } });
        chk("float.parse", new C() { public Object run() throws Exception { return Float.parseFloat("1.25") + " " + Float.valueOf("0.5"); } });
        chk("float.instance", new C() { public Object run() throws Exception { Float f = new Float(0.5f); return f.floatValue() + " " + f.intValue() + " " + f.doubleValue(); } });
        chk("float.consts", new C() { public Object run() throws Exception { return Float.MAX_VALUE + " " + Float.MIN_VALUE; } });

        // Math
        chk("math.abs", new C() { public Object run() throws Exception { return Math.abs(-3) + " " + Math.abs(-2.5) + " " + Math.abs(-7L) + " " + Math.abs(-1.5f) + " " + Math.abs(Integer.MIN_VALUE); } });
        chk("math.minmax", new C() { public Object run() throws Exception { return Math.min(3, 9) + " " + Math.max(3, 9) + " " + Math.min(-1L, 2L) + " " + Math.max(1.5, -2.0) + " " + Math.min(1.5f, 0.5f); } });
        chk("math.sqrt.pow", new C() { public Object run() throws Exception { return Math.sqrt(16) + " " + Math.pow(2, 10) + " " + Math.sqrt(-1); } });
        chk("math.round", new C() { public Object run() throws Exception { return Math.round(2.5) + " " + Math.round(-2.5) + " " + Math.round(1.4f); } });
        chk("math.floor.ceil", new C() { public Object run() throws Exception { return Math.floor(-1.5) + " " + Math.ceil(1.2) + " " + Math.floor(3.0); } });
        chk("math.trig", new C() { public Object run() throws Exception { return Math.sin(0) + " " + Math.cos(0) + " " + Math.tan(0) + " " + Math.asin(1) + " " + Math.acos(1) + " " + Math.atan(1) + " " + Math.atan2(1, 1); } });
        chk("math.exp.log", new C() { public Object run() throws Exception { return Math.exp(0) + " " + Math.log(1) + " " + Math.log(Math.E); } });
        chk("math.random", new C() { public Object run() throws Exception { double r = Math.random(); return r >= 0.0 && r < 1.0; } });
        chk("math.consts", new C() { public Object run() throws Exception { return Math.PI + " " + Math.E; } });

        // String and StringBuffer (the parts StringTests does not cover)
        chk("str.intern", new C() { public Object run() throws Exception { return ("ab" + "cd").intern() == "abcd"; } });
        chk("str.getBytes", new C() { public Object run() throws Exception { byte[] b = "hé".getBytes(); return b.length + " " + b[0]; } });
        chk("str.getBytesEnc", new C() { public Object run() throws Exception { byte[] b = "abc".getBytes("UTF-8"); return b.length + " " + new String(b, "UTF-8"); } });
        chk("str.getChars", new C() { public Object run() throws Exception { char[] d = new char[4]; "hello".getChars(1, 3, d, 1); return new String(d); } });
        chk("str.lastIndexOfCharFrom", new C() { public Object run() throws Exception { return "banana".lastIndexOf('a', 4) + " " + "banana".indexOf("an", 2); } });
        chk("str.ctorBytes", new C() { public Object run() throws Exception { return new String(new byte[] {72, 105}, 0, 2); } });
        chk("str.toStringValueOf", new C() { public Object run() throws Exception { return "x".toString() + String.valueOf(new char[] {'o', 'k'}) + String.valueOf(true) + String.valueOf('c') + String.valueOf(2.5f); } });
        chk("str.compareIgnore", new C() { public Object run() throws Exception { return "ABC".compareTo("abc") + " " + "b".compareTo("a"); } });
        chk("str.charAtBad", new C() { public Object run() throws Exception { return "ab".charAt(5); } });
        chk("sb.appendAll", new C() { public Object run() throws Exception { StringBuffer s = new StringBuffer("a"); s.append(1).append(2L).append(1.5f).append(2.5).append(true).append('c').append(new char[] {'x'}).append((Object) "o"); return s.toString(); } });
        chk("sb.insertDelete", new C() { public Object run() throws Exception { StringBuffer s = new StringBuffer("abcdef"); s.insert(0, "X").insert(2, 'Y').insert(3, 7).delete(0, 1).deleteCharAt(0); return s.toString(); } });
        chk("sb.reverseSet", new C() { public Object run() throws Exception { StringBuffer s = new StringBuffer("abc"); s.reverse(); s.setCharAt(0, 'Z'); s.setLength(2); return s.toString() + " " + s.length() + " " + s.charAt(1); } });
        chk("sb.ctorLen", new C() { public Object run() throws Exception { return new StringBuffer(10).length() + " " + new StringBuffer().toString().length(); } });

        // System and Runtime
        chk("sys.millis", new C() { public Object run() throws Exception { return System.currentTimeMillis() > 1000000L; } });
        chk("sys.nanos", new C() { public Object run() throws Exception { return System.currentTimeMillis() > 0; } });
        chk("sys.arraycopy", new C() { public Object run() throws Exception { int[] a = {1, 2, 3, 4}; System.arraycopy(a, 0, a, 1, 3); return a[0] + "" + a[1] + a[2] + a[3]; } });
        chk("sys.arraycopy.bad", new C() { public Object run() throws Exception { System.arraycopy(new int[1], 0, new int[1], 0, 5); return "no"; } });
        chk("sys.getProperty", new C() { public Object run() throws Exception { return System.getProperty("no.such.key"); } });
        chk("sys.gc", new C() { public Object run() throws Exception { System.gc(); return "gc"; } });
        chk("rt.memory", new C() { public Object run() throws Exception { Runtime r = Runtime.getRuntime(); return (r.freeMemory() > 0) + " " + (r.totalMemory() >= r.freeMemory()); } });

        // Thread
        chk("thread.current", new C() { public Object run() throws Exception { return Thread.currentThread() != null; } });
        chk("thread.sleep", new C() { public Object run() throws Exception { Thread.sleep(1); return "slept"; } });
        chk("thread.join", new C() { public Object run() throws Exception {
            final int[] box = new int[1];
            Thread t = new Thread(new Runnable() { public void run() { box[0] = 41; } });
            t.start();
            t.join();
            return box[0] + 1;
        } });
        chk("thread.isAlive", new C() { public Object run() throws Exception {
            Thread t = new Thread(new Runnable() { public void run() { } });
            boolean before = t.isAlive();
            t.start();
            t.join();
            return before + " " + t.isAlive();
        } });

        // Throwables
        chk("exc.msg", new C() { public Object run() throws Exception { return new RuntimeException("boom").getMessage(); } });
        chk("exc.nomsg", new C() { public Object run() throws Exception { return new IllegalStateException().getMessage(); } });
        chk("exc.toString", new C() { public Object run() throws Exception { return new IllegalArgumentException("bad").toString(); } });
        chk("exc.error", new C() { public Object run() throws Exception { return new Error("e").getMessage(); } });
        chk("exc.arith", new C() { public Object run() throws Exception { int z = 0; return 1 / z; } });
        chk("exc.aioobe", new C() { public Object run() throws Exception { int[] a = new int[2]; return a[5]; } });
        chk("exc.cce", new C() { public Object run() throws Exception { Object o = "s"; return (Integer) o; } });
        chk("exc.negsize", new C() { public Object run() throws Exception { int n = -1; return new int[n].length; } });
        chk("exc.npe", new C() { public Object run() throws Exception { String s = null; return s.length(); } });
        chk("exc.nfe", new C() { public Object run() throws Exception { return Integer.parseInt("zz"); } });
        chk("exc.sioobe", new C() { public Object run() throws Exception { return "abc".substring(5); } });
        chk("exc.classes", new C() { public Object run() throws Exception {
            return (new ArrayIndexOutOfBoundsException(3) instanceof IndexOutOfBoundsException) + " " + (new NumberFormatException() instanceof IllegalArgumentException)
                + " " + (new StringIndexOutOfBoundsException() instanceof IndexOutOfBoundsException) + " " + (new InterruptedException() instanceof Exception);
        } });
        return out.toString();
    }

    static class Node { }
}
