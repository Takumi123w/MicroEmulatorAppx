package java.util;

// Used by javac output for qualified instance creation (outer.new Inner()).
public final class Objects {
    private Objects() {
    }

    public static boolean equals(Object a, Object b) {
        return (a == b) || (a != null && a.equals(b));
    }

    public static Object requireNonNull(Object obj) {
        if (obj == null) throw new NullPointerException();
        return obj;
    }

    public static Object requireNonNull(Object obj, String message) {
        if (obj == null) throw new NullPointerException(message);
        return obj;
    }
}
