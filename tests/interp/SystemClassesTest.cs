// Verifies that the 28 CLDC system classes are registered directly in memory by
// AotSystemClasses.RegisterSystemClasses, with no rt.jar needed at runtime.
using System;
using MicroEmu.Interp;

class SystemClassesTest {
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static bool HasField(JClass c, string name, string desc) {
        foreach (var f in c.InstFields) if (f[0] == name && f[1] == desc) return true;
        return false;
    }

    static void Main() {
        // No RuntimeProvider: JarClassLoader.Load must populate the system classes from generated C#.
        ClassTable table = JarClassLoader.Load(null);
        int n = 0, methods = 0;
        foreach (var c in table.All) { n++; methods += c.Methods.Count; }
        C(n == 28, "28 system classes registered in memory (" + n + ")");
        C(methods == 230, "230 system method descriptors registered (" + methods + ")");

        var vector = table.Get("java/util/Vector");
        C(vector != null && HasField(vector, "elementData", "[Ljava/lang/Object;")
          && HasField(vector, "elementCount", "I") && HasField(vector, "capacityIncrement", "I"),
          "Vector instance fields populated");
        var bais = table.Get("java/io/ByteArrayInputStream");
        C(bais != null && ReferenceEquals(bais.Super, table.Get("java/io/InputStream")),
          "ByteArrayInputStream superclass resolved");
        var stack = table.Get("java/util/Stack");
        C(stack != null && ReferenceEquals(stack.Super, vector), "Stack extends Vector");
        C(table.Get("java/util/Enumeration").IsInterface, "Enumeration is an interface");
        C(table.Get("java/lang/Enum").Interfaces.Contains("java/lang/Comparable"), "Enum implements Comparable");
        var random = table.Get("java/util/Random");
        C(random != null && random.Statics.ContainsKey("multiplier")
          && (long)random.Statics["multiplier"] == 25214903917L,
          "Random static ConstantValues initialized");

        var vm = new Vm(table);
        object v = vm.NewObject(vector);
        vm.InvokeVirtualInternal(182, v, "java/util/Vector", "<init>", "()V", new object[0]);
        vm.InvokeVirtualInternal(182, v, "java/util/Vector", "addElement", "(Ljava/lang/Object;)V", new object[] { "ok" });
        C(Vm.AsInt(vm.InvokeVirtualInternal(182, v, "java/util/Vector", "size", "()I", new object[0])) == 1
          && (string)vm.InvokeVirtualInternal(182, v, "java/util/Vector", "elementAt", "(I)Ljava/lang/Object;", new object[] { 0 }) == "ok",
          "Vector AOT methods work");

        var htCls = table.Get("java/util/Hashtable");
        object ht = vm.NewObject(htCls);
        vm.InvokeVirtualInternal(182, ht, "java/util/Hashtable", "<init>", "()V", new object[0]);
        vm.InvokeVirtualInternal(182, ht, "java/util/Hashtable", "put", "(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;",
            new object[] { "k", "v" });
        C((string)vm.InvokeVirtualInternal(182, ht, "java/util/Hashtable", "get", "(Ljava/lang/Object;)Ljava/lang/Object;",
            new object[] { "k" }) == "v", "Hashtable AOT methods work");

        var sbCls = table.Get("java/lang/StringBuffer");
        object sb = vm.NewObject(sbCls);
        vm.InvokeVirtualInternal(182, sb, "java/lang/StringBuffer", "<init>", "()V", new object[0]);
        vm.InvokeVirtualInternal(182, sb, "java/lang/StringBuffer", "append", "(Ljava/lang/String;)Ljava/lang/StringBuffer;",
            new object[] { "abc" });
        vm.InvokeVirtualInternal(182, sb, "java/lang/StringBuffer", "append", "(I)Ljava/lang/StringBuffer;",
            new object[] { 42 });
        C((string)vm.InvokeVirtualInternal(182, sb, "java/lang/StringBuffer", "toString", "()Ljava/lang/String;",
            new object[0]) == "abc42", "StringBuffer AOT methods work");

        object rnd = vm.NewObject(random);
        vm.InvokeVirtualInternal(182, rnd, "java/util/Random", "<init>", "(J)V", new object[] { 42L });
        int r1 = Vm.AsInt(vm.InvokeVirtualInternal(182, rnd, "java/util/Random", "nextInt", "(I)I", new object[] { 100 }));
        object rnd2 = vm.NewObject(random);
        vm.InvokeVirtualInternal(182, rnd2, "java/util/Random", "<init>", "(J)V", new object[] { 42L });
        int r2 = Vm.AsInt(vm.InvokeVirtualInternal(182, rnd2, "java/util/Random", "nextInt", "(I)I", new object[] { 100 }));
        C(r1 == 30 && r1 == r2, "Random AOT methods are deterministic (" + r1 + ")");

        var baosCls = table.Get("java/io/ByteArrayOutputStream");
        object baos = vm.NewObject(baosCls);
        vm.InvokeVirtualInternal(182, baos, "java/io/ByteArrayOutputStream", "<init>", "()V", new object[0]);
        vm.InvokeVirtualInternal(182, baos, "java/io/ByteArrayOutputStream", "write", "(I)V", new object[] { 65 });
        byte[] bytes = (byte[])vm.InvokeVirtualInternal(182, baos, "java/io/ByteArrayOutputStream", "toByteArray", "()[B", new object[0]);
        object baisObj = vm.NewObject(bais);
        vm.InvokeVirtualInternal(182, baisObj, "java/io/ByteArrayInputStream", "<init>", "([B)V", new object[] { bytes });
        C(Vm.AsInt(vm.InvokeVirtualInternal(182, baisObj, "java/io/ByteArrayInputStream", "read", "()I", new object[0])) == 65,
          "ByteArrayOutputStream/ByteArrayInputStream AOT methods work");

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        if (fails != 0) Environment.Exit(1);
    }
}
