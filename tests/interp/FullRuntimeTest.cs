// Milestone test for running the complete MicroEmulator Java runtime inside the C# VM.
// The full javax.microedition/org.microemu classes are interpreted from the jar; only genuine
// library classes (java.lang/java.util) use host stand-ins.
using System;
using System.IO;
using MicroEmu.Interp;

class FullRuntimeTest {
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }

    static void Main() {
        string jar = "../../microemu_next/microemulator/microemu-cldc/target/microemu-cldc-3.0.0-SNAPSHOT.jar";
        if (!File.Exists(jar)) { Console.WriteLine("SKIP full runtime jar not present"); return; }

        JarClassLoader.RuntimeProvider = () => File.OpenRead("rt.jar");
        var table = JarClassLoader.Load(File.OpenRead("rt.jar"));
        using (var fs = File.OpenRead(jar)) JarClassLoader.AddJar(table, fs);

        int count = 0;
        foreach (var c in table.All) count++;
        C(count > 600, "full MicroEmulator class table loaded (" + count + " classes)");
        C(table.Get("javax/microedition/lcdui/Font") != null, "interpreted javax.microedition.lcdui.Font loaded");
        C(table.Get("org/microemu/device/impl/DeviceImpl") != null, "interpreted org.microemu device layer loaded");

        var vm = new Vm(table);
        C(Vm.AsInt(vm.InvokeStatic("org/microemu/log/Logger", "isDebugEnabled", "()Z")) >= 0,
          "full runtime static initializer runs in the C# VM");

        object f = vm.InvokeStatic("javax/microedition/lcdui/Font", "getFont", "(III)Ljavax/microedition/lcdui/Font;", 0, 1, 8);
        C(f is JObject, "javax Font is interpreted (not the C# host stand-in)");
        if (f is JObject) {
            C(Vm.AsInt(vm.InvokeVirtualInternal(182, f, "javax/microedition/lcdui/Font", "getStyle", "()I", new object[0])) == 1,
              "interpreted Font.getStyle works");
            C(Vm.AsInt(vm.InvokeVirtualInternal(182, f, "javax/microedition/lcdui/Font", "getSize", "()I", new object[0])) == 8,
              "interpreted Font.getSize works");
        }

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        if (fails != 0) Environment.Exit(1);
    }
}
