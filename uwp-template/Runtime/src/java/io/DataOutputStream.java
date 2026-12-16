package java.io;

public class DataOutputStream extends OutputStream {
    protected OutputStream out;
    protected int written;

    public DataOutputStream(OutputStream out) {
        this.out = out;
    }

    public void write(int b) throws IOException {
        out.write(b);
        written++;
    }

    public void write(byte[] b, int off, int len) throws IOException {
        out.write(b, off, len);
        written += len;
    }

    public void flush() throws IOException {
        out.flush();
    }

    public void close() throws IOException {
        out.close();
    }

    public final int size() {
        return written;
    }

    public final void writeBoolean(boolean v) throws IOException {
        write(v ? 1 : 0);
    }

    public final void writeByte(int v) throws IOException {
        write(v);
    }

    public final void writeShort(int v) throws IOException {
        write((v >>> 8) & 0xFF);
        write(v & 0xFF);
    }

    public final void writeChar(int v) throws IOException {
        writeShort(v);
    }

    public final void writeInt(int v) throws IOException {
        write((v >>> 24) & 0xFF);
        write((v >>> 16) & 0xFF);
        write((v >>> 8) & 0xFF);
        write(v & 0xFF);
    }

    public final void writeLong(long v) throws IOException {
        writeInt((int) (v >>> 32));
        writeInt((int) v);
    }

    public final void writeFloat(float v) throws IOException {
        writeInt(Float.floatToIntBits(v));
    }

    public final void writeDouble(double v) throws IOException {
        writeLong(Double.doubleToLongBits(v));
    }

    public final void writeUTF(String str) throws IOException {
        int len = str.length();
        int utflen = 0;
        for (int i = 0; i < len; i++) {
            char c = str.charAt(i);
            if (c >= 0x0001 && c <= 0x007F) utflen += 1;
            else if (c <= 0x07FF) utflen += 2;
            else utflen += 3;
        }
        if (utflen > 65535) throw new UTFDataFormatException("encoded string too long");
        writeShort(utflen);
        for (int i = 0; i < len; i++) {
            char c = str.charAt(i);
            if (c >= 0x0001 && c <= 0x007F) {
                write(c);
            } else if (c <= 0x07FF) {
                write(0xC0 | (c >> 6));
                write(0x80 | (c & 0x3F));
            } else {
                write(0xE0 | (c >> 12));
                write(0x80 | ((c >> 6) & 0x3F));
                write(0x80 | (c & 0x3F));
            }
        }
    }
}
