import javax.microedition.midlet.MIDlet;
import javax.microedition.midlet.MIDletStateChangeException;
import javax.microedition.lcdui.Display;

public class Demo extends MIDlet {
    protected void startApp() throws MIDletStateChangeException {
        Display.getDisplay(this).setCurrent(new Scene());
    }
    protected void pauseApp() {}
    protected void destroyApp(boolean unconditional) {}
}
