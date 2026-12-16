package java.io;

// Decodes an InputStream as UTF-8 into UTF-16 chars (J2ME's default encoding).
// The runtime has no Reader base class, so this stands alone.
public class InputStreamReader {
    private final InputStream in;
    private int pendingLow = -1;

    public InputStreamReader(InputStream in) {
        this.in = in;
    }

    // The encoding name is accepted for API compatibility; only UTF-8 is decoded.
    public InputStreamReader(InputStream in, String enc) {
        this.in = in;
    }

    public int read() throws IOException {
        if (pendingLow >= 0) {
            int c = pendingLow;
            pendingLow = -1;
            return c;
        }
        int b0 = in.read();
        if (b0 < 0) return -1;
        if (b0 < 0x80) return b0;

        int need;
        int cp;
        if ((b0 & 0xE0) == 0xC0) {
            need = 1;
            cp = b0 & 0x1F;
        } else if ((b0 & 0xF0) == 0xE0) {
            need = 2;
            cp = b0 & 0x0F;
        } else if ((b0 & 0xF8) == 0xF0) {
            need = 3;
            cp = b0 & 0x07;
        } else {
            return 0xFFFD;
        }
        for (int i = 0; i < need; i++) {
            int b = in.read();
            if (b < 0) return 0xFFFD;
            cp = (cp << 6) | (b & 0x3F);
        }
        if (cp >= 0x10000) {
            // Supplementary character: emit a surrogate pair, returning the low half next.
            int v = cp - 0x10000;
            pendingLow = 0xDC00 | (v & 0x3FF);
            return 0xD800 | (v >> 10);
        }
        return cp;
    }

    public int read(char[] cbuf, int off, int len) throws IOException {
        if (len == 0) return 0;
        int n = 0;
        while (n < len) {
            int c = read();
            if (c < 0) break;
            cbuf[off + n] = (char) c;
            n++;
        }
        return n == 0 ? -1 : n;
    }

    public int read(char[] cbuf) throws IOException {
        return read(cbuf, 0, cbuf.length);
    }

    public boolean ready() throws IOException {
        return pendingLow >= 0 || in.available() > 0;
    }

    public void close() throws IOException {
        in.close();
    }
}
