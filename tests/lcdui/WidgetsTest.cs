using System;
using MicroEmu.Lcdui;
class WT
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static bool Throws<E>(Action a) where E : Exception
    {
        try { a(); return false; } catch (E) { return true; } catch (Exception) { return false; }
    }

    static void Main()
    {
        // Form: append, insert, delete, set, get
        var f = new Form("form");
        int i0 = f.Append("hello");
        int i1 = f.Append(new StringItem("Label", "world"));
        C(i0 == 0 && i1 == 1 && f.Size() == 2, "form append returns indexes");
        f.Insert(0, new StringItem("First", "x"));
        C(f.Size() == 3 && f.Get(0).GetLabel() == "First", "form insert at front");
        f.Delete(0);
        C(f.Size() == 2 && f.Get(1).GetLabel() == "Label", "form delete");
        f.Set(0, new StringItem("New", "y"));
        C(f.Get(0).GetLabel() == "New", "form set replaces item");
        C(Throws<ArgumentOutOfRangeException>(() => f.Get(5)), "form get out of range throws");
        var shared = new StringItem("S", "z");
        f.Append(shared);
        C(Throws<ArgumentException>(() => f.Append(shared)), "item cannot be in two forms or twice");
        f.DeleteAll();
        C(f.Size() == 0, "form deleteAll");

        // List: exclusive, multiple, focus navigation through the display
        var list = new List("list", List.EXCLUSIVE, new[] { "a", "b", "c" }, null);
        list.SetSelectedIndex(1, true);
        list.SetSelectedIndex(2, true);
        C(!list.IsSelected(1) && list.IsSelected(2) && list.GetSelectedIndex() == 2, "exclusive keeps one selection");

        var multi = new List("multi", List.MULTIPLE, new[] { "a", "b", "c" }, null);
        multi.SetSelectedIndex(0, true);
        multi.SetSelectedIndex(2, true);
        var flags = new bool[3];
        C(multi.GetSelectedFlags(flags) == 2 && flags[0] && !flags[1] && flags[2], "multiple flags");
        C(Throws<InvalidOperationException>(() => multi.GetSelectedIndex()), "multiple list has no single index");

        var d = new Display();
        var nav = new List("nav", List.EXCLUSIVE, new[] { "a", "b", "c" }, null);
        d.SetCurrent(nav);
        d.KeyPressed(GameAction.ToKeyCode(GameAction.DOWN));
        d.KeyPressed(GameAction.ToKeyCode(GameAction.FIRE));
        C(nav.GetSelectedIndex() == 1, "DOWN then FIRE selects the second item");

        // TextBox: constraints, size limit, key entry
        var tb = new TextBox("tb", "12", 4, TextBox.NUMERIC);
        tb.Insert("3", 2);
        C(tb.GetString() == "123", "textbox insert");
        C(Throws<ArgumentException>(() => tb.SetString("ab")), "numeric rejects letters");
        C(Throws<ArgumentException>(() => tb.Insert("45", 3)), "insert past max size throws");
        d.SetCurrent(tb);
        d.KeyPressed(GameAction.KEY_NUM4);
        d.KeyPressed(GameAction.KEY_NUM5);
        C(tb.GetString() == "1234", "keypad digit typed, then size limit stops input");
        tb.SetMaxSize(2);
        C(tb.GetString() == "12" && tb.GetMaxSize() == 2, "shrinking max size truncates");

        // Ticker and rendering of each screen
        var form = new Form("ticker");
        form.Ticker = new Ticker("scrolling text");
        form.Append("body");
        d.SetCurrent(form);
        d.Tick(500);
        d.Render();
        C(d.Frame[0] != 0 && d.Frame.Length == Displayable.ScreenWidth * Displayable.ScreenHeight, "form with ticker renders");
        d.SetCurrent(list);
        d.Render();
        d.SetCurrent(tb);
        d.Render();
        C(true, "list and textbox render without throwing");

        // Alert timeout moves to the next screen; FOREVER waits for FIRE
        var next = new Form("next");
        var alert = new Alert("alert");
        alert.SetString("hi");
        alert.SetTimeout(500);
        d.SetCurrent(alert, next);
        d.Tick(400);
        C(d.Current == alert, "alert stays before its timeout");
        d.Tick(200);
        C(d.Current == next, "alert times out to the next screen");

        var forever = new Alert("wait");
        forever.SetTimeout(Alert.FOREVER);
        d.SetCurrent(forever, next);
        d.Tick(100000);
        C(d.Current == forever, "FOREVER alert does not time out");
        d.KeyPressed(GameAction.ToKeyCode(GameAction.FIRE));
        C(d.Current == next, "FIRE dismisses a FOREVER alert");
        alert.SetType(AlertType.ERROR);
        C(alert.GetType() == AlertType.ERROR, "alert type is an AlertType object");
        C(Throws<ArgumentException>(() => alert.SetTimeout(0)), "zero timeout throws");

        // Touch support on non-Canvas screens (Form, TextField, ChoiceGroup, List, TextBox, Alert, soft keys)
        object requestedInput = null;
        int dismissedCount = 0;
        d.TextInputRequested += t => requestedInput = t;
        d.TextInputDismissed += () => dismissedCount++;

        var touchForm = new Form("Settings");
        var tfQuality = new TextField("Quality", "90", 3, TextField.NUMERIC);
        var cgFormat = new ChoiceGroup("Format", ChoiceGroup.EXCLUSIVE, new[] { "JPG", "PNG", "GIF" }, null);
        cgFormat.SetSelectedIndex(0, true);
        touchForm.Append(tfQuality);
        touchForm.Append(cgFormat);
        Command cmdSave = new Command("Save", Command.OK, 1);
        Command cmdBack = new Command("Back", Command.BACK, 2);
        Command lastCmd = null;
        touchForm.AddCommand(cmdSave);
        touchForm.AddCommand(cmdBack);
        touchForm.SetCommandListener(new CmdSink(c => lastCmd = c));
        d.SetCurrent(touchForm);
        d.Render();

        int titleH = Font.GetFont(Font.FACE_SYSTEM, Font.STYLE_BOLD, Font.SIZE_MEDIUM).Height + 6;
        int labelH = Font.GetFont(Font.FACE_SYSTEM, Font.STYLE_BOLD, Font.SIZE_SMALL).Height;
        int tfBodyH = Font.DefaultFont.Height + 6 + 2;
        int tfTotalH = labelH + tfBodyH + 4;

        // Tap the TextField (just below title bar + label)
        int tfTapY = titleH + labelH + 4;
        d.PointerPressed(20, tfTapY);
        d.PointerReleased(20, tfTapY);
        C(requestedInput == tfQuality, "tapping TextField requests keyboard");

        // Tap the second ChoiceGroup option ("PNG")
        int cgTop = titleH + tfTotalH + labelH;
        int rowH = Font.DefaultFont.Height + 4;
        int pngTapY = cgTop + rowH + rowH / 2;
        int prevDismiss = dismissedCount;
        d.PointerPressed(20, pngTapY);
        d.PointerReleased(20, pngTapY);
        C(cgFormat.GetSelectedIndex() == 1, "tapping ChoiceGroup row selects it");
        C(dismissedCount > prevDismiss, "tapping non-text item dismisses keyboard");

        // Tap soft keys (Save on left, Back on right)
        int softY = Displayable.ScreenHeight - Displayable.SoftKeyBarPx / 2;
        d.PointerPressed(10, softY);
        d.PointerReleased(10, softY);
        C(lastCmd == cmdSave, "tapping left soft key fires first command");
        d.PointerPressed(Displayable.ScreenWidth - 10, softY);
        d.PointerReleased(Displayable.ScreenWidth - 10, softY);
        C(lastCmd == cmdBack, "tapping right soft key fires second command");

        // Tap List row
        var touchList = new List("Menu", List.IMPLICIT, new[] { "One", "Two", "Three" }, null);
        Command listCmd = null;
        touchList.SetCommandListener(new CmdSink(c => listCmd = c));
        d.SetCurrent(touchList);
        d.Render();
        int listRow2Y = titleH + rowH + rowH / 2;
        d.PointerPressed(20, listRow2Y);
        d.PointerReleased(20, listRow2Y);
        C(touchList.GetSelectedIndex() == 1 && listCmd == List.SELECT_COMMAND, "tapping IMPLICIT List row selects and fires SELECT_COMMAND");

        // Tap FOREVER Alert dismisses it
        var tapAlert = new Alert("Notice");
        tapAlert.SetTimeout(Alert.FOREVER);
        d.SetCurrent(tapAlert, next);
        d.PointerPressed(30, titleH + 10);
        d.PointerReleased(30, titleH + 10);
        C(d.Current == next, "tapping FOREVER alert dismisses it");

        // Tap TextBox requests keyboard
        requestedInput = null;
        var touchTb = new TextBox("Edit", "abc", 10, TextBox.ANY);
        d.SetCurrent(touchTb);
        d.PointerPressed(20, titleH + 10);
        d.PointerReleased(20, titleH + 10);
        C(requestedInput == touchTb, "tapping TextBox requests keyboard");

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        if (fails != 0) Environment.Exit(1);
    }

    private sealed class CmdSink : ICommandListener
    {
        private readonly Action<Command> _cb;
        public CmdSink(Action<Command> cb) { _cb = cb; }
        public void CommandAction(Command c, Displayable d) { _cb(c); }
    }
}
