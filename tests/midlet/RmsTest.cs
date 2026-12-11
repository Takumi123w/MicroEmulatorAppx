using System;
using System.Collections.Generic;
using System.IO;
using MicroEmu.Interp;
class RT
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static void Main()
    {
        var saved = new Dictionary<string, byte[]>();
        Rms.Load = n => saved.ContainsKey(n) ? saved[n] : null;
        Rms.Save = (n, d) => saved[n] = d;

        using (var fs = File.OpenRead("rms/rms.jar"))
        {
            var table = JarClassLoader.Load(fs);
            var vm = Javax.StartMidlet(table, "RmsDemo");
            string r = (string)vm.InvokeStatic("RmsDemo", "result", "()Ljava/lang/String;");
            Console.WriteLine(r);
            C(r == "n=2 id=1,2 first=123 second=z next=3 deleted=0", "RecordStore operations from interpreted MIDlet");
            C(saved.ContainsKey("test"), "store persisted through the Save delegate");
        }
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
    }
}
