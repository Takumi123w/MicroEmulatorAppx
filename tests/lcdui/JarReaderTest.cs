using System;
using System.IO;
using MicroEmu.Jar;
class J {
    static int fails;
    static void C(bool ok, string n){ Console.WriteLine((ok?"PASS ":"FAIL ")+n); if(!ok) fails++; }
    static void Main(){
        using (var fs = File.OpenRead("sample.jar")) {
            var info = JarReader.Read(fs);
            C(info.Name == "Sample Game", "MIDlet-Name read");
            C(info.Vendor == "Test Vendor", "vendor read");
            C(info.Version == "1.2.0", "version read");
            C(info.Midlets.Count == 2, "two MIDlet entries");
            C(info.Midlets[0].Name == "Main Game" && info.Midlets[0].ClassName == "com.test.Main", "MIDlet-1 name and class");
            C(info.Midlets[1].Icon == "" , "empty icon field");
            C(info.Entries.Count == 2, "two zip entries");
            Console.WriteLine(info.Describe("sample.jar"));
        }
        var m = JarReader.ParseManifest("A: one\r\n two\r\nB:  spaced\n");
        C(m["A"] == "onetwo", "continuation joins lines");
        C(m["B"] == "spaced", "value trims leading spaces");
        Console.WriteLine(fails==0 ? "ALL PASS" : fails+" FAILED");
    }
}
