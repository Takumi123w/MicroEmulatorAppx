package org.microemu.android.media;

import android.app.Activity;
import android.media.AudioFormat;
import android.media.AudioRecord;
import android.media.MediaRecorder;
import android.content.pm.PackageManager;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.OutputStream;

import javax.microedition.media.Control;
import javax.microedition.media.MediaException;
import javax.microedition.media.Player;
import javax.microedition.media.control.RecordControl;

import org.microemu.media.BasicPlayer;

/**
 * Player for "capture://audio". Records the microphone as 16 kHz mono 16-bit PCM and writes it to the
 * game's stream as a WAV file when the game calls commit().
 */
public class MicPlayer extends BasicPlayer {
    private static final int RATE = 16000;
    /** Largest recording kept in memory, about 5 minutes of audio. */
    private static final int MAX_BYTES = RATE * 2 * 300;
    private static final int REQUEST_CODE = 4403;

    private final RecordControl recordControl = new RecordCtl();
    private final ByteArrayOutputStream pcm = new ByteArrayOutputStream();
    private OutputStream stream;
    private int sizeLimit = MAX_BYTES;
    private AudioRecord recorder;
    private Thread worker;
    private volatile boolean recording;

    public void start() throws MediaException {
        setState(Player.STARTED);
    }

    public void stop() throws MediaException {
        setState(Player.PREFETCHED);
    }

    public void close() {
        stopRecording();
        setState(Player.CLOSED);
    }

    public void deallocate() {
        stopRecording();
        setState(Player.UNREALIZED);
    }

    public String getContentType() {
        return "audio/x-wav";
    }

    public Control getControl(String controlType) {
        if (controlType != null && controlType.indexOf("RecordControl") >= 0) {
            return recordControl;
        }
        return null;
    }

    public Control[] getControls() {
        return new Control[] { recordControl };
    }

    private void startRecording() throws MediaException {
        if (recording) {
            return;
        }
        Activity a = CameraPreview.activity;
        if (android.os.Build.VERSION.SDK_INT >= 23 && a != null
                && a.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO)
                != PackageManager.PERMISSION_GRANTED) {
            final Activity ui = a;
            ui.runOnUiThread(new Runnable() {
                public void run() {
                    ui.requestPermissions(new String[] { android.Manifest.permission.RECORD_AUDIO }, REQUEST_CODE);
                }
            });
            throw new MediaException("microphone permission needed: allow it, then record again");
        }
        int minBuf = AudioRecord.getMinBufferSize(RATE, AudioFormat.CHANNEL_IN_MONO,
                AudioFormat.ENCODING_PCM_16BIT);
        if (minBuf <= 0) {
            throw new MediaException("microphone is not available");
        }
        final int bufSize = minBuf;
        try {
            recorder = new AudioRecord(MediaRecorder.AudioSource.MIC, RATE, AudioFormat.CHANNEL_IN_MONO,
                    AudioFormat.ENCODING_PCM_16BIT, bufSize * 2);
            recorder.startRecording();
        } catch (Exception e) {
            throw new MediaException("microphone failed: " + e);
        }
        recording = true;
        worker = new Thread(new Runnable() {
            public void run() {
                byte[] buf = new byte[bufSize];
                while (recording) {
                    int n = recorder.read(buf, 0, buf.length);
                    if (n <= 0) {
                        continue;
                    }
                    synchronized (pcm) {
                        int room = sizeLimit - pcm.size();
                        if (room <= n) {
                            if (room > 0) {
                                pcm.write(buf, 0, room);
                            }
                            recording = false;
                            break;
                        }
                        pcm.write(buf, 0, n);
                    }
                }
            }
        }, "mic-record");
        worker.start();
    }

    private void stopRecording() {
        recording = false;
        Thread w = worker;
        worker = null;
        if (w != null) {
            try {
                w.join(500);
            } catch (InterruptedException ignored) {
            }
        }
        AudioRecord r = recorder;
        recorder = null;
        if (r != null) {
            try {
                r.stop();
            } catch (Exception ignored) {
            }
            r.release();
        }
    }

    private void writeWav(OutputStream out, byte[] data) throws IOException {
        int dataLen = data.length;
        int byteRate = RATE * 2;
        byte[] h = new byte[44];
        put(h, 0, "RIFF");
        le32(h, 4, 36 + dataLen);
        put(h, 8, "WAVE");
        put(h, 12, "fmt ");
        le32(h, 16, 16);
        le16(h, 20, 1);            // PCM
        le16(h, 22, 1);            // mono
        le32(h, 24, RATE);
        le32(h, 28, byteRate);
        le16(h, 32, 2);            // block align
        le16(h, 34, 16);           // bits per sample
        put(h, 36, "data");
        le32(h, 40, dataLen);
        out.write(h);
        out.write(data);
        out.flush();
    }

    private static void put(byte[] b, int off, String s) {
        for (int i = 0; i < 4; i++) {
            b[off + i] = (byte) s.charAt(i);
        }
    }

    private static void le16(byte[] b, int off, int v) {
        b[off] = (byte) v;
        b[off + 1] = (byte) (v >> 8);
    }

    private static void le32(byte[] b, int off, int v) {
        le16(b, off, v);
        b[off + 2] = (byte) (v >> 16);
        b[off + 3] = (byte) (v >> 24);
    }

    private class RecordCtl implements RecordControl {
        public void setRecordStream(OutputStream out) {
            stream = out;
        }

        public void setRecordLocation(String location) throws IOException, MediaException {
            throw new MediaException("recording to a file location is not supported");
        }

        public String getContentType() {
            return "audio/x-wav";
        }

        public void startRecord() {
            try {
                startRecording();
            } catch (MediaException e) {
                System.out.println("[IDE] mic: " + e.getMessage());
            }
        }

        public void stopRecord() {
            stopRecording();
        }

        public void commit() throws IOException {
            if (stream == null) {
                throw new IOException("no record stream set");
            }
            byte[] data;
            synchronized (pcm) {
                data = pcm.toByteArray();
            }
            writeWav(stream, data);
        }

        public int setRecordSizeLimit(int limit) throws MediaException {
            if (limit <= 0) {
                throw new MediaException("size limit must be positive");
            }
            sizeLimit = Math.min(limit, MAX_BYTES);
            return sizeLimit;
        }

        public void reset() throws IOException {
            stopRecording();
            synchronized (pcm) {
                pcm.reset();
            }
        }
    }
}
