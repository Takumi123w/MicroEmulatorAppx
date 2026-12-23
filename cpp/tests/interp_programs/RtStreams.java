import java.io.ByteArrayOutputStream;
import java.io.DataOutputStream;
import java.io.IOException;
import java.io.OutputStream;

// Bytecode checks for the rt (Runtime/src) port: filter streams over interpreted streams,
// DataOutputStream.size() semantics, and enum base behaviour through compiled user code.
public class RtStreams {
    static class Sink extends OutputStream {
        byte[] buf = new byte[64];
        int n;
        public void write(int b) throws IOException { buf[n++] = (byte) b; }
        public void write(byte[] b, int off, int len) throws IOException {
            for (int i = 0; i < len; i++) buf[n++] = b[off + i];
        }
    }

    enum Color { RED, GREEN, BLUE }

    // size() counts bytes written through the filter (12); the sink received 12 bytes.
    // Expected 12 * 100 + 12 = 1212.
    public static int dosOverInterpretedSink() throws IOException {
        Sink s = new Sink();
        DataOutputStream d = new DataOutputStream(s);
        d.writeInt(0x01020304);
        d.writeUTF("A\u00e9");
        d.write(new byte[] {1, 2, 3}, 0, 3);
        return d.size() * 100 + s.n;
    }

    // Pre-existing buffer data: size() counts only the filter's own writes (1), the buffer has 2.
    // Expected 1 * 10 + 2 = 12.
    public static int dosSizeIgnoresPriorData() throws IOException {
        ByteArrayOutputStream b = new ByteArrayOutputStream();
        b.write(9);
        DataOutputStream d = new DataOutputStream(b);
        d.writeByte(1);
        return d.size() * 10 + b.size();
    }

    // values().length * 100 + valueOf("GREEN").ordinal() * 10 + BLUE.compareTo(RED) = 312,
    // plus 1000 when name() and toString() agree.
    public static int enumBase() {
        int r = Color.values().length * 100 + Color.valueOf("GREEN").ordinal() * 10
                + Color.BLUE.compareTo(Color.RED);
        if (Color.GREEN.name().equals("GREEN") && Color.GREEN.toString().equals("GREEN")) r += 1000;
        return r;
    }
}
