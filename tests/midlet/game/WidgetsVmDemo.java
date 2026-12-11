import javax.microedition.midlet.MIDlet;
import javax.microedition.midlet.MIDletStateChangeException;
import javax.microedition.lcdui.Alert;
import javax.microedition.lcdui.AlertType;
import javax.microedition.lcdui.Command;
import javax.microedition.lcdui.CommandListener;
import javax.microedition.lcdui.Display;
import javax.microedition.lcdui.Displayable;
import javax.microedition.lcdui.Form;
import javax.microedition.lcdui.List;
import javax.microedition.lcdui.StringItem;
import javax.microedition.lcdui.TextBox;

public class WidgetsVmDemo extends MIDlet implements CommandListener {
    static String summary;
    static Display disp;
    static Form form;
    static List list;
    static TextBox tb;
    static Alert alert;
    static Command okCmd;
    static Command nextCmd;
    static Command backCmd;
    static String lastAction;

    protected void startApp() throws MIDletStateChangeException {
        disp = Display.getDisplay(this);

        form = new Form("Main Form");
        form.append("Intro");
        StringItem si = new StringItem("Status", "Ready");
        form.append(si);
        okCmd = new Command("OK", Command.OK, 1);
        nextCmd = new Command("Next", Command.SCREEN, 2);
        form.addCommand(okCmd);
        form.addCommand(nextCmd);
        form.setCommandListener(this);
        disp.setCurrent(form);

        list = new List("Choices", List.EXCLUSIVE, new String[] { "One", "Two", "Three" }, null);
        list.setSelectedIndex(1, true);
        list.setCommandListener(this);

        tb = new TextBox("Code", "12", 4, TextBox.NUMERIC);
        tb.insert("3", 2);
        backCmd = new Command("Back", Command.BACK, 1);
        tb.addCommand(backCmd);
        tb.setCommandListener(this);

        alert = new Alert("Notice", "Saved", null, AlertType.INFO);
        alert.setTimeout(500);

        summary = "form=" + form.size() + ":" + si.getText()
                + ",cmd=" + okCmd.getLabel() + ":" + okCmd.getCommandType()
                + ",list=" + list.size() + ":" + list.getSelectedIndex()
                + ",tb=" + tb.getString()
                + ",alert=" + alert.getString() + ":" + alert.getTimeout();
    }

    public static void triggerNext() {
        if (lastAction == null) lastAction = "";
        lastAction = lastAction + "next->";
        disp.setCurrent(list);
    }

    public static void triggerListSelect() {
        list.setSelectedIndex(2, true);
        lastAction = lastAction + "list" + list.getSelectedIndex() + "->";
        disp.setCurrent(tb);
    }

    public static void triggerSubmitCode() {
        tb.insert("4", 3);
        lastAction = lastAction + "tb" + tb.getString() + "->";
        disp.setCurrent(alert, form);
    }

    public void commandAction(Command c, Displayable d) {
        if (lastAction == null) lastAction = "";
        if (c == okCmd) {
            lastAction = lastAction + "ok";
        } else if (c == nextCmd) {
            triggerNext();
        } else if (c == backCmd) {
            lastAction = lastAction + "back";
            disp.setCurrent(list);
        }
    }

    public static String getSummary() { return summary; }
    public static String getLastAction() { return lastAction; }

    protected void pauseApp() {}
    protected void destroyApp(boolean unconditional) {}
}
