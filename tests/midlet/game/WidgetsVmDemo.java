import javax.microedition.midlet.MIDlet;
import javax.microedition.midlet.MIDletStateChangeException;
import javax.microedition.lcdui.Alert;
import javax.microedition.lcdui.AlertType;
import javax.microedition.lcdui.Command;
import javax.microedition.lcdui.Display;
import javax.microedition.lcdui.Form;
import javax.microedition.lcdui.List;
import javax.microedition.lcdui.StringItem;
import javax.microedition.lcdui.TextBox;

public class WidgetsVmDemo extends MIDlet {
    static String summary;
    static Display disp;
    static Form form;
    static List list;
    static TextBox tb;
    static Alert alert;
    static Command okCmd;

    protected void startApp() throws MIDletStateChangeException {
        disp = Display.getDisplay(this);

        form = new Form("Main Form");
        form.append("Intro");
        StringItem si = new StringItem("Status", "Ready");
        form.append(si);
        okCmd = new Command("OK", Command.OK, 1);
        form.addCommand(okCmd);
        disp.setCurrent(form);

        list = new List("Choices", List.EXCLUSIVE, new String[] { "One", "Two", "Three" }, null);
        list.setSelectedIndex(1, true);
        disp.setCurrent(list);

        tb = new TextBox("Code", "12", 4, TextBox.NUMERIC);
        tb.insert("3", 2);
        disp.setCurrent(tb);

        alert = new Alert("Notice", "Saved", null, AlertType.INFO);
        alert.setTimeout(500);
        disp.setCurrent(alert, form);

        summary = "form=" + form.size() + ":" + si.getText()
                + ",cmd=" + okCmd.getLabel() + ":" + okCmd.getCommandType()
                + ",list=" + list.size() + ":" + list.getSelectedIndex()
                + ",tb=" + tb.getString()
                + ",alert=" + alert.getString() + ":" + alert.getTimeout();
    }

    public static String getSummary() { return summary; }

    protected void pauseApp() {}
    protected void destroyApp(boolean unconditional) {}
}
