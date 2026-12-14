package org.microemu.android.media;

import java.io.File;
import java.nio.ByteBuffer;
import java.util.Enumeration;

import javax.microedition.media.Control;
import javax.microedition.media.MediaException;
import javax.microedition.media.Player;
import javax.microedition.media.PlayerListener;

import org.microemu.media.BasicPlayer;

import android.media.AudioAttributes;
import android.media.AudioFormat;
import android.media.AudioManager;
import android.media.AudioTrack;
import android.media.MediaCodec;
import android.media.MediaExtractor;
import android.media.MediaFormat;
import android.media.MediaPlayer;

/**
 * JSR 135 player for audio files backed by Android.
 * Audio the platform can decode (AMR, AAC, MP3, WAV, OGG, 3GP) is decoded with MediaCodec and written
 * straight to an AudioTrack, the same output path the tones use. Anything MediaExtractor cannot read,
 * such as MIDI, falls back to MediaPlayer. The media is first copied to a file in the app cache folder.
 */
public class AndroidAudioPlayer extends BasicPlayer {

    /** App cache folder, set by the activity before any media is created. */
    public static File cacheDir;

    /** Writes to the emulator's own log panel, the same lines as the app's other [IDE] output. */
    private static void log(String msg) {
        System.out.println("[IDE] audio " + msg);
    }

    private static final long TIMEOUT_US = 10000L;

    private final File file;
    private final String contentType;
    private volatile boolean closed = false;
    private volatile boolean playing = false;
    /** Playback position in microseconds, updated by the decoding thread. */
    private volatile long positionUs = 0;
    /** Requested start or seek position in microseconds, or -1 when none is pending. */
    private volatile long seekRequestUs = -1;
    private boolean probed = false;
    private boolean useDecoder = false;
    private long durationUs = -1;
    private int loopsLeft = 0;
    private Thread worker;
    /** Used only when MediaExtractor cannot read the file (for example MIDI). */
    private MediaPlayer fallback;

    public AndroidAudioPlayer(File file, String contentType) {
        this.file = file;
        this.contentType = contentType;
    }

    /** Finds out whether the file has an audio track the decoder path can play. */
    private void probe() throws MediaException {
        if (probed) {
            return;
        }
        probed = true;
        MediaExtractor ex = new MediaExtractor();
        try {
            ex.setDataSource(file.getAbsolutePath());
            int idx = audioTrackIndex(ex);
            if (idx >= 0) {
                MediaFormat f = ex.getTrackFormat(idx);
                if (f.containsKey(MediaFormat.KEY_DURATION)) {
                    durationUs = f.getLong(MediaFormat.KEY_DURATION);
                }
                useDecoder = true;
                log(contentType + " probe: mime=" + f.getString(MediaFormat.KEY_MIME)
                        + " durationUs=" + durationUs);
            } else {
                log(contentType + " probe: no audio track");
            }
        } catch (Exception e) {
            useDecoder = false;
            log(contentType + " probe failed, using MediaPlayer: " + e);
        } finally {
            ex.release();
        }
        if (!useDecoder) {
            prepareFallback();
        }
    }

    private void prepareFallback() throws MediaException {
        try {
            MediaPlayer mp = new MediaPlayer();
            mp.setAudioAttributes(new AudioAttributes.Builder()
                    .setUsage(AudioAttributes.USAGE_MEDIA)
                    .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC)
                    .build());
            mp.setDataSource(file.getAbsolutePath());
            mp.prepare();
            mp.setOnCompletionListener(new MediaPlayer.OnCompletionListener() {
                public void onCompletion(MediaPlayer p) {
                    onFallbackEnded();
                }
            });
            fallback = mp;
            log(contentType + " fallback MediaPlayer prepared, duration=" + mp.getDuration() + "ms");
        } catch (Exception e) {
            throw new MediaException("cannot play " + contentType + ": " + e);
        }
    }

    private void onFallbackEnded() {
        log(contentType + " fallback ended, loopsLeft=" + loopsLeft);
        if (loopsLeft == -1 || loopsLeft > 0) {
            if (loopsLeft > 0) {
                loopsLeft--;
            }
            fallback.seekTo(0);
            fallback.start();
            return;
        }
        setState(Player.PREFETCHED);
        notifyListeners(PlayerListener.END_OF_MEDIA, null);
    }

    private static int audioTrackIndex(MediaExtractor ex) {
        for (int i = 0; i < ex.getTrackCount(); i++) {
            String mime = ex.getTrackFormat(i).getString(MediaFormat.KEY_MIME);
            if (mime != null && mime.startsWith("audio/")) {
                return i;
            }
        }
        return -1;
    }

    private void notifyListeners(String event, Object data) {
        Enumeration e = getListenersVector().elements();
        while (e.hasMoreElements()) {
            PlayerListener l = (PlayerListener) e.nextElement();
            l.playerUpdate(this, event, data);
        }
    }

    public String getContentType() {
        return contentType;
    }

    public void realize() throws MediaException {
        log(contentType + " realize state=" + getState());
        if (getState() == Player.UNREALIZED) {
            setState(Player.REALIZED);
        }
    }

    public void prefetch() throws MediaException {
        if (closed) {
            throw new IllegalStateException("player closed");
        }
        probe();
        log(contentType + " prefetch state=" + getState() + " decoder=" + useDecoder);
        if (getState() != Player.STARTED) {
            setState(Player.PREFETCHED);
        }
    }

    public synchronized void start() throws MediaException {
        if (closed) {
            throw new IllegalStateException("player closed");
        }
        if (getState() == Player.STARTED) {
            return;
        }
        probe();
        int loops = getLoopCount();
        loopsLeft = (loops == -1) ? -1 : Math.max(loops, 1) - 1;
        log(contentType + " start loops=" + loops + " state=" + getState() + " decoder=" + useDecoder
                + " worker=" + (worker != null && worker.isAlive()));
        playing = true;
        if (useDecoder) {
            if (worker == null || !worker.isAlive()) {
                worker = new Thread(new Runnable() {
                    public void run() {
                        runWorker();
                    }
                }, "audio-" + file.getName());
                worker.start();
            }
        } else {
            fallback.start();
        }
        setState(Player.STARTED);
        notifyListeners(PlayerListener.STARTED, Long.valueOf(getMediaTime()));
    }

    public synchronized void stop() throws MediaException {
        if (closed) {
            throw new IllegalStateException("player closed");
        }
        log(contentType + " stop playing=" + playing + " at " + getMediaTime() + "us");
        if (playing) {
            playing = false;
            if (fallback != null && fallback.isPlaying()) {
                fallback.pause();
            }
            setState(Player.PREFETCHED);
            notifyListeners(PlayerListener.STOPPED, Long.valueOf(getMediaTime()));
        }
    }

    public void deallocate() {
        log(contentType + " deallocate state=" + getState());
        playing = false;
        if (fallback != null && fallback.isPlaying()) {
            fallback.pause();
        }
        if (!closed) {
            setState(Player.REALIZED);
        }
    }

    public synchronized void close() {
        if (closed) {
            return;
        }
        log(contentType + " close at " + positionUs + "us, worker=" + (worker != null && worker.isAlive()));
        closed = true;
        playing = false;
        if (worker != null) {
            try {
                worker.join(1000);
            } catch (InterruptedException e) {
                Thread.currentThread().interrupt();
            }
        }
        if (fallback != null) {
            fallback.release();
            fallback = null;
        }
        setState(0);
        notifyListeners(PlayerListener.CLOSED, null);
        file.delete();
    }

    public long getDuration() {
        try {
            probe();
        } catch (MediaException e) {
            return Player.TIME_UNKNOWN;
        }
        if (useDecoder) {
            return durationUs == -1 ? Player.TIME_UNKNOWN : durationUs;
        }
        return fallback == null ? Player.TIME_UNKNOWN : fallback.getDuration() * 1000L;
    }

    public long getMediaTime() {
        if (useDecoder) {
            return positionUs;
        }
        return fallback == null ? Player.TIME_UNKNOWN : fallback.getCurrentPosition() * 1000L;
    }

    public synchronized long setMediaTime(long now) throws MediaException {
        probe();
        log(contentType + " setMediaTime " + now + "us decoder=" + useDecoder);
        if (useDecoder) {
            seekRequestUs = Math.max(0, now);
            positionUs = seekRequestUs;
            return positionUs;
        }
        fallback.seekTo((int) (now / 1000L));
        return getMediaTime();
    }

    public Control getControl(String controlType) {
        return null;
    }

    public Control[] getControls() {
        return new Control[0];
    }

    /** Plays the file through the loops the program asked for, then reports the end of media. */
    private void runWorker() {
        log(contentType + " worker start");
        while (!closed) {
            playOnce();
            if (closed) {
                log(contentType + " worker closed");
                return;
            }
            if (loopsLeft == -1 || loopsLeft > 0) {
                if (loopsLeft > 0) {
                    loopsLeft--;
                }
                log(contentType + " looping, loopsLeft=" + loopsLeft);
                continue;
            }
            log(contentType + " end of media");
            playing = false;
            setState(Player.PREFETCHED);
            notifyListeners(PlayerListener.END_OF_MEDIA, null);
            return;
        }
    }

    /** Decodes the file once, from the pending start position, until the end of the stream or close. */
    private void playOnce() {
        MediaExtractor ex = null;
        MediaCodec codec = null;
        AudioTrack track = null;
        try {
            ex = new MediaExtractor();
            ex.setDataSource(file.getAbsolutePath());
            int idx = audioTrackIndex(ex);
            ex.selectTrack(idx);
            long startUs = seekRequestUs >= 0 ? seekRequestUs : 0;
            seekRequestUs = -1;
            if (startUs > 0) {
                ex.seekTo(startUs, MediaExtractor.SEEK_TO_CLOSEST_SYNC);
            }
            positionUs = startUs;

            MediaFormat inFormat = ex.getTrackFormat(idx);
            codec = MediaCodec.createDecoderByType(inFormat.getString(MediaFormat.KEY_MIME));
            codec.configure(inFormat, null, null, 0);
            codec.start();

            boolean inputDone = false;
            boolean outputDone = false;
            long written = 0;
            boolean paused = false;
            log(contentType + " decode start from " + startUs + "us");
            MediaCodec.BufferInfo info = new MediaCodec.BufferInfo();
            while (!closed && !outputDone) {
                long seekUs = seekRequestUs;
                if (seekUs >= 0) {
                    seekRequestUs = -1;
                    ex.seekTo(seekUs, MediaExtractor.SEEK_TO_CLOSEST_SYNC);
                    codec.flush();
                    inputDone = false;
                }
                if (!playing) {
                    // paused: keep the decoder where it is until playback starts again
                    if (!paused) {
                        log(contentType + " paused at " + positionUs + "us");
                        paused = true;
                    }
                    if (track != null && track.getPlayState() == AudioTrack.PLAYSTATE_PLAYING) {
                        track.pause();
                    }
                    Thread.sleep(20);
                    continue;
                }
                if (paused) {
                    log(contentType + " resumed at " + positionUs + "us");
                    paused = false;
                }
                if (track != null && track.getPlayState() != AudioTrack.PLAYSTATE_PLAYING) {
                    track.play();
                }

                if (!inputDone) {
                    int inIdx = codec.dequeueInputBuffer(TIMEOUT_US);
                    if (inIdx >= 0) {
                        ByteBuffer in = codec.getInputBuffer(inIdx);
                        int size = ex.readSampleData(in, 0);
                        if (size < 0) {
                            codec.queueInputBuffer(inIdx, 0, 0, 0, MediaCodec.BUFFER_FLAG_END_OF_STREAM);
                            inputDone = true;
                        } else {
                            codec.queueInputBuffer(inIdx, 0, size, ex.getSampleTime(), 0);
                            ex.advance();
                        }
                    }
                }

                int outIdx = codec.dequeueOutputBuffer(info, TIMEOUT_US);
                if (outIdx == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) {
                    MediaFormat of = codec.getOutputFormat();
                    log(contentType + " decoder output: rate=" + of.getInteger(MediaFormat.KEY_SAMPLE_RATE)
                            + " channels=" + of.getInteger(MediaFormat.KEY_CHANNEL_COUNT));
                    track = createTrack(of);
                } else if (outIdx >= 0) {
                    if (info.size > 0 && track != null) {
                        ByteBuffer out = codec.getOutputBuffer(outIdx);
                        out.position(info.offset);
                        out.limit(info.offset + info.size);
                        byte[] pcm = new byte[info.size];
                        out.get(pcm);
                        track.write(pcm, 0, pcm.length);
                        written += pcm.length;
                    }
                    positionUs = info.presentationTimeUs;
                    codec.releaseOutputBuffer(outIdx, false);
                    if ((info.flags & MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) {
                        outputDone = true;
                    }
                }
            }
            log(contentType + " decode end: bytes=" + written + " lastPositionUs=" + positionUs
                    + " closed=" + closed + " playing=" + playing);
        } catch (Exception e) {
            log(contentType + " decode failed: " + e);
        } finally {
            if (codec != null) {
                try {
                    codec.stop();
                } catch (Exception ignored) {
                    // already stopped after an error
                }
                codec.release();
            }
            if (track != null) {
                // stop() lets the audio already written finish playing before the track is released
                track.stop();
                track.release();
            }
            if (ex != null) {
                ex.release();
            }
        }
    }

    /** Output track for decoded PCM, in the format the decoder reports. */
    private static AudioTrack createTrack(MediaFormat f) {
        int rate = f.getInteger(MediaFormat.KEY_SAMPLE_RATE);
        int channels = f.getInteger(MediaFormat.KEY_CHANNEL_COUNT);
        int mask = channels == 1 ? AudioFormat.CHANNEL_OUT_MONO : AudioFormat.CHANNEL_OUT_STEREO;
        int min = AudioTrack.getMinBufferSize(rate, mask, AudioFormat.ENCODING_PCM_16BIT);
        int bufferSize = Math.max(min, rate * channels * 2 / 5);
        log("track created: rate=" + rate + " channels=" + channels + " bufferBytes=" + bufferSize);
        return new AudioTrack(AudioManager.STREAM_MUSIC, rate, mask, AudioFormat.ENCODING_PCM_16BIT,
                bufferSize, AudioTrack.MODE_STREAM);
    }
}
