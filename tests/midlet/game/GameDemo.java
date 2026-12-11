import javax.microedition.midlet.MIDlet;
import javax.microedition.midlet.MIDletStateChangeException;
import javax.microedition.lcdui.Display;
import javax.microedition.lcdui.Graphics;
import javax.microedition.lcdui.game.GameCanvas;

public class GameDemo extends MIDlet {
    static Scene scene;

    public static class Scene extends GameCanvas {
        Scene() { super(false); }
        void draw() {
            Graphics g = getGraphics();
            g.setColor(0x00FF00);
            g.fillRect(10, 20, 4, 4);
            flushGraphics();
        }
        protected void paint(Graphics g) { }
    }

    protected void startApp() throws MIDletStateChangeException {
        scene = new Scene();
        Display.getDisplay(this).setCurrent(scene);
    }
    protected void pauseApp() {}
    protected void destroyApp(boolean unconditional) {}

    public static void draw() { scene.draw(); }
    public static int keys() { return scene.getKeyStates(); }
}
