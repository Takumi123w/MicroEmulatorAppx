// Direct C# 7.3 port of the java.util classes from uwp-template/Runtime/rt.jar.
// Pure C# with zero reflection or dynamic codegen (safe for UWP / .NET Native ARM).
using System;
using System.Threading;
using System.Threading.Tasks;

namespace MicroEmu.Rt.JavaUtil
{
    public class EmptyStackException : Exception
    {
        public EmptyStackException() : base() { }
    }

    public class NoSuchElementException : Exception
    {
        public NoSuchElementException() : base() { }
        public NoSuchElementException(string message) : base(message) { }
    }

    public interface IEnumeration
    {
        bool HasMoreElements();
        object NextElement();
    }

    public static class JObjects
    {
        public new static bool Equals(object a, object b)
        {
            return ReferenceEquals(a, b) || (a != null && a.Equals(b));
        }

        public static object RequireNonNull(object obj)
        {
            if (obj == null) throw new NullReferenceException();
            return obj;
        }

        public static object RequireNonNull(object obj, string message)
        {
            if (obj == null) throw new NullReferenceException(message);
            return obj;
        }
    }

    public class JRandom
    {
        private const long Multiplier = 0x5DEECE66DL;
        private const long Addend = 0xBL;
        private const long Mask = (1L << 48) - 1;
        private static long seedUniquifier = 8682522807148012L;

        private long seed;

        public JRandom() : this(NextSeedUniquifier() ^ DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) { }

        public JRandom(long seed)
        {
            SetSeed(seed);
        }

        private static long NextSeedUniquifier()
        {
            seedUniquifier = unchecked(seedUniquifier * 1181783497276652981L);
            return seedUniquifier;
        }

        public void SetSeed(long seed)
        {
            this.seed = (seed ^ Multiplier) & Mask;
        }

        protected virtual int Next(int bits)
        {
            seed = unchecked(seed * Multiplier + Addend) & Mask;
            return (int)((ulong)seed >> (48 - bits));
        }

        public int NextInt() { return Next(32); }

        public int NextInt(int n)
        {
            if (n <= 0) throw new ArgumentException("n must be positive");
            if ((n & -n) == n) return (int)((n * (long)Next(31)) >> 31);
            int bits, val;
            do
            {
                bits = Next(31);
                val = bits % n;
            } while (unchecked(bits - val + (n - 1)) < 0);
            return val;
        }

        public void NextBytes(byte[] bytes)
        {
            for (int i = 0; i < bytes.Length;)
            {
                for (int rnd = NextInt(), n = Math.Min(bytes.Length - i, 4); n-- > 0; rnd >>= 8)
                    bytes[i++] = (byte)rnd;
            }
        }

        public long NextLong()
        {
            return ((long)Next(32) << 32) + Next(32);
        }

        public bool NextBoolean() { return Next(1) != 0; }
        public float NextFloat() { return Next(24) / ((float)(1 << 24)); }

        public double NextDouble()
        {
            return (((long)Next(26) << 27) + Next(27)) * 1.1102230246251565E-16;
        }
    }

    public class JVector
    {
        protected object[] elementData;
        protected int elementCount;
        protected int capacityIncrement;

        public JVector() : this(10, 0) { }
        public JVector(int initialCapacity) : this(initialCapacity, 0) { }

        public JVector(int initialCapacity, int capacityIncrement)
        {
            if (initialCapacity < 0) throw new ArgumentException("capacity " + initialCapacity);
            elementData = new object[initialCapacity == 0 ? 1 : initialCapacity];
            this.capacityIncrement = capacityIncrement;
        }

        private void Grow(int min)
        {
            if (min <= elementData.Length) return;
            int n = capacityIncrement > 0 ? elementData.Length + capacityIncrement : elementData.Length * 2;
            if (n < min) n = min;
            var nd = new object[n];
            Array.Copy(elementData, 0, nd, 0, elementCount);
            elementData = nd;
        }

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= elementCount)
                throw new IndexOutOfRangeException(index + " >= " + elementCount);
        }

        public void CopyInto(object[] anArray)
        {
            lock (this) { Array.Copy(elementData, 0, anArray, 0, elementCount); }
        }

        public void TrimToSize()
        {
            lock (this)
            {
                var nd = new object[elementCount];
                Array.Copy(elementData, 0, nd, 0, elementCount);
                elementData = nd;
            }
        }

        public void EnsureCapacity(int minCapacity)
        {
            lock (this) { Grow(minCapacity); }
        }

        public void SetSize(int newSize)
        {
            lock (this)
            {
                if (newSize < 0) throw new IndexOutOfRangeException("size " + newSize);
                Grow(newSize);
                for (int i = elementCount; i < newSize; i++) elementData[i] = null;
                elementCount = newSize;
            }
        }

        public int Capacity() { lock (this) { return elementData.Length; } }
        public int Size() { lock (this) { return elementCount; } }
        public bool IsEmpty() { lock (this) { return elementCount == 0; } }
        public IEnumeration Elements() { return new VectorEnumeration(this); }
        public bool Contains(object elem) { return IndexOf(elem, 0) >= 0; }
        public int IndexOf(object elem) { return IndexOf(elem, 0); }

        public int IndexOf(object elem, int index)
        {
            lock (this)
            {
                for (int i = index; i < elementCount; i++)
                {
                    if (elem == null ? elementData[i] == null : elem.Equals(elementData[i])) return i;
                }
                return -1;
            }
        }

        public int LastIndexOf(object elem)
        {
            lock (this)
            {
                for (int i = elementCount - 1; i >= 0; i--)
                {
                    if (elem == null ? elementData[i] == null : elem.Equals(elementData[i])) return i;
                }
                return -1;
            }
        }

        public object ElementAt(int index)
        {
            lock (this)
            {
                CheckIndex(index);
                return elementData[index];
            }
        }

        public object FirstElement()
        {
            lock (this)
            {
                if (elementCount == 0) throw new NoSuchElementException();
                return elementData[0];
            }
        }

        public object LastElement()
        {
            lock (this)
            {
                if (elementCount == 0) throw new NoSuchElementException();
                return elementData[elementCount - 1];
            }
        }

        public void SetElementAt(object obj, int index)
        {
            lock (this)
            {
                CheckIndex(index);
                elementData[index] = obj;
            }
        }

        public void RemoveElementAt(int index)
        {
            lock (this)
            {
                CheckIndex(index);
                Array.Copy(elementData, index + 1, elementData, index, elementCount - index - 1);
                elementData[--elementCount] = null;
            }
        }

        public void InsertElementAt(object obj, int index)
        {
            lock (this)
            {
                if (index < 0 || index > elementCount) throw new IndexOutOfRangeException(index + " > " + elementCount);
                Grow(elementCount + 1);
                Array.Copy(elementData, index, elementData, index + 1, elementCount - index);
                elementData[index] = obj;
                elementCount++;
            }
        }

        public void AddElement(object obj)
        {
            lock (this)
            {
                Grow(elementCount + 1);
                elementData[elementCount++] = obj;
            }
        }

        public bool RemoveElement(object obj)
        {
            lock (this)
            {
                int i = IndexOf(obj);
                if (i < 0) return false;
                RemoveElementAt(i);
                return true;
            }
        }

        public void RemoveAllElements()
        {
            lock (this)
            {
                for (int i = 0; i < elementCount; i++) elementData[i] = null;
                elementCount = 0;
            }
        }

        public object Get(int index) { return ElementAt(index); }

        public object Set(int index, object obj)
        {
            lock (this)
            {
                CheckIndex(index);
                object old = elementData[index];
                elementData[index] = obj;
                return old;
            }
        }

        public bool Add(object obj)
        {
            AddElement(obj);
            return true;
        }

        public void Add(int index, object obj) { InsertElementAt(obj, index); }

        public object Remove(int index)
        {
            lock (this)
            {
                CheckIndex(index);
                object old = elementData[index];
                RemoveElementAt(index);
                return old;
            }
        }

        public void Clear() { RemoveAllElements(); }

        public object Clone()
        {
            lock (this)
            {
                var v = new JVector(elementCount == 0 ? 1 : elementCount, capacityIncrement);
                Array.Copy(elementData, 0, v.elementData, 0, elementCount);
                v.elementCount = elementCount;
                return v;
            }
        }

        private sealed class VectorEnumeration : IEnumeration
        {
            private readonly JVector vector;
            private int next;

            internal VectorEnumeration(JVector v) { vector = v; }

            public bool HasMoreElements()
            {
                lock (vector) { return next < vector.elementCount; }
            }

            public object NextElement()
            {
                lock (vector)
                {
                    if (next >= vector.elementCount) throw new NoSuchElementException();
                    return vector.elementData[next++];
                }
            }
        }
    }

    public class JStack : JVector
    {
        public JStack() : base(10) { }

        public object Push(object item)
        {
            AddElement(item);
            return item;
        }

        public object Pop()
        {
            object obj = Peek();
            RemoveElementAt(Size() - 1);
            return obj;
        }

        public object Peek()
        {
            int len = Size();
            if (len == 0) throw new EmptyStackException();
            return ElementAt(len - 1);
        }

        public bool Empty() { return Size() == 0; }

        public int Search(object o)
        {
            int i = LastIndexOf(o);
            if (i >= 0) return Size() - i;
            return -1;
        }
    }

    public class JHashtable
    {
        private sealed class Entry
        {
            internal readonly int hash;
            internal readonly object key;
            internal object value;
            internal Entry next;

            internal Entry(int hash, object key, object value, Entry next)
            {
                this.hash = hash;
                this.key = key;
                this.value = value;
                this.next = next;
            }
        }

        private Entry[] table;
        private int count;

        public JHashtable() : this(11) { }

        public JHashtable(int initialCapacity)
        {
            if (initialCapacity < 0) throw new ArgumentException("capacity " + initialCapacity);
            table = new Entry[initialCapacity == 0 ? 1 : initialCapacity];
        }

        private static int HashOf(object key) { return key.GetHashCode() & 0x7FFFFFFF; }

        private void Rehash()
        {
            Entry[] old = table;
            var nt = new Entry[old.Length * 2 + 1];
            for (int i = 0; i < old.Length; i++)
            {
                Entry e = old[i];
                while (e != null)
                {
                    Entry next = e.next;
                    int idx = e.hash % nt.Length;
                    e.next = nt[idx];
                    nt[idx] = e;
                    e = next;
                }
            }
            table = nt;
        }

        public int Size() { lock (this) { return count; } }
        public bool IsEmpty() { lock (this) { return count == 0; } }
        public bool ContainsKey(object key) { lock (this) { return Find(key) != null; } }

        public object Get(object key)
        {
            lock (this)
            {
                Entry e = Find(key);
                return e == null ? null : e.value;
            }
        }

        private Entry Find(object key)
        {
            if (key == null) throw new NullReferenceException();
            int h = HashOf(key);
            for (Entry e = table[h % table.Length]; e != null; e = e.next)
            {
                if (e.hash == h && e.key.Equals(key)) return e;
            }
            return null;
        }

        public object Put(object key, object value)
        {
            lock (this)
            {
                if (key == null || value == null) throw new NullReferenceException();
                Entry e = Find(key);
                if (e != null)
                {
                    object old = e.value;
                    e.value = value;
                    return old;
                }
                if (count >= table.Length) Rehash();
                int h = HashOf(key);
                int idx = h % table.Length;
                table[idx] = new Entry(h, key, value, table[idx]);
                count++;
                return null;
            }
        }

        public object Remove(object key)
        {
            lock (this)
            {
                if (key == null) return null;
                int h = HashOf(key);
                int idx = h % table.Length;
                Entry prev = null;
                for (Entry e = table[idx]; e != null; prev = e, e = e.next)
                {
                    if (e.hash == h && e.key.Equals(key))
                    {
                        if (prev == null) table[idx] = e.next;
                        else prev.next = e.next;
                        count--;
                        return e.value;
                    }
                }
                return null;
            }
        }

        public bool Contains(object value)
        {
            lock (this)
            {
                if (value == null) throw new NullReferenceException();
                for (int i = 0; i < table.Length; i++)
                {
                    for (Entry e = table[i]; e != null; e = e.next)
                    {
                        if (e.value.Equals(value)) return true;
                    }
                }
                return false;
            }
        }

        public void Clear()
        {
            lock (this)
            {
                Array.Clear(table, 0, table.Length);
                count = 0;
            }
        }

        public IEnumeration Keys() { return new HashEnumeration(this, true); }
        public IEnumeration Elements() { return new HashEnumeration(this, false); }

        private sealed class HashEnumeration : IEnumeration
        {
            private readonly JHashtable owner;
            private readonly bool keys;
            private int index;
            private Entry current;

            internal HashEnumeration(JHashtable owner, bool keys)
            {
                this.owner = owner;
                this.keys = keys;
                lock (owner) { Advance(null); }
            }

            private void Advance(Entry from)
            {
                current = from == null ? null : from.next;
                while (current == null && index < owner.table.Length)
                    current = owner.table[index++];
            }

            public bool HasMoreElements()
            {
                lock (owner) { return current != null; }
            }

            public object NextElement()
            {
                lock (owner)
                {
                    if (current == null) throw new NoSuchElementException();
                    Entry e = current;
                    Advance(e);
                    return keys ? e.key : e.value;
                }
            }
        }
    }

    public abstract class JTimerTask
    {
        internal bool cancelled;
        internal long nextTime;
        internal long period;

        protected JTimerTask() { }
        public abstract void Run();

        public bool Cancel()
        {
            bool wasScheduled = !cancelled && nextTime != 0;
            cancelled = true;
            return wasScheduled;
        }
    }

    public class JTimer
    {
        private readonly JVector tasks = new JVector();
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private bool cancelled;

        public JTimer()
        {
            // UWP has no System.Threading.Thread; the timer loop runs on the thread pool.
            Task.Run(Loop);
        }

        public void Schedule(JTimerTask task, long delay)
        {
            Schedule(task, delay, 0);
        }

        public void Schedule(JTimerTask task, long delay, long period)
        {
            if (delay < 0) throw new ArgumentException("Negative delay.");
            if (period < 0) throw new ArgumentException("Non-positive period.");
            lock (this)
            {
                if (cancelled) throw new InvalidOperationException("Timer already cancelled.");
                if (task.nextTime != 0 || task.cancelled)
                    throw new InvalidOperationException("Task already scheduled or cancelled");
                task.nextTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + delay;
                task.period = period;
                tasks.AddElement(task);
            }
        }

        public void Cancel()
        {
            lock (this)
            {
                cancelled = true;
                tasks.RemoveAllElements();
            }
            stop.Cancel();
        }

        private void Loop()
        {
            while (true)
            {
                JTimerTask due = null;
                long wait = 5;
                lock (this)
                {
                    if (cancelled) return;
                    long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    for (int i = tasks.Size() - 1; i >= 0; i--)
                    {
                        var t = (JTimerTask)tasks.ElementAt(i);
                        if (t.cancelled)
                        {
                            tasks.RemoveElementAt(i);
                            continue;
                        }
                        if (t.nextTime <= now)
                        {
                            due = t;
                            break;
                        }
                        long untilDue = t.nextTime - now;
                        if (untilDue < wait) wait = untilDue;
                    }
                    if (due != null)
                    {
                        if (due.period == 0)
                        {
                            tasks.RemoveElement(due);
                            due.nextTime = 0;
                        }
                        else
                        {
                            due.nextTime = now + due.period;
                        }
                    }
                }
                if (due != null)
                {
                    if (!due.cancelled) due.Run();
                }
                else
                {
                    // UWP has no Thread.Sleep; wait on a cancellable thread-pool task instead.
                    try { Task.Delay((int)wait, stop.Token).Wait(); }
                    catch (AggregateException) { return; }
                    catch (OperationCanceledException) { return; }
                }
            }
        }
    }
}
