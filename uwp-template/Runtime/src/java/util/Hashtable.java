package java.util;

// CLDC Hashtable: synchronized chained buckets keyed by hashCode() and equals().
public class Hashtable {
    private static final class Entry {
        final int hash;
        final Object key;
        Object value;
        Entry next;

        Entry(int hash, Object key, Object value, Entry next) {
            this.hash = hash;
            this.key = key;
            this.value = value;
            this.next = next;
        }
    }

    private Entry[] table;
    private int count;

    public Hashtable() {
        this(11);
    }

    public Hashtable(int initialCapacity) {
        if (initialCapacity < 0) throw new IllegalArgumentException("capacity " + initialCapacity);
        table = new Entry[initialCapacity == 0 ? 1 : initialCapacity];
    }

    private static int hashOf(Object key) {
        return (key.hashCode() & 0x7FFFFFFF);
    }

    private void rehash() {
        Entry[] old = table;
        Entry[] nt = new Entry[old.length * 2 + 1];
        for (int i = 0; i < old.length; i++) {
            Entry e = old[i];
            while (e != null) {
                Entry next = e.next;
                int idx = e.hash % nt.length;
                e.next = nt[idx];
                nt[idx] = e;
                e = next;
            }
        }
        table = nt;
    }

    public synchronized int size() {
        return count;
    }

    public synchronized boolean isEmpty() {
        return count == 0;
    }

    public synchronized boolean containsKey(Object key) {
        return find(key) != null;
    }

    public synchronized Object get(Object key) {
        Entry e = find(key);
        return e == null ? null : e.value;
    }

    private Entry find(Object key) {
        if (key == null) throw new NullPointerException();
        int h = hashOf(key);
        for (Entry e = table[h % table.length]; e != null; e = e.next) {
            if (e.hash == h && e.key.equals(key)) return e;
        }
        return null;
    }

    public synchronized Object put(Object key, Object value) {
        if (key == null || value == null) throw new NullPointerException();
        Entry e = find(key);
        if (e != null) {
            Object old = e.value;
            e.value = value;
            return old;
        }
        if (count >= table.length) rehash();
        int h = hashOf(key);
        int idx = h % table.length;
        table[idx] = new Entry(h, key, value, table[idx]);
        count++;
        return null;
    }

    public synchronized Object remove(Object key) {
        if (key == null) return null;
        int h = hashOf(key);
        int idx = h % table.length;
        Entry prev = null;
        for (Entry e = table[idx]; e != null; prev = e, e = e.next) {
            if (e.hash == h && e.key.equals(key)) {
                if (prev == null) table[idx] = e.next;
                else prev.next = e.next;
                count--;
                return e.value;
            }
        }
        return null;
    }

    public synchronized boolean contains(Object value) {
        if (value == null) throw new NullPointerException();
        for (int i = 0; i < table.length; i++) {
            for (Entry e = table[i]; e != null; e = e.next) {
                if (e.value.equals(value)) return true;
            }
        }
        return false;
    }

    public synchronized void clear() {
        for (int i = 0; i < table.length; i++) table[i] = null;
        count = 0;
    }

    public Enumeration keys() {
        return new HashEnumeration(this, true);
    }

    public Enumeration elements() {
        return new HashEnumeration(this, false);
    }

    private static final class HashEnumeration implements Enumeration {
        private final Hashtable owner;
        private final boolean keys;
        private int index;
        private Entry current;

        HashEnumeration(Hashtable owner, boolean keys) {
            this.owner = owner;
            this.keys = keys;
            synchronized (owner) {
                advance(null);
            }
        }

        private void advance(Entry from) {
            current = from == null ? null : from.next;
            while (current == null && index < owner.table.length) {
                current = owner.table[index++];
            }
        }

        public boolean hasMoreElements() {
            synchronized (owner) {
                return current != null;
            }
        }

        public Object nextElement() {
            synchronized (owner) {
                if (current == null) throw new NoSuchElementException();
                Entry e = current;
                advance(e);
                return keys ? e.key : e.value;
            }
        }
    }
}
