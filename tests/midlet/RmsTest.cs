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
        Rms.ListPersisted = () => new List<string>(saved.Keys).FindAll(k => saved[k] != null).ToArray();

        using (var fs = File.OpenRead("rms/rms.jar"))
        {
            var table = JarClassLoader.Load(fs);
            var vm = Javax.StartMidlet(table, "RmsDemo");
            string r = (string)vm.InvokeStatic("RmsDemo", "result", "()Ljava/lang/String;");
            Console.WriteLine(r);
            C(r == "n=2 id=1,2 first=123 second=z next=3 deleted=0", "RecordStore operations from interpreted MIDlet");
            C(saved.ContainsKey("test"), "store persisted through the Save delegate");
        }

        // Simulate switching/restarting JARs: clear in-memory cache and verify persisted stores load on createIfNecessary=false
        var rs = Rms.Open("persisted", true);
        rs.AddRecord(new byte[] { 42, 99 }, 0, 2);
        rs.CloseRecordStore();
        Rms.Reset();
        var listed = Rms.List();
        C(Array.IndexOf(listed, "persisted") >= 0, "Rms.List includes persisted store after Reset");
        var reopened = Rms.Open("persisted", false);
        C(reopened.GetNumRecords() == 1 && reopened.GetRecord(1)[0] == 42, "Rms.Open(name, false) loads persisted records after Reset");
        Rms.Delete("persisted");
        C(saved["persisted"] == null, "Rms.Delete clears persisted store");
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
    }
}
