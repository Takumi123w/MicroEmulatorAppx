package org.microemu.android.media;

import javax.microedition.media.Control;
import javax.microedition.media.MediaException;
import javax.microedition.media.Player;
import javax.microedition.media.control.VideoControl;

import org.microemu.media.BasicPlayer;

/** Player for "capture://video" and "capture://image". Its VideoControl shows the camera preview. */
public class CameraPlayer extends BasicPlayer {
    private final VideoControl videoControl = new CameraVideoControl();

    public void start() throws MediaException {
        CameraPreview.start();
        setState(Player.STARTED);
    }

    public void stop() throws MediaException {
        setState(Player.PREFETCHED);
    }

    public void close() {
        CameraPreview.release();
        setState(Player.CLOSED);
    }

    public void deallocate() {
        // keep the camera running so the live video does not freeze; only close() releases it
        setState(Player.UNREALIZED);
    }

    public String getContentType() {
        return "video/x-capture";
    }

    public Control getControl(String controlType) {
        if (controlType != null && controlType.indexOf("VideoControl") >= 0) {
            return videoControl;
        }
        return null;
    }

    public Control[] getControls() {
        return new Control[] { videoControl };
    }
}
