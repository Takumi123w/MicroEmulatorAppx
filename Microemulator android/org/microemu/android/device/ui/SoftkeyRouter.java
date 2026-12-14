package org.microemu.android.device.ui;

import java.util.List;

import javax.microedition.lcdui.Command;

import org.microemu.DisplayAccess;
import org.microemu.MIDletAccess;
import org.microemu.MIDletBridge;

/** Maps the phone's softkeys, Back and Menu onto the current screen's MIDP commands. */
public final class SoftkeyRouter {

    private SoftkeyRouter() {
    }

    public static DisplayAccess displayAccess() {
        MIDletAccess ma = MIDletBridge.getMIDletAccess();
        return (ma != null) ? ma.getDisplayAccess() : null;
    }

    public static AndroidDisplayableUI currentUi() {
        DisplayAccess da = displayAccess();
        if (da == null) {
            return null;
        }
        return (AndroidDisplayableUI) da.getDisplayableUI(da.getCurrent());
    }

    public static boolean isBackType(int type) {
        return type == Command.BACK || type == Command.CANCEL || type == Command.EXIT;
    }

    /** The back, cancel or exit command of the screen, or null. */
    public static AndroidCommandUI backCommand(AndroidDisplayableUI ui) {
        if (ui == null) {
            return null;
        }
        for (AndroidCommandUI c : ui.getCommandsUI()) {
            if (isBackType(c.getCommand().getCommandType())) {
                return c;
            }
        }
        return null;
    }

    /** Left (accept) softkey: the first command that is not a back-type command. */
    public static AndroidCommandUI leftCommand(AndroidDisplayableUI ui) {
        if (ui == null) {
            return null;
        }
        for (AndroidCommandUI c : ui.getCommandsUI()) {
            if (!isBackType(c.getCommand().getCommandType())) {
                return c;
            }
        }
        return null;
    }

    /** Right (cancel) softkey: the back-type command, or the last command that is not the left one. */
    public static AndroidCommandUI rightCommand(AndroidDisplayableUI ui) {
        AndroidCommandUI back = backCommand(ui);
        if (back != null || ui == null) {
            return back;
        }
        AndroidCommandUI left = leftCommand(ui);
        List<AndroidCommandUI> cmds = ui.getCommandsUI();
        for (int i = cmds.size() - 1; i >= 0; i--) {
            if (cmds.get(i) != left) {
                return cmds.get(i);
            }
        }
        return null;
    }

    public static void fire(AndroidCommandUI cmd) {
        DisplayAccess da = displayAccess();
        if (cmd != null && da != null) {
            da.commandAction(cmd.getCommand(), da.getCurrent());
        }
    }

    public static void fireIndex(int index) {
        AndroidDisplayableUI ui = currentUi();
        if (ui == null) {
            return;
        }
        List<AndroidCommandUI> cmds = ui.getCommandsUI();
        if (index >= 0 && index < cmds.size()) {
            fire(cmds.get(index));
        }
    }
}
