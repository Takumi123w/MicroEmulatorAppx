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

            d.Render();
            C(d.Current is Alert && d.Frame.Length == Displayable.ScreenWidth * Displayable.ScreenHeight, "alert screen is active and renders frame");

            d.Tick(600);
            d.Render();
            C(d.Current is Form, "alert times out back to target Form via VM setCurrent(Alert, Displayable)");
        }
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        if (fails != 0) Environment.Exit(1);
    }
}
