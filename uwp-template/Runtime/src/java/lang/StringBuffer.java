package java.lang;

// CLDC StringBuffer, synchronized over a char array. Every method mirrors the CLDC signature.
public final class StringBuffer {
    private char[] value;
    private int count;

    public StringBuffer() {
        value = new char[16];
    }

    public StringBuffer(int capacity) {
        if (capacity < 0) throw new NegativeArraySizeException(String.valueOf(capacity));
        value = new char[capacity];
    }

    public StringBuffer(String str) {
        if (str == null) throw new NullPointerException();
        value = new char[str.length() + 16];
        append(str);
    }

    private void ensureCapacity(int min) {
        if (min > value.length) {
            int n = value.length * 2 + 2;
            if (n < min) n = min;
            char[] nv = new char[n];
            System.arraycopy(value, 0, nv, 0, count);
            value = nv;
        }
    }

    public synchronized int length() {
        return count;
    }

    public synchronized int capacity() {
        return value.length;
    }

    public synchronized char charAt(int index) {
        if (index < 0 || index >= count) throw new StringIndexOutOfBoundsException("index " + index);
        return value[index];
    }

    public synchronized void setCharAt(int index, char ch) {
        if (index < 0 || index >= count) throw new StringIndexOutOfBoundsException("index " + index);
        value[index] = ch;
    }

    public synchronized void setLength(int newLength) {
        if (newLength < 0) throw new StringIndexOutOfBoundsException("length " + newLength);
        ensureCapacity(newLength);
        for (int i = count; i < newLength; i++) value[i] = '\0';
        count = newLength;
    }

    public synchronized StringBuffer append(String str) {
        if (str == null) str = "null";
        int len = str.length();
        ensureCapacity(count + len);
        for (int i = 0; i < len; i++) value[count + i] = str.charAt(i);
        count += len;
        return this;
    }

    public synchronized StringBuffer append(Object obj) {
        return append(String.valueOf(obj));
    }

    public synchronized StringBuffer append(StringBuffer sb) {
        return append((Object) sb);
    }

    public synchronized StringBuffer append(char[] str) {
        return append(str, 0, str.length);
    }

    public synchronized StringBuffer append(char[] str, int offset, int len) {
        if (offset < 0 || len < 0 || offset + len > str.length) throw new StringIndexOutOfBoundsException("append");
        ensureCapacity(count + len);
        System.arraycopy(str, offset, value, count, len);
        count += len;
        return this;
    }

    public synchronized StringBuffer append(boolean b) {
        return append(b ? "true" : "false");
    }

    public synchronized StringBuffer append(char c) {
        ensureCapacity(count + 1);
        value[count++] = c;
        return this;
    }

    public synchronized StringBuffer append(int i) {
        return append(String.valueOf(i));
    }

    public synchronized StringBuffer append(long l) {
        return append(String.valueOf(l));
    }

    public synchronized StringBuffer append(float f) {
        return append(Float.toString(f));
    }

    public synchronized StringBuffer append(double d) {
        return append(Double.toString(d));
    }

    public synchronized StringBuffer insert(int offset, String str) {
        if (offset < 0 || offset > count) throw new StringIndexOutOfBoundsException("offset " + offset);
        if (str == null) str = "null";
        int len = str.length();
        ensureCapacity(count + len);
        System.arraycopy(value, offset, value, offset + len, count - offset);
        for (int i = 0; i < len; i++) value[offset + i] = str.charAt(i);
        count += len;
        return this;
    }

    public synchronized StringBuffer insert(int offset, char[] str) {
        return insert(offset, new String(str));
    }

    public synchronized StringBuffer insert(int offset, Object obj) {
        return insert(offset, String.valueOf(obj));
    }

    public synchronized StringBuffer insert(int offset, boolean b) {
        return insert(offset, b ? "true" : "false");
    }

    public synchronized StringBuffer insert(int offset, char c) {
        return insert(offset, String.valueOf(c));
    }

    public synchronized StringBuffer insert(int offset, int i) {
        return insert(offset, String.valueOf(i));
    }

    public synchronized StringBuffer insert(int offset, long l) {
        return insert(offset, String.valueOf(l));
    }

    public synchronized StringBuffer insert(int offset, float f) {
        return insert(offset, Float.toString(f));
    }

    public synchronized StringBuffer insert(int offset, double d) {
        return insert(offset, Double.toString(d));
    }

    public synchronized StringBuffer delete(int start, int end) {
        if (end > count) end = count;
        if (start < 0 || start > end) throw new StringIndexOutOfBoundsException("start " + start);
        int len = end - start;
        if (len > 0) {
            System.arraycopy(value, end, value, start, count - end);
            count -= len;
        }
        return this;
    }

    public synchronized StringBuffer deleteCharAt(int index) {
        if (index < 0 || index >= count) throw new StringIndexOutOfBoundsException("index " + index);
        System.arraycopy(value, index + 1, value, index, count - index - 1);
        count--;
        return this;
    }

    public synchronized StringBuffer reverse() {
        int i = 0;
        int j = count - 1;
        while (i < j) {
            char t = value[i];
            value[i] = value[j];
            value[j] = t;
            i++;
            j--;
        }
        return this;
    }

    public synchronized String toString() {
        char[] copy = new char[count];
        System.arraycopy(value, 0, copy, 0, count);
        return new String(copy);
    }
}
