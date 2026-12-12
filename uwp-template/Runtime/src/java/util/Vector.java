package java.util;

// CLDC Vector: a growable array of Objects.
public class Vector {
    protected Object[] elementData;
    protected int elementCount;
    protected int capacityIncrement;

    public Vector() {
        this(10, 0);
    }

    public Vector(int initialCapacity) {
        this(initialCapacity, 0);
    }

    public Vector(int initialCapacity, int capacityIncrement) {
        if (initialCapacity < 0) throw new IllegalArgumentException("capacity " + initialCapacity);
        elementData = new Object[initialCapacity == 0 ? 1 : initialCapacity];
        this.capacityIncrement = capacityIncrement;
    }

    private void grow(int min) {
        if (min <= elementData.length) return;
        int n = capacityIncrement > 0 ? elementData.length + capacityIncrement : elementData.length * 2;
        if (n < min) n = min;
        Object[] nd = new Object[n];
        System.arraycopy(elementData, 0, nd, 0, elementCount);
        elementData = nd;
    }

    private void checkIndex(int index) {
        if (index < 0 || index >= elementCount) {
            throw new ArrayIndexOutOfBoundsException(index + " >= " + elementCount);
        }
    }

    public void copyInto(Object[] anArray) {
        System.arraycopy(elementData, 0, anArray, 0, elementCount);
    }

    public void trimToSize() {
        Object[] nd = new Object[elementCount];
        System.arraycopy(elementData, 0, nd, 0, elementCount);
        elementData = nd;
    }

    public void ensureCapacity(int minCapacity) {
        grow(minCapacity);
    }

    public void setSize(int newSize) {
        if (newSize < 0) throw new ArrayIndexOutOfBoundsException("size " + newSize);
        grow(newSize);
        for (int i = elementCount; i < newSize; i++) elementData[i] = null;
        elementCount = newSize;
    }

    public int capacity() {
        return elementData.length;
    }

    public int size() {
        return elementCount;
    }

    public boolean isEmpty() {
        return elementCount == 0;
    }

    public Enumeration elements() {
        return new VectorEnumeration(this);
    }

    public boolean contains(Object elem) {
        return indexOf(elem, 0) >= 0;
    }

    public int indexOf(Object elem) {
        return indexOf(elem, 0);
    }

    public int indexOf(Object elem, int index) {
        for (int i = index; i < elementCount; i++) {
            if (elem == null ? elementData[i] == null : elem.equals(elementData[i])) return i;
        }
        return -1;
    }

    public int lastIndexOf(Object elem) {
        for (int i = elementCount - 1; i >= 0; i--) {
            if (elem == null ? elementData[i] == null : elem.equals(elementData[i])) return i;
        }
        return -1;
    }

    public Object elementAt(int index) {
        checkIndex(index);
        return elementData[index];
    }

    public Object firstElement() {
        if (elementCount == 0) throw new NoSuchElementException();
        return elementData[0];
    }

    public Object lastElement() {
        if (elementCount == 0) throw new NoSuchElementException();
        return elementData[elementCount - 1];
    }

    public void setElementAt(Object obj, int index) {
        checkIndex(index);
        elementData[index] = obj;
    }

    public void removeElementAt(int index) {
        checkIndex(index);
        System.arraycopy(elementData, index + 1, elementData, index, elementCount - index - 1);
        elementData[--elementCount] = null;
    }

    public void insertElementAt(Object obj, int index) {
        if (index < 0 || index > elementCount) throw new ArrayIndexOutOfBoundsException(index + " > " + elementCount);
        grow(elementCount + 1);
        System.arraycopy(elementData, index, elementData, index + 1, elementCount - index);
        elementData[index] = obj;
        elementCount++;
    }

    public void addElement(Object obj) {
        grow(elementCount + 1);
        elementData[elementCount++] = obj;
    }

    public boolean removeElement(Object obj) {
        int i = indexOf(obj);
        if (i < 0) return false;
        removeElementAt(i);
        return true;
    }

    public void removeAllElements() {
        for (int i = 0; i < elementCount; i++) elementData[i] = null;
        elementCount = 0;
    }

    // Collection-style helpers that CLDC code calls under the same names.
    public Object get(int index) {
        return elementAt(index);
    }

    public Object set(int index, Object obj) {
        checkIndex(index);
        Object old = elementData[index];
        elementData[index] = obj;
        return old;
    }

    public boolean add(Object obj) {
        addElement(obj);
        return true;
    }

    public void add(int index, Object obj) {
        insertElementAt(obj, index);
    }

    public Object remove(int index) {
        checkIndex(index);
        Object old = elementData[index];
        removeElementAt(index);
        return old;
    }

    public void clear() {
        removeAllElements();
    }

    public Object clone() {
        Vector v = new Vector(elementCount == 0 ? 1 : elementCount, capacityIncrement);
        System.arraycopy(elementData, 0, v.elementData, 0, elementCount);
        v.elementCount = elementCount;
        return v;
    }

    private static final class VectorEnumeration implements Enumeration {
        private final Vector vector;
        private int next;

        VectorEnumeration(Vector v) {
            vector = v;
        }

        public boolean hasMoreElements() {
            return next < vector.elementCount;
        }

        public Object nextElement() {
            if (next >= vector.elementCount) throw new NoSuchElementException();
            return vector.elementData[next++];
        }
    }
}
