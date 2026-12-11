using System;
using System.IO;
using MicroEmu.Interp;
class DT {
    static void Main(string[] a){
        using (var fs = File.OpenRead("diff/prog.jar")) {
            var table = JarClassLoader.Load(fs);
            var vm = new Vm(table);
            var result = (string)vm.InvokeStatic("Prog", "run", "()Ljava/lang/String;");
            Console.WriteLine(result);
        }
    }
}
