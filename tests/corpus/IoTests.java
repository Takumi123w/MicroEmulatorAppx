// java.io streams used for save data and network payloads.
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.IOException;
import java.io.InputStream;

public class IoTests {
    public static String run() {
        StringBuffer out = new StringBuffer();
        try {
            ByteArrayOutputStream bos = new ByteArrayOutputStream();
            DataOutputStream dos = new DataOutputStream(bos);
            dos.writeInt(-123456);
            dos.writeShort(65000);
            dos.writeByte(200);
            dos.writeBoolean(true);
            dos.writeLong(1L << 50);
            dos.writeChar('Z');
            dos.writeUTF("plain ascii");
            dos.write(new byte[] { 1, 2, 3 }, 1, 2);
            dos.flush();
            byte[] bytes = bos.toByteArray();
            out.append("size ").append(bytes.length).append(' ').append(bos.size()).append('\n');
            out.append("head ").append(bytes[0]).append(' ').append(bytes[1]).append(' ')
               .append(bytes[2]).append(' ').append(bytes[3]).append('\n');

            DataInputStream dis = new DataInputStream(new ByteArrayInputStream(bytes));
            out.append(dis.readInt()).append(' ').append(dis.readUnsignedShort()).append(' ')
               .append(dis.readUnsignedByte()).append(' ').append(dis.readBoolean()).append(' ')
               .append(dis.readLong()).append(' ').append(dis.readChar()).append(' ')
               .append(dis.readUTF()).append(' ').append(dis.readByte()).append(' ')
               .append(dis.readByte()).append('\n');
            try {
                dis.readInt();
                out.append("no-eof ");
            } catch (IOException e) {
                out.append("eof\n");
            }

            // Raw byte streams.
            InputStream in = new ByteArrayInputStream("hello world".getBytes());
            int first = in.read();
            byte[] buf = new byte[4];
            int n = in.read(buf, 0, 4);
            out.append(first).append(' ').append(n).append(' ').append(new String(buf, 0, n)).append(' ')
               .append(in.available()).append(' ');
            int skipped = (int) in.skip(3);
            int rest = in.read();
            out.append(skipped).append(' ').append((char) rest).append(' ').append(in.read(new byte[64])).append(' ')
               .append(in.read()).append('\n');
            in.close();

            // Writing text as bytes and back.
            ByteArrayOutputStream text = new ByteArrayOutputStream();
            text.write("ab".getBytes());
            text.write('c');
            out.append(new String(text.toByteArray())).append(' ').append(text.size()).append('\n');
            text.reset();
            out.append("reset ").append(text.size()).append('\n');
        } catch (IOException e) {
            out.append("unexpected ").append(e.getMessage());
        }
        return out.toString();
    }
}
