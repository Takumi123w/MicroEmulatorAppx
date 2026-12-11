using System;
using System.IO;
using MicroEmu.Interp;
class CT {
    static int fails;
    static void C(bool ok, string n){ Console.WriteLine((ok?"PASS ":"FAIL ")+n); if(!ok) fails++; }
    static void Main(){
        using (var fs = File.OpenRead("hello.jar")) {
            var table = JarClassLoader.Load(fs);
            var h = table.Get("Hello");
            C(h != null, "class Hello loaded");
            C(h.SuperName == "Base", "super is Base");
            C(h.Super != null && h.Super.Name == "Base", "super resolved to Base");
            C(h.Interfaces.Count == 1 && h.Interfaces[0] == "java/lang/Runnable", "interface Runnable");
            C(h.Statics.ContainsKey("counter") && (int)h.Statics["counter"] == 0, "non-final static starts at default (set by clinit)");
            C(h.Statics.ContainsKey("GREETING") && (string)h.Statics["GREETING"] == "h\u00e9llo \u0000 world", "string constant with modified UTF-8");
            C(h.Statics.ContainsKey("big") && (long)h.Statics["big"] == 0L, "long static default");
            var add = h.Methods.Find(m => m.Name == "add");
            C(add != null && add.IsStatic, "static add found");
            C(add.Desc == "(IJ[Ljava/lang/String;)I" && add.Params.Length == 3, "desc parsed");
            C(add.Params[1] == "J" && add.Params[2] == "[Ljava/lang/String;", "param descs");
            C(add.Ret == "I", "return type");
            var run = h.Methods.Find(m => m.Name == "run");
            C(run != null && run.Code != null && run.Code.Length > 0, "run has bytecode");
            C(table.Get("Base") != null, "Base loaded");
        }
        Console.WriteLine(fails==0 ? "ALL PASS" : fails+" FAILED");
    }
}
