package org.microemu.android.device.ui;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.RectF;
import android.os.SystemClock;

/**
 * Counts the frames the MIDlet draws and reports frames per second once every second.
 * Used by the emulator log header. Call {@link #tick()} once per drawn frame, on the UI thread.
 */
public final class FpsMeter {
    /** A window with no frame for this long counts as 0 fps (the game stopped drawing). */
    private static final long STALE_MS = 1500;

    private static int fps = 0;
    private static int frames = 0;
    private static long windowStart = 0;
    private static long lastFrameAt = 0;
    private static Runnable onChange;

    private static final Paint textPaint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private static final Paint boxPaint = new Paint();
    static {
        textPaint.setColor(Color.rgb(0xEE, 0xEE, 0xEE));
        boxPaint.setColor(0x99000000);
    }

    private FpsMeter() {
    }

    /** Small FPS and memory readout in the game screen's top-left corner. */
    /** Draws the readout in game coordinates, sized from the game screen width so it scales with the screen. */
    /** false in built APKs, so the readout is not drawn there */
    public static volatile boolean showOverlay = true;

    public static void drawOverlay(Canvas c, float gameWidth) {
        if (!showOverlay) {
            return;
        }
        String text = "FPS " + fps();
        float textSize = Math.max(5f, gameWidth * 0.030f);
        textPaint.setTextSize(textSize);
        float pad = gameWidth * 0.010f;
        float margin = gameWidth * 0.012f;
        float w = textPaint.measureText(text) + 2 * pad;
        float h = textSize + 2 * pad;
        c.drawRoundRect(new RectF(margin, margin, margin + w, margin + h), pad, pad, boxPaint);
        c.drawText(text, margin + pad, margin + pad + textSize * 0.85f, textPaint);
    }

    /** Called when the value changes, so the header can redraw. */
    public static void setOnChange(Runnable r) {
        onChange = r;
    }

    /** The last measured frames per second, or 0 if nothing has been drawn recently. */
    public static int fps() {
        if (lastFrameAt == 0 || SystemClock.uptimeMillis() - lastFrameAt > STALE_MS) {
            return 0;
        }
        return fps;
    }

    public static void tick() {
        long now = SystemClock.uptimeMillis();
        if (windowStart == 0) {
            windowStart = now;
        }
        frames++;
        lastFrameAt = now;
        long elapsed = now - windowStart;
        if (elapsed >= 1000) {
            fps = (int) (frames * 1000L / elapsed);
            frames = 0;
            windowStart = now;
            if (onChange != null) {
                onChange.run();
            }
        }
    }
}
