// Direct C# 7.3 port of the java.lang classes from uwp-template/Runtime/rt.jar.
// Pure C# with zero reflection or dynamic codegen (safe for UWP / .NET Native ARM).
using System;
using System.Globalization;

namespace MicroEmu.Rt.JavaLang
{
    public class InterruptedException : Exception
    {
        public InterruptedException() : base() { }
        public InterruptedException(string message) : base(message) { }
    }

    public class StringIndexOutOfBoundsException : Exception
    {
        public StringIndexOutOfBoundsException() : base() { }
        public StringIndexOutOfBoundsException(string message) : base(message) { }
    }

    public abstract class JEnum : IComparable
    {
        private readonly string name;
        private readonly int ordinal;

        protected JEnum(string name, int ordinal)
        {
            this.name = name;
            this.ordinal = ordinal;
        }

        public string Name() { return name; }
        public int Ordinal() { return ordinal; }
        public override string ToString() { return name; }
        public override bool Equals(object other) { return ReferenceEquals(this, other); }
        public override int GetHashCode() { return base.GetHashCode(); }

        public int CompareTo(object o)
        {
            var other = (JEnum)o;
            return this.ordinal - other.ordinal;
        }

        public Type GetDeclaringClass() { return GetType(); }

        public static JEnum ValueOf(Type enumType, string name)
        {
            if (enumType == null || name == null) throw new NullReferenceException();
            throw new ArgumentException("No enum constant " + enumType.FullName + "." + name);
        }
    }

    public sealed class JStringBuffer
    {
        private readonly object sync = new object();
        private char[] value;
        private int count;

        public JStringBuffer()
        {
            value = new char[16];
        }

        public JStringBuffer(int capacity)
        {
            if (capacity < 0) throw new OverflowException(capacity.ToString(CultureInfo.InvariantCulture));
            value = new char[capacity];
        }

        public JStringBuffer(string str)
        {
            if (str == null) throw new NullReferenceException();
            value = new char[str.Length + 16];
            Append(str);
        }

        private void EnsureCapacity(int min)
        {
            if (min > value.Length)
            {
                int n = value.Length * 2 + 2;
                if (n < min) n = min;
                var nv = new char[n];
                Array.Copy(value, 0, nv, 0, count);
                value = nv;
            }
        }

        public int Length()
        {
            lock (sync) { return count; }
        }

        public int Capacity()
        {
            lock (sync) { return value.Length; }
        }

        public char CharAt(int index)
        {
            lock (sync)
            {
                if (index < 0 || index >= count) throw new StringIndexOutOfBoundsException("index " + index);
                return value[index];
            }
        }

        public void SetCharAt(int index, char ch)
        {
            lock (sync)
            {
                if (index < 0 || index >= count) throw new StringIndexOutOfBoundsException("index " + index);
                value[index] = ch;
            }
        }

        public void SetLength(int newLength)
        {
            lock (sync)
            {
                if (newLength < 0) throw new StringIndexOutOfBoundsException("length " + newLength);
                EnsureCapacity(newLength);
                for (int i = count; i < newLength; i++) value[i] = '\0';
                count = newLength;
            }
        }

        public JStringBuffer Append(string str)
        {
            lock (sync)
            {
                if (str == null) str = "null";
                int len = str.Length;
                EnsureCapacity(count + len);
                str.CopyTo(0, value, count, len);
                count += len;
                return this;
            }
        }

        public JStringBuffer Append(object obj) { return Append(obj == null ? "null" : obj.ToString()); }
        public JStringBuffer Append(JStringBuffer sb) { return Append((object)sb); }
        public JStringBuffer Append(char[] str) { return Append(str, 0, str.Length); }

        public JStringBuffer Append(char[] str, int offset, int len)
        {
            lock (sync)
            {
                if (offset < 0 || len < 0 || offset + len > str.Length) throw new StringIndexOutOfBoundsException("append");
                EnsureCapacity(count + len);
                Array.Copy(str, offset, value, count, len);
                count += len;
                return this;
            }
        }

        public JStringBuffer Append(bool b) { return Append(b ? "true" : "false"); }

        public JStringBuffer Append(char c)
        {
            lock (sync)
            {
                EnsureCapacity(count + 1);
                value[count++] = c;
                return this;
            }
        }

        public JStringBuffer Append(int i) { return Append(i.ToString(CultureInfo.InvariantCulture)); }
        public JStringBuffer Append(long l) { return Append(l.ToString(CultureInfo.InvariantCulture)); }
        public JStringBuffer Append(float f) { return Append(f.ToString(CultureInfo.InvariantCulture)); }
        public JStringBuffer Append(double d) { return Append(d.ToString(CultureInfo.InvariantCulture)); }

        public JStringBuffer Insert(int offset, string str)
        {
            lock (sync)
            {
                if (offset < 0 || offset > count) throw new StringIndexOutOfBoundsException("offset " + offset);
                if (str == null) str = "null";
                int len = str.Length;
                EnsureCapacity(count + len);
                Array.Copy(value, offset, value, offset + len, count - offset);
                str.CopyTo(0, value, offset, len);
                count += len;
                return this;
            }
        }

        public JStringBuffer Insert(int offset, char[] str) { return Insert(offset, new string(str)); }
        public JStringBuffer Insert(int offset, object obj) { return Insert(offset, obj == null ? "null" : obj.ToString()); }
        public JStringBuffer Insert(int offset, bool b) { return Insert(offset, b ? "true" : "false"); }
        public JStringBuffer Insert(int offset, char c) { return Insert(offset, c.ToString()); }
        public JStringBuffer Insert(int offset, int i) { return Insert(offset, i.ToString(CultureInfo.InvariantCulture)); }
        public JStringBuffer Insert(int offset, long l) { return Insert(offset, l.ToString(CultureInfo.InvariantCulture)); }
        public JStringBuffer Insert(int offset, float f) { return Insert(offset, f.ToString(CultureInfo.InvariantCulture)); }
        public JStringBuffer Insert(int offset, double d) { return Insert(offset, d.ToString(CultureInfo.InvariantCulture)); }

        public JStringBuffer Delete(int start, int end)
        {
            lock (sync)
            {
                if (end > count) end = count;
                if (start < 0 || start > end) throw new StringIndexOutOfBoundsException("start " + start);
                int len = end - start;
                if (len > 0)
                {
                    Array.Copy(value, end, value, start, count - end);
                    count -= len;
                }
                return this;
            }
        }

        public JStringBuffer DeleteCharAt(int index)
        {
            lock (sync)
            {
                if (index < 0 || index >= count) throw new StringIndexOutOfBoundsException("index " + index);
                Array.Copy(value, index + 1, value, index, count - index - 1);
                count--;
                return this;
            }
        }

        public JStringBuffer Reverse()
        {
            lock (sync)
            {
                int i = 0;
                int j = count - 1;
                while (i < j)
                {
                    char t = value[i];
                    value[i] = value[j];
                    value[j] = t;
                    i++;
                    j--;
                }
                return this;
            }
        }

        public override string ToString()
        {
            lock (sync)
            {
                return new string(value, 0, count);
            }
        }
    }
}
