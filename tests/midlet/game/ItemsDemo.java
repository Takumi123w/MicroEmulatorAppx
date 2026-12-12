import javax.microedition.midlet.MIDlet;
import javax.microedition.midlet.MIDletStateChangeException;
import javax.microedition.lcdui.ChoiceGroup;
import javax.microedition.lcdui.Choice;
import javax.microedition.lcdui.Display;
import javax.microedition.lcdui.Form;
import javax.microedition.lcdui.Gauge;
import javax.microedition.lcdui.Item;
import javax.microedition.lcdui.Spacer;
import javax.microedition.lcdui.StringItem;
import javax.microedition.lcdui.TextField;

public class ItemsDemo extends MIDlet {
    static String log;

    protected void startApp() throws MIDletStateChangeException {
        Form f = new Form("Items");
        Gauge g = new Gauge("Vol", true, 10, 3);
        f.append(g);
        g.setValue(7);

        ChoiceGroup cg = new ChoiceGroup("Pick", Choice.EXCLUSIVE);
        cg.append("a", null);
        cg.append("b", null);
        cg.append("c", null);
        cg.setSelectedIndex(1, true);
        f.append(cg);

        TextField tf = new TextField("Name", "abc", 4, TextField.ANY);
        f.append(tf);
        tf.insert("Q", 0);

        f.append(new Spacer(10, 5));
        StringItem si = new StringItem("S", "hi", StringItem.BUTTON);
        si.setLayout(Item.LAYOUT_CENTER);
        f.append(si);

        log = "gauge=" + g.getValue() + "/" + g.getMaxValue() + "/" + g.isInteractive()
            + ";choice=" + cg.size() + "/" + cg.getSelectedIndex() + "/" + cg.getString(2)
            + ";text=" + tf.getString() + "/" + tf.size() + "/" + tf.getMaxSize()
            + ";appear=" + si.getAppearanceMode()
            + ";layout=" + si.getLayout()
            + ";form=" + f.size();

        Display.getDisplay(this).setCurrent(f);
    }

    protected void pauseApp() {}

    protected void destroyApp(boolean unconditional) {}
}
