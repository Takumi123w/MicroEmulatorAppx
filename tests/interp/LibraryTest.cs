using System;
using System.IO;
using MicroEmu.Interp;
class LT
{
    static void Main()
    {
        using (var fs = File.OpenRead("library.jar"))
        {
            var table = JarClassLoader.Load(fs);
            var vm = new Vm(table);
            Console.WriteLine((string)vm.InvokeStatic("LibraryProg", "run", "()Ljava/lang/String;"));
        }
    }
}
