package interp;

import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.game.GameCanvas;

import interp.Model.*;

/**
 * Host-side Canvas that forwards paint and key events into an interpreted subclass.
 * Extends GameCanvas so both Canvas and GameCanvas subclasses can use it.
 * Created by Interp when an interpreted class's constructor chain reaches Canvas.<init> or GameCanvas.<init>.
 * Exceptions from interpreted code are printed (so they reach the game log) and rethrown.
 */
final class CanvasHost extends GameCanvas {

    private final Interp ip;
    final JObject o;

    CanvasHost(Interp ip, JObject o) {
        super(false);
        this.ip = ip;
        this.o = o;
    }

    private Object call(String name, String desc, Object... args) {
        try {
            return ip.invokeVirtual(182, o, o.cls.name, name, desc, args);
        } catch (RuntimeException e) {
            System.err.println("[IDE] " + o.cls.name + "." + name + " failed: " + e);
            e.printStackTrace(System.err);
            throw e;
        }
    }

    @Override
    public void paint(Graphics g) {
        call("paint", "(Ljavax/microedition/lcdui/Graphics;)V", g);
    }

    @Override
    protected void keyPressed(int keyCode) {
        // only forward when the interpreted class overrides it; otherwise keep the no-op default
        if (ip.findMethod(o.cls, "keyPressed", "(I)V") != null)
            call("keyPressed", "(I)V", Integer.valueOf(keyCode));
    }

    @Override
    protected void keyReleased(int keyCode) {
        if (ip.findMethod(o.cls, "keyReleased", "(I)V") != null)
            call("keyReleased", "(I)V", Integer.valueOf(keyCode));
    }

    // Touch input: the host Canvas receives pointer events from the emulator, so pass them on
    // to the interpreted subclass (same "only if overridden" rule as the key events).

    @Override
    protected void pointerPressed(int x, int y) {
        if (ip.findMethod(o.cls, "pointerPressed", "(II)V") != null)
            call("pointerPressed", "(II)V", Integer.valueOf(x), Integer.valueOf(y));
    }

    @Override
    protected void pointerDragged(int x, int y) {
        if (ip.findMethod(o.cls, "pointerDragged", "(II)V") != null)
            call("pointerDragged", "(II)V", Integer.valueOf(x), Integer.valueOf(y));
    }

    @Override
    protected void pointerReleased(int x, int y) {
        if (ip.findMethod(o.cls, "pointerReleased", "(II)V") != null)
            call("pointerReleased", "(II)V", Integer.valueOf(x), Integer.valueOf(y));
    }
}
