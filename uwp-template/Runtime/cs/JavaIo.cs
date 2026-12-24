// Direct C# 7.3 port of the java.io classes from uwp-template/Runtime/rt.jar.
// Pure C# with zero reflection or dynamic codegen (safe for UWP / .NET Native ARM).
using System;
using System.Text;

namespace MicroEmu.Rt.JavaIo
{
    public class IOException : Exception
    {
        public IOException() : base() { }
        public IOException(string message) : base(message) { }
    }

    public class EOFException : IOException
    {
        public EOFException() : base() { }
        public EOFException(string message) : base(message) { }
    }

    public class UTFDataFormatException : IOException
    {
        public UTFDataFormatException() : base() { }
        public UTFDataFormatException(string message) : base(message) { }
    }

    public abstract class InputStream
    {
        public abstract int Read();

        public virtual int Read(byte[] b)
        {
            return Read(b, 0, b.Length);
        }

        public virtual int Read(byte[] b, int off, int len)
        {
            if (b == null) throw new NullReferenceException();
            if (off < 0 || len < 0 || off + len > b.Length) throw new IndexOutOfRangeException();
            if (len == 0) return 0;
            int c = Read();
            if (c == -1) return -1;
            b[off] = (byte)c;
            int i = 1;
            for (; i < len; i++)
            {
                c = Read();
                if (c == -1) break;
                b[off + i] = (byte)c;
            }
            return i;
        }

        public virtual long Skip(long n)
        {
            long skipped = 0;
            while (skipped < n && Read() != -1) skipped++;
            return skipped;
        }

        public virtual int Available() { return 0; }
        public virtual void Close() { }
        public virtual void Mark(int readlimit) { }
        public virtual void Reset() { throw new IOException("mark/reset not supported"); }
        public virtual bool MarkSupported() { return false; }
    }

    public abstract class OutputStream
    {
        public abstract void Write(int b);

        public virtual void Write(byte[] b)
        {
            Write(b, 0, b.Length);
        }

        public virtual void Write(byte[] b, int off, int len)
        {
            if (b == null) throw new NullReferenceException();
            if (off < 0 || len < 0 || off + len > b.Length) throw new IndexOutOfRangeException();
            for (int i = 0; i < len; i++) Write(b[off + i]);
        }

        public virtual void Flush() { }
        public virtual void Close() { }
    }

    public class ByteArrayInputStream : InputStream
    {
        protected byte[] buf;
        protected int pos;
        protected int count;
        protected int mark;

        public ByteArrayInputStream(byte[] buf)
        {
            this.buf = buf;
            this.count = buf.Length;
        }

        public ByteArrayInputStream(byte[] buf, int offset, int length)
        {
            this.buf = buf;
            this.pos = offset;
            this.count = Math.Min(offset + length, buf.Length);
            this.mark = offset;
        }

        public override int Read()
        {
            return pos < count ? buf[pos++] : -1;
        }

        public override int Read(byte[] b, int off, int len)
        {
            if (b == null) throw new NullReferenceException();
            if (off < 0 || len < 0 || off + len > b.Length) throw new IndexOutOfRangeException();
            if (pos >= count) return -1;
            int avail = count - pos;
            if (len > avail) len = avail;
            if (len <= 0) return 0;
            Buffer.BlockCopy(buf, pos, b, off, len);
            pos += len;
            return len;
        }

        public override long Skip(long n)
        {
            long k = count - pos;
            if (n < k) k = n < 0 ? 0 : n;
            pos += (int)k;
            return k;
        }

        public override int Available() { return count - pos; }
        public override bool MarkSupported() { return true; }
        public override void Mark(int readAheadLimit) { mark = pos; }
        public override void Reset() { pos = mark; }
        public override void Close() { }
    }

    public class ByteArrayOutputStream : OutputStream
    {
        protected byte[] buf;
        protected int count;

        public ByteArrayOutputStream() : this(32) { }

        public ByteArrayOutputStream(int size)
        {
            if (size < 0) throw new ArgumentException("size " + size);
            buf = new byte[size];
        }

        private void Ensure(int min)
        {
            if (min > buf.Length)
            {
                int n = buf.Length * 2 + 16;
                if (n < min) n = min;
                var nb = new byte[n];
                Buffer.BlockCopy(buf, 0, nb, 0, count);
                buf = nb;
            }
        }

        public override void Write(int b)
        {
            Ensure(count + 1);
            buf[count++] = (byte)b;
        }

        public override void Write(byte[] b, int off, int len)
        {
            if (b == null) throw new NullReferenceException();
            if (off < 0 || len < 0 || off + len > b.Length) throw new IndexOutOfRangeException();
            Ensure(count + len);
            Buffer.BlockCopy(b, off, buf, count, len);
            count += len;
        }

        public void WriteTo(OutputStream output)
        {
            output.Write(buf, 0, count);
        }

        public void Reset() { count = 0; }

        public byte[] ToByteArray()
        {
            var copy = new byte[count];
            Buffer.BlockCopy(buf, 0, copy, 0, count);
            return copy;
        }

        public int Size() { return count; }

        public override string ToString()
        {
            return Encoding.UTF8.GetString(buf, 0, count);
        }
    }

    public class DataInputStream : InputStream
    {
        protected InputStream inner;

        public DataInputStream(InputStream inner)
        {
            this.inner = inner;
        }

        public override int Read() { return inner.Read(); }
        public override int Read(byte[] b, int off, int len) { return inner.Read(b, off, len); }
        public override int Available() { return inner.Available(); }
        public override bool MarkSupported() { return inner.MarkSupported(); }
        public override void Mark(int readlimit) { inner.Mark(readlimit); }
        public override void Reset() { inner.Reset(); }
        public override void Close() { inner.Close(); }

        public void ReadFully(byte[] b) { ReadFully(b, 0, b.Length); }

        public void ReadFully(byte[] b, int off, int len)
        {
            int n = 0;
            while (n < len)
            {
                int count = inner.Read(b, off + n, len - n);
                if (count < 0) throw new EOFException();
                n += count;
            }
        }

        public int SkipBytes(int n)
        {
            int total = 0;
            while (total < n && inner.Read() != -1) total++;
            return total;
        }

        public bool ReadBoolean() { return ReadUnsignedByte() != 0; }
        public sbyte ReadByte() { return (sbyte)ReadUnsignedByte(); }

        public int ReadUnsignedByte()
        {
            int c = inner.Read();
            if (c < 0) throw new EOFException();
            return c;
        }

        public short ReadShort() { return (short)ReadUnsignedShort(); }

        public int ReadUnsignedShort()
        {
            int a = ReadUnsignedByte();
            int b = ReadUnsignedByte();
            return (a << 8) | b;
        }

        public char ReadChar() { return (char)ReadUnsignedShort(); }

        public int ReadInt()
        {
            int a = ReadUnsignedByte();
            int b = ReadUnsignedByte();
            int c = ReadUnsignedByte();
            int d = ReadUnsignedByte();
            return (a << 24) | (b << 16) | (c << 8) | d;
        }

        public long ReadLong()
        {
            long hi = (uint)ReadInt();
            long lo = (uint)ReadInt();
            return (hi << 32) | lo;
        }

        public float ReadFloat()
        {
            int bits = ReadInt();
            return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        }

        public double ReadDouble()
        {
            long bits = ReadLong();
            return BitConverter.Int64BitsToDouble(bits);
        }

        public string ReadUTF()
        {
            int len = ReadUnsignedShort();
            var bytes = new byte[len];
            ReadFully(bytes);
            return DecodeUTF(bytes);
        }

        internal static string DecodeUTF(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length);
            int i = 0;
            while (i < bytes.Length)
            {
                int c = bytes[i];
                if (c < 0x80)
                {
                    sb.Append((char)c);
                    i++;
                }
                else if ((c & 0xE0) == 0xC0)
                {
                    if (i + 1 >= bytes.Length) throw new UTFDataFormatException("truncated");
                    sb.Append((char)(((c & 0x1F) << 6) | (bytes[i + 1] & 0x3F)));
                    i += 2;
                }
                else if ((c & 0xF0) == 0xE0)
                {
                    if (i + 2 >= bytes.Length) throw new UTFDataFormatException("truncated");
                    sb.Append((char)(((c & 0x0F) << 12) | ((bytes[i + 1] & 0x3F) << 6) | (bytes[i + 2] & 0x3F)));
                    i += 3;
                }
                else
                {
                    throw new UTFDataFormatException("bad byte");
                }
            }
            return sb.ToString();
        }
    }

    public class DataOutputStream : OutputStream
    {
        protected OutputStream inner;
        protected int written;

        public DataOutputStream(OutputStream inner)
        {
            this.inner = inner;
        }

        public override void Write(int b)
        {
            inner.Write(b);
            written++;
        }

        public override void Write(byte[] b, int off, int len)
        {
            inner.Write(b, off, len);
            written += len;
        }

        public override void Flush() { inner.Flush(); }
        public override void Close() { inner.Close(); }
        public int Size() { return written; }
        public void WriteBoolean(bool v) { Write(v ? 1 : 0); }
        public void WriteByte(int v) { Write(v); }

        public void WriteShort(int v)
        {
            Write((int)((uint)v >> 8) & 0xFF);
            Write(v & 0xFF);
        }

        public void WriteChar(int v) { WriteShort(v); }

        public void WriteInt(int v)
        {
            Write((int)((uint)v >> 24) & 0xFF);
            Write((int)((uint)v >> 16) & 0xFF);
            Write((int)((uint)v >> 8) & 0xFF);
            Write(v & 0xFF);
        }

        public void WriteLong(long v)
        {
            WriteInt((int)((ulong)v >> 32));
            WriteInt((int)v);
        }

        public void WriteFloat(float v)
        {
            int bits = BitConverter.ToInt32(BitConverter.GetBytes(v), 0);
            WriteInt(bits);
        }

        public void WriteDouble(double v)
        {
            WriteLong(BitConverter.DoubleToInt64Bits(v));
        }

        public void WriteUTF(string str)
        {
            int len = str.Length;
            int utflen = 0;
            for (int i = 0; i < len; i++)
            {
                char c = str[i];
                if (c >= 0x0001 && c <= 0x007F) utflen += 1;
                else if (c <= 0x07FF) utflen += 2;
                else utflen += 3;
            }
            if (utflen > 65535) throw new UTFDataFormatException("encoded string too long");
            WriteShort(utflen);
            for (int i = 0; i < len; i++)
            {
                char c = str[i];
                if (c >= 0x0001 && c <= 0x007F)
                {
                    Write(c);
                }
                else if (c <= 0x07FF)
                {
                    Write(0xC0 | (c >> 6));
                    Write(0x80 | (c & 0x3F));
                }
                else
                {
                    Write(0xE0 | (c >> 12));
                    Write(0x80 | ((c >> 6) & 0x3F));
                    Write(0x80 | (c & 0x3F));
                }
            }
        }
    }

    public class InputStreamReader
    {
        private readonly InputStream inner;
        private int pendingLow = -1;

        public InputStreamReader(InputStream inner)
        {
            this.inner = inner;
        }

        public InputStreamReader(InputStream inner, string enc)
        {
            this.inner = inner;
        }

        public int Read()
        {
            if (pendingLow >= 0)
            {
                int c = pendingLow;
                pendingLow = -1;
                return c;
            }
            int b0 = inner.Read();
            if (b0 < 0) return -1;
            if (b0 < 0x80) return b0;

            int need;
            int cp;
            if ((b0 & 0xE0) == 0xC0) { need = 1; cp = b0 & 0x1F; }
            else if ((b0 & 0xF0) == 0xE0) { need = 2; cp = b0 & 0x0F; }
            else if ((b0 & 0xF8) == 0xF0) { need = 3; cp = b0 & 0x07; }
            else return 0xFFFD;

            for (int i = 0; i < need; i++)
            {
                int b = inner.Read();
                if (b < 0) return 0xFFFD;
                cp = (cp << 6) | (b & 0x3F);
            }
            if (cp >= 0x10000)
            {
                int v = cp - 0x10000;
                pendingLow = 0xDC00 | (v & 0x3FF);
                return 0xD800 | (v >> 10);
            }
            return cp;
        }

        public int Read(char[] cbuf, int off, int len)
        {
            if (len == 0) return 0;
            int n = 0;
            while (n < len)
            {
                int c = Read();
                if (c < 0) break;
                cbuf[off + n] = (char)c;
                n++;
            }
            return n == 0 ? -1 : n;
        }

        public int Read(char[] cbuf) { return Read(cbuf, 0, cbuf.Length); }
        public bool Ready() { return pendingLow >= 0 || inner.Available() > 0; }
        public void Close() { inner.Close(); }
    }
}
