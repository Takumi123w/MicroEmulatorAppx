using System;
using System.IO;
using MicroEmu.Interp;
using MicroEmu.Lcdui;

class IBT
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }

    static void Main()
    {
        using (var fs = File.OpenRead("game/items.jar"))
        {
            var table = JarClassLoader.Load(fs);
            var vm = Javax.StartMidlet(table, "ItemsDemo");
            string log = (string)vm.GetStatic("ItemsDemo", "log");
            const string expected = "gauge=7/10/true;choice=3/1/c;text=Qabc/4/4;appear=2;layout=3;form=5";
            C(log == expected, "items bridge: " + log);

            var form = Javax.LcduiDisplay.Current as Form;
            C(form != null && form.Title == "Items", "Form with items is the current displayable");
        }
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        if (fails != 0) Environment.Exit(1);
    }
}
