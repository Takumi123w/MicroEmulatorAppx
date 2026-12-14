package javax.microedition.media;

import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.Vector;

import javax.microedition.io.Connector;

import org.microemu.android.media.AndroidAudioPlayer;

import android.media.AudioFormat;
import android.media.AudioManager;
import android.media.AudioTrack;

/** JSR 135 entry point for Android: audio players via MediaPlayer, tones via AudioTrack. */
public final class Manager {

    public static final String TONE_DEVICE_LOCATOR = "device://tone";

    private static final int TONE_RATE = 22050;

    /** Writes to the emulator's own log panel, the same lines as the app's other [IDE] output. */
    private static void log(String msg) {
        System.out.println("[IDE] audio " + msg);
    }

    private static final Vector<Player> players = new Vector<Player>();

    public static String[] getSupportedContentTypes(String protocol) {
        return new String[] { "audio/x-wav", "audio/mpeg", "audio/midi", "audio/ogg",
                "audio/amr", "audio/amr-wb", "audio/aac", "audio/3gpp", "audio/mp4" };
    }

    public static String[] getSupportedProtocols(String contentType) {
        return new String[] { "http", "file", "resource" };
    }

    public static Player createPlayer(String locator) throws IOException, MediaException {
        log("createPlayer locator=" + locator);
        if (locator.startsWith("capture://audio")) {
            return new org.microemu.android.media.MicPlayer();
        }
        if (locator.startsWith("capture://video") || locator.startsWith("capture://image")) {
            return new org.microemu.android.media.CameraPlayer();
        }
        if (locator.startsWith("capture://")) {
            throw new MediaException("capture is not supported on this device");
        }
        String type = contentTypeFor(locator);
        if (type == null) {
            throw new MediaException("unsupported media locator: " + locator);
        }
        InputStream in = Connector.openInputStream(locator);
        try {
            return createPlayer(in, type);
        } finally {
            in.close();
        }
    }

    public static Player createPlayer(InputStream stream, String type) throws IOException, MediaException {
        log("createPlayer stream type=" + type);
        if (type == null) {
            throw new IllegalArgumentException("content type is null");
        }
        String ext = extensionFor(type);
        if (ext == null) {
            throw new MediaException("unsupported content type: " + type);
        }
        if (AndroidAudioPlayer.cacheDir == null) {
            throw new MediaException("media cache folder is not set");
        }
        File file = File.createTempFile("media", ext, AndroidAudioPlayer.cacheDir);
        FileOutputStream out = new FileOutputStream(file);
        try {
            byte[] buf = new byte[4096];
            // AMR frames streamed in chunks have no file header; add it so MediaPlayer can read them
            byte[] header = amrHeaderFor(type);
            int first = readAtLeast(stream, buf, header == null ? 1 : header.length);
            boolean addedHeader = header != null && first > 0 && !startsWith(buf, first, header);
            if (addedHeader) {
                out.write(header);
            }
            if (first > 0) {
                out.write(buf, 0, first);
            }
            int r;
            long total = first;
            while ((r = stream.read(buf)) != -1) {
                out.write(buf, 0, r);
                total += r;
            }
            log("createPlayer stored " + total + " bytes as " + file.getName()
                    + (addedHeader ? " (AMR header added)" : ""));
        } finally {
            out.close();
        }
        AndroidAudioPlayer player = new AndroidAudioPlayer(file, type);
        players.add(player);
        return player;
    }

    /** Plays a sine tone; frequency 0 is silence, volume is 0..100. */
    public static synchronized void playTone(int frequency, int time, int volume) throws MediaException {
        log("playTone frequency=" + frequency + " time=" + time + " volume=" + volume);
        if (time <= 0) {
            return;
        }
        int n = TONE_RATE * time / 1000;
        if (n <= 0) {
            return;
        }
        int level = Math.max(0, Math.min(100, volume));
        double amp = (level / 100.0) * 0.5 * Short.MAX_VALUE;
        short[] buf = new short[n];
        if (frequency > 0) {
            for (int i = 0; i < n; i++) {
                buf[i] = (short) (amp * Math.sin(2 * Math.PI * frequency * i / TONE_RATE));
            }
        }
        AudioTrack track = new AudioTrack(AudioManager.STREAM_MUSIC, TONE_RATE,
                AudioFormat.CHANNEL_OUT_MONO, AudioFormat.ENCODING_PCM_16BIT, n * 2, AudioTrack.MODE_STATIC);
        track.write(buf, 0, n);
        track.play();
        final AudioTrack done = track;
        new Thread(new Runnable() {
            public void run() {
                try {
                    Thread.sleep(time + 50L);
                } catch (InterruptedException e) {
                    // release anyway
                }
                done.release();
            }
        }).start();
    }

    static void mediaDone(Object objMedia) {
        players.remove(objMedia);
    }

    public static void cleanupMedia() {
        log("cleanupMedia players=" + players.size());
        for (Player p : new Vector<Player>(players)) {
            p.close();
        }
        players.clear();
    }

    private static String contentTypeFor(String locator) {
        String l = locator.toLowerCase();
        if (l.endsWith(".wav")) return "audio/x-wav";
        if (l.endsWith(".mp3")) return "audio/mpeg";
        if (l.endsWith(".mid") || l.endsWith(".midi")) return "audio/midi";
        if (l.endsWith(".ogg")) return "audio/ogg";
        if (l.endsWith(".amr")) return "audio/amr";
        if (l.endsWith(".awb")) return "audio/amr-wb";
        if (l.endsWith(".aac")) return "audio/aac";
        if (l.endsWith(".3gp")) return "audio/3gpp";
        if (l.endsWith(".m4a") || l.endsWith(".mp4")) return "audio/mp4";
        return null;
    }

    /** File header of a bare AMR (narrow or wide band) stream, or null for other content types. */
    private static byte[] amrHeaderFor(String type) {
        if (type.equals("audio/amr")) return ascii("#!AMR\n");
        if (type.equals("audio/amr-wb")) return ascii("#!AMR-WB\n");
        return null;
    }

    private static byte[] ascii(String s) {
        byte[] b = new byte[s.length()];
        for (int i = 0; i < b.length; i++) {
            b[i] = (byte) s.charAt(i);
        }
        return b;
    }

    /** Reads until want bytes are in buf or the stream ends; returns how many bytes were read. */
    private static int readAtLeast(InputStream in, byte[] buf, int want) throws IOException {
        int n = 0;
        while (n < want) {
            int r = in.read(buf, n, want - n);
            if (r == -1) {
                break;
            }
            n += r;
        }
        return n;
    }

    private static boolean startsWith(byte[] data, int len, byte[] prefix) {
        if (len < prefix.length) {
            return false;
        }
        for (int i = 0; i < prefix.length; i++) {
            if (data[i] != prefix[i]) {
                return false;
            }
        }
        return true;
    }

    private static String extensionFor(String type) {
        if (type.equals("audio/x-wav")) return ".wav";
        if (type.equals("audio/mpeg")) return ".mp3";
        if (type.equals("audio/midi")) return ".mid";
        if (type.equals("audio/ogg")) return ".ogg";
        // AMR-NB, AMR-WB, AAC and 3GP/MP4 audio: Android's MediaPlayer decodes these from a file
        if (type.equals("audio/amr")) return ".amr";
        if (type.equals("audio/amr-wb")) return ".awb";
        if (type.equals("audio/aac")) return ".aac";
        if (type.equals("audio/3gpp")) return ".3gp";
        if (type.equals("audio/mp4")) return ".m4a";
        return null;
    }
}
