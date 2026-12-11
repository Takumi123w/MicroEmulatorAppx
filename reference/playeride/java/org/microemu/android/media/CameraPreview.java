package org.microemu.android.media;

import android.app.Activity;

import com.test.j2me.CameraXFeed;
import android.content.Context;
import android.content.pm.PackageManager;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Canvas;
import android.graphics.ImageFormat;
import android.graphics.Matrix;
import android.graphics.Paint;
import android.graphics.Rect;
import android.graphics.RectF;
import android.graphics.YuvImage;
import android.hardware.Camera;
import android.view.Gravity;
import android.view.SurfaceHolder;
import android.view.SurfaceView;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;

import java.io.ByteArrayOutputStream;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;

import javax.microedition.media.MediaException;

/**
 * Back-camera preview for JSR-135 "capture://video". Frames are drawn into the game screen at the
 * position and size the game sets on its VideoControl, and getSnapshot() returns the latest frame.
 */
public final class CameraPreview {
    private static final int REQUEST_CODE = 4402;
    private static final int TARGET_W = 320;
    private static final int TARGET_H = 240;

    /** Activity used to ask for the camera permission. Set by MidletActivity. */
    public static Activity activity;
    /** Called when a new frame arrives, so the game screen redraws. Set by the canvas view. */
    private static Runnable invalidator;

    private static Camera camera;
    /** A tiny on-screen surface the camera draws its preview into (a texture is refused by some phones). */
    private static SurfaceView surfaceView;
    private static int orientation;
    private static volatile Bitmap latest;
    private static volatile boolean visible = true;
    private static int dispX, dispY, dispW, dispH;
    private static final Paint paint = new Paint(Paint.FILTER_BITMAP_FLAG);

    private CameraPreview() {
    }

    public static void setInvalidator(Runnable r) {
        invalidator = r;
    }

    /** Opens the back camera and starts the preview. Throws if permission or the camera is missing. */
    public static synchronized void start() throws MediaException {
        if (active) {
            return;
        }
        if (activity == null) {
            throw new MediaException("camera is not available");
        }
        // runtime permissions exist from Android 6; older systems grant the manifest permission at install
        if (android.os.Build.VERSION.SDK_INT >= 23
                && activity.checkSelfPermission(android.Manifest.permission.CAMERA)
                != PackageManager.PERMISSION_GRANTED) {
            final Activity a = activity;
            a.runOnUiThread(new Runnable() {
                public void run() {
                    a.requestPermissions(new String[] { android.Manifest.permission.CAMERA }, REQUEST_CODE);
                }
            });
            throw new MediaException("camera permission needed: allow it, then start again");
        }
        if (USE_CAMERAX) {
            // CameraX (Kotlin) delivers frames to setFrame(); see CameraXFeed.kt
            CameraXFeed.start(activity);
            active = true;
            startRedrawLoop();
            return;
        }
        try {
            openCamera();
            wanted = true;
        } catch (MediaException e) {
            release();
            throw e;
        } catch (Exception e) {
            release();
            throw new MediaException("camera failed: " + e);
        }
    }

    /** Opens the camera and starts its preview. Used at start and whenever the preview has to be reopened. */
    private static void openCamera() throws Exception {
        int id = findBackCamera();
        if (id < 0) {
            throw new MediaException("no back camera");
        }
        Camera.CameraInfo info = new Camera.CameraInfo();
        Camera.getCameraInfo(id, info);
        orientation = info.orientation;
        SurfaceHolder holder = attachPreviewSurface(activity);
        camera = Camera.open(id);
        Camera.Parameters p = camera.getParameters();
        Camera.Size size = closest(p.getSupportedPreviewSizes(), TARGET_W, TARGET_H);
        if (size != null) {
            p.setPreviewSize(size.width, size.height);
        }
        camera.setParameters(p);
        camera.setPreviewDisplay(holder);
        attachCallback();
        Camera.Size ps = p.getPreviewSize();
        previewW = ps.width;
        previewH = ps.height;
        camera.startPreview();
        lastFrameMs = System.currentTimeMillis();
        frameCount = 0;
        startRedrawLoop();
        System.out.println("[IDE] camera preview started " + previewW + "x" + previewH + " orientation=" + orientation);
    }

    /** Stops and frees the camera object only; the preview surface stays in place. */
    private static void closeCameraOnly() {
        if (active && USE_CAMERAX) {
            CameraXFeed.stop();
        }
        active = false;
        closeCameraOnly();
    }

    /** Adds the preview surface to the screen and waits until it exists. */
    private static SurfaceHolder attachPreviewSurface(final Activity a) throws MediaException {
        final CountDownLatch ready = new CountDownLatch(1);
        a.runOnUiThread(new Runnable() {
            public void run() {
                if (surfaceView != null) {
                    ready.countDown();
                    return;
                }
                SurfaceView sv = new SurfaceView(a);
                sv.getHolder().addCallback(new SurfaceHolder.Callback() {
                    public void surfaceCreated(SurfaceHolder h) {
                        ready.countDown();
                    }

                    public void surfaceChanged(SurfaceHolder h, int format, int w, int hh) {
                    }

                    public void surfaceDestroyed(SurfaceHolder h) {
                    }
                });
                ViewGroup content = (ViewGroup) a.findViewById(android.R.id.content);
                // a real preview-sized surface, parked off screen: a 1x1 surface gets only one frame on some phones
                sv.setTranslationX(-10000f);
                sv.setTranslationY(-10000f);
                content.addView(sv, new FrameLayout.LayoutParams(320, 240, Gravity.TOP | Gravity.START));
                surfaceView = sv;
            }
        });
        try {
            if (!ready.await(3, TimeUnit.SECONDS) || surfaceView == null) {
                throw new MediaException("camera preview surface is not ready");
            }
        } catch (InterruptedException e) {
            throw new MediaException("camera preview surface was interrupted");
        }
        return surfaceView.getHolder();
    }

    public static synchronized void release() {
        redrawLoop = false;
        wanted = false;
        if (active && USE_CAMERAX) {
            CameraXFeed.stop();
        }
        active = false;
        final SurfaceView sv = surfaceView;
        surfaceView = null;
        if (sv != null && activity != null) {
            activity.runOnUiThread(new Runnable() {
                public void run() {
                    View parent = (View) sv.getParent();
                    if (parent instanceof ViewGroup) {
                        ((ViewGroup) parent).removeView(sv);
                    }
                }
            });
        }
        if (camera != null) {
            try {
                camera.setPreviewCallback(null);
                camera.stopPreview();
                camera.release();
            } catch (Exception ignored) {
            }
            camera = null;
        }
        latest = null;
        notifyChanged();
    }

    public static boolean isRunning() {
        return active;
    }

    public static void setVisible(boolean v) {
        // the camera picture is always shown while the camera runs
        visible = true;
        notifyChanged();
    }

    public static void setLocation(int x, int y) {
        dispX = x;
        dispY = y;
        notifyChanged();
    }

    public static void setSize(int w, int h) {
        dispW = w;
        dispH = h;
        notifyChanged();
    }

    public static int getDisplayX() {
        return dispX;
    }

    public static int getDisplayY() {
        return dispY;
    }

    public static int getDisplayWidth() {
        Bitmap b = latest;
        return dispW > 0 ? dispW : (b != null ? b.getWidth() : 0);
    }

    public static int getDisplayHeight() {
        Bitmap b = latest;
        return dispH > 0 ? dispH : (b != null ? b.getHeight() : 0);
    }

    public static int getSourceWidth() {
        Bitmap b = latest;
        return b != null ? b.getWidth() : 0;
    }

    public static int getSourceHeight() {
        Bitmap b = latest;
        return b != null ? b.getHeight() : 0;
    }

    /** Encodes the latest frame. [imageType] containing "jpeg" gives JPEG, otherwise PNG. */
    public static byte[] snapshot(String imageType) throws MediaException {
        Bitmap b = latest;
        if (b == null) {
            throw new MediaException("no camera picture yet");
        }
        boolean jpeg = imageType != null && imageType.toLowerCase().contains("jpeg");
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        b.compress(jpeg ? Bitmap.CompressFormat.JPEG : Bitmap.CompressFormat.PNG, 90, out);
        return out.toByteArray();
    }

    /**
     * Draws the latest frame into the game screen. Call with the game's scale matrix still set.
     * When the game did not set a size (or asked for full screen), the frame fills the whole game display.
     */
    public static void draw(Canvas c, int fullW, int fullH) {
        Bitmap b = latest;
        // the picture is always shown while the camera runs; black until the first frame
        int w0 = dispW >= 16 ? dispW : fullW;
        int h0 = dispH >= 16 ? dispH : fullH;
        if (active && b == null) {
            c.drawRect(dispX, dispY, dispX + w0, dispY + h0, blackPaint);
            return;
        }
        if (b == null || !visible || !active) {
            String state = "frame=" + (b != null) + " visible=" + visible + " active=" + active;
            if (!state.equals(lastSkipState)) {
                lastSkipState = state;
                System.out.println("[IDE] camera not drawn: " + state);
            }
            return;
        }
        int x = dispX;
        int y = dispY;
        // a game that sets a tiny size (or none) still gets the whole screen
        int w = dispW >= 16 ? dispW : fullW;
        int h = dispH >= 16 ? dispH : fullH;
        if (!drawLogged) {
            drawLogged = true;
            System.out.println("[IDE] camera draw rect " + x + "," + y + " " + w + "x" + h
                    + " bitmap " + b.getWidth() + "x" + b.getHeight() + " game " + fullW + "x" + fullH);
        }
        c.drawBitmap(b, null, new RectF(x, y, x + w, y + h), paint);
    }

    private static int frameCount;
    private static int previewW;
    private static int previewH;

    /** Uses preview buffers that are handed back after each frame, the usual way to keep frames flowing. */
    private static void attachCallback() {
        camera.setPreviewCallbackWithBuffer(frameCallback);
        int bytes = previewW * previewH * 3 / 2;
        for (int i = 0; i < 3; i++) {
            camera.addCallbackBuffer(new byte[bytes]);
        }
    }
    private static long lastFrameMs;
    private static long lastRestartMs;
    private static final Camera.PreviewCallback frameCallback = new Camera.PreviewCallback() {
        public void onPreviewFrame(byte[] data, Camera c) {
            onFrame(data, c);
        }
    };

    /** The camera sometimes stops sending frames; restart its preview when that happens. */
    private static boolean reopening;

    /**
     * Keeps the picture going: when no frame has arrived for 2 seconds, the camera is closed and opened
     * again on a background thread. It keeps trying until frames arrive.
     */
    private static void restartIfStalled() {
        long now = System.currentTimeMillis();
        if (USE_CAMERAX || !wanted || reopening || now - lastFrameMs < 2000 || now - lastRestartMs < 2500) {
            return;
        }
        lastRestartMs = now;
        reopening = true;
        System.out.println("[IDE] camera has no frames, reopening the camera");
        new Thread(new Runnable() {
            public void run() {
                synchronized (CameraPreview.class) {
                    try {
                        closeCameraOnly();
                        openCamera();
                    } catch (Exception e) {
                        System.out.println("[IDE] camera reopen failed: " + e);
                    } finally {
                        reopening = false;
                    }
                }
            }
        }).start();
    }
    private static boolean redrawLoop;
    /** true while the picture is running, whichever camera API feeds it */
    private static volatile boolean active;
    /** the live camera comes from CameraX (Kotlin); the old Camera API path stays as a fallback */
    private static final boolean USE_CAMERAX = true;
    private static volatile boolean wanted;

    /** Redraws the window on every screen refresh while the camera runs, so the picture never sticks. */
    private static void startRedrawLoop() {
        final Activity a = activity;
        if (a == null || redrawLoop) {
            return;
        }
        redrawLoop = true;
        a.runOnUiThread(new Runnable() {
            public void run() {
                android.view.Choreographer.getInstance().postFrameCallback(new android.view.Choreographer.FrameCallback() {
                    public void doFrame(long frameTimeNanos) {
                        if (!redrawLoop || !active) {
                            redrawLoop = false;
                            return;
                        }
                        restartIfStalled();
                        if (a.getWindow() != null && a.getWindow().getDecorView() != null) {
                            a.getWindow().getDecorView().invalidate();
                        }
                        android.view.Choreographer.getInstance().postFrameCallback(this);
                    }
                });
            }
        });
    }
    private static boolean drawLogged;
    private static final Paint blackPaint = new Paint();
    static {
        blackPaint.setColor(0xFF000000);
    }
    private static String lastSkipState = "";

    private static void onFrame(byte[] data, Camera c) {
        // the camera sends null when it has no free buffer; skip that call
        if (data == null) {
            return;
        }
        frameCount++;
        lastFrameMs = System.currentTimeMillis();
        if (frameCount % 60 == 0) {
            System.out.println("[IDE] camera frames so far: " + frameCount);
        }
        if (frameCount == 1) {
            int sum = 0;
            int n = Math.min(data.length, 320 * 240);
            for (int i = 0; i < n; i += 97) {
                sum += data[i] & 0xFF;
            }
            System.out.println("[IDE] camera first frame received, " + data.length + " bytes, mean luma "
                    + (sum / Math.max(1, n / 97)));
        }
        try {
            int pw = previewW;
            int ph = previewH;
            YuvImage yuv = new YuvImage(data, ImageFormat.NV21, pw, ph, null);
            ByteArrayOutputStream jpg = new ByteArrayOutputStream();
            yuv.compressToJpeg(new Rect(0, 0, pw, ph), 80, jpg);
            byte[] bytes = jpg.toByteArray();
            Bitmap bmp = BitmapFactory.decodeByteArray(bytes, 0, bytes.length);
            if (bmp == null) {
                if (!frameErrorLogged) {
                    frameErrorLogged = true;
                    System.out.println("[IDE] camera frame could not be decoded");
                }
                return;
            }
            Matrix m = new Matrix();
            m.postRotate(orientation);
            latest = Bitmap.createBitmap(bmp, 0, 0, bmp.getWidth(), bmp.getHeight(), m, true);
            notifyChanged();
        } catch (Exception e) {
            if (!frameErrorLogged) {
                frameErrorLogged = true;
                System.out.println("[IDE] camera frame failed: " + e);
            }
        } finally {
            c.addCallbackBuffer(data);
        }
    }

    private static boolean frameErrorLogged;

    /** Called by CameraXFeed with each camera frame, already upright. */
    public static void setFrame(Bitmap b) {
        latest = b;
        frameCount++;
        lastFrameMs = System.currentTimeMillis();
        if (frameCount == 1) {
            System.out.println("[IDE] camera first frame received " + b.getWidth() + "x" + b.getHeight());
        }
        notifyChanged();
    }

    private static void notifyChanged() {
        Runnable r = invalidator;
        if (r != null) {
            r.run();
        }
        // also redraw from the window root, so a newer or older game canvas still shows live frames
        final Activity a = activity;
        if (a != null) {
            a.runOnUiThread(new Runnable() {
                public void run() {
                    if (a.getWindow() != null && a.getWindow().getDecorView() != null) {
                        a.getWindow().getDecorView().invalidate();
                    }
                }
            });
        }
    }

    private static int findBackCamera() {
        int n = Camera.getNumberOfCameras();
        for (int i = 0; i < n; i++) {
            Camera.CameraInfo info = new Camera.CameraInfo();
            Camera.getCameraInfo(i, info);
            if (info.facing == Camera.CameraInfo.CAMERA_FACING_BACK) {
                return i;
            }
        }
        return n > 0 ? 0 : -1;
    }

    private static Camera.Size closest(java.util.List<Camera.Size> sizes, int w, int h) {
        if (sizes == null || sizes.isEmpty()) {
            return null;
        }
        Camera.Size best = sizes.get(0);
        for (Camera.Size s : sizes) {
            if (Math.abs(s.width - w) + Math.abs(s.height - h)
                    < Math.abs(best.width - w) + Math.abs(best.height - h)) {
                best = s;
            }
        }
        return best;
    }
}
