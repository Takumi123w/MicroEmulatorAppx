// Primitive arguments must be unboxed before they reach a host bridge. A Java Number object is
// represented by a JObject in the interpreter; the old code cast it straight to int and threw
// ClassCastException ("JObject to System.Int32").
using System;
using System.IO;
using MicroEmu.Interp;

class UnboxTest {
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }

    static void Main() {
        ClassTable table;
        using (var fs = File.OpenRead("unbox.jar")) table = JarClassLoader.Load(fs);
        var vm = new Vm(table);
        JObject jo = vm.NewInstance("Unbox", "()V");

        C(Vm.AsInt(jo) == -9, "interpreted Number unboxed to int via intValue()");
        C(Vm.AsLong(jo) == 12345678901L, "interpreted Number unboxed to long via longValue()");
        C(Vm.AsFloat(jo) == 1.5f, "interpreted Number unboxed to float via floatValue()");
        C(Vm.AsDouble(jo) == 2.5, "interpreted Number unboxed to double via doubleValue()");

        // The descriptor says I, so the host bridge must receive a primitive, never a JObject.
        object result = vm.InvokeStatic("java/lang/Math", "abs", "(I)I", jo);
        C(result is int && (int)result == 9, "host int parameter unboxes its argument");

        C(Vm.AsInt(new JInteger(-4)) == -4, "host JInteger unboxes to int");
        C(Vm.AsInt(new JBoxed("Boolean", 1)) == 1, "boxed boolean unboxes to 1");
        C(Vm.AsInt(new JBoxed("Boolean", 0)) == 0, "boxed boolean unboxes to 0");

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        if (fails != 0) Environment.Exit(1);
    }
}
