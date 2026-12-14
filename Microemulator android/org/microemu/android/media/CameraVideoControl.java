package org.microemu.android.media;

import javax.microedition.media.MediaException;
import javax.microedition.media.control.VideoControl;

/** VideoControl for the camera: sets where the preview is drawn and returns snapshots. */
public class CameraVideoControl implements VideoControl {

    public Object initDisplayMode(int mode, Object container) {
        // the preview is drawn into the game screen, so the game's canvas is the display
        return null;
    }

    public void setDisplayLocation(int x, int y) {
        CameraPreview.setLocation(x, y);
    }

    public int getDisplayX() {
        return CameraPreview.getDisplayX();
    }

    public int getDisplayY() {
        return CameraPreview.getDisplayY();
    }

    public void setVisible(boolean visible) {
        CameraPreview.setVisible(visible);
    }

    public void setDisplaySize(int width, int height) throws MediaException {
        if (width < 0 || height < 0) {
            throw new IllegalArgumentException("negative size");
        }
        CameraPreview.setSize(width, height);
    }

    public void setDisplayFullScreen(boolean fullScreen) throws MediaException {
        // the game screen is the display; full screen just fills the whole area
        if (fullScreen) {
            CameraPreview.setLocation(0, 0);
            CameraPreview.setSize(0, 0);
        }
    }

    public int getSourceWidth() {
        return CameraPreview.getSourceWidth();
    }

    public int getSourceHeight() {
        return CameraPreview.getSourceHeight();
    }

    public int getDisplayWidth() {
        return CameraPreview.getDisplayWidth();
    }

    public int getDisplayHeight() {
        return CameraPreview.getDisplayHeight();
    }

    public byte[] getSnapshot(String imageType) throws MediaException {
        return CameraPreview.snapshot(imageType);
    }
}
