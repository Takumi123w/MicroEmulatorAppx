using System;
using System.IO;
using MicroEmu.Interp;
using MicroEmu.Lcdui;

class WVMT
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }

    static void Main()
    {
        using (var fs = File.OpenRead("game/widgets.jar"))
        {
            var table = JarClassLoader.Load(fs);
            var d = Javax.LcduiDisplay;
            var vm = Javax.StartMidlet(table, "WidgetsVmDemo");

            string summary = (string)vm.InvokeStatic("WidgetsVmDemo", "getSummary", "()Ljava/lang/String;");
            C(summary == "form=2:Ready,cmd=OK:4,list=3:1,tb=123,alert=Saved:500", "interpreted MIDlet builds and configures Form, Command, List, TextBox, and Alert");

            var form = d.Current as Form;
            C(form != null && form.Title == "Main Form", "Form is active after startApp");

            d.Render();
            int[] formFrame = (int[])d.Frame.Clone();
            C(formFrame.Length == Displayable.ScreenWidth * Displayable.ScreenHeight, "Form frame is rendered");

            // Select second command ("Next") on Form via host CommandListener callback into interpreted code.
            form.CommandListener.CommandAction(form.Commands[1], form);
            var list = d.Current as List;
            C(list != null && list.Title == "Choices", "commandAction transitions from Form to List");

            // Advance list selection to index 2 and transition to TextBox.
            vm.InvokeStatic("WidgetsVmDemo", "triggerListSelect", "()V");
            var tb = d.Current as TextBox;
            C(tb != null && tb.Title == "Code", "List selection updates and transitions to TextBox");

            // Append digit in TextBox and submit into timed Alert -> Form.
            vm.InvokeStatic("WidgetsVmDemo", "triggerSubmitCode", "()V");
            string action = (string)vm.InvokeStatic("WidgetsVmDemo", "getLastAction", "()Ljava/lang/String;");
            C(action == "next->list2->tb1234->", "interpreted state and text mutations persist across widget transitions");

            d.Render();
            C(d.Current is Alert, "Alert is active after setCurrent(Alert, Form)");
            int[] alertFrame = (int[])d.Frame.Clone();

            d.Tick(600);
            d.Render();
            C(Object.ReferenceEquals(d.Current, form), "Alert times out back to exact Form instance");

            // Verify frame pixel output actually changed between Form and Alert screens.
            bool differs = false;
            for (int i = 0; i < formFrame.Length; i++)
            {
                if (formFrame[i] != alertFrame[i]) { differs = true; break; }
            }
            C(differs, "rendered pixels reflect screen transition");
        }
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        if (fails != 0) Environment.Exit(1);
    }
}
