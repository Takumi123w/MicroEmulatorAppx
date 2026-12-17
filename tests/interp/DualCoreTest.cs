using System;
using System.IO;
using MicroEmu.Interp;

class DualCoreTestRunner
{
    static int failures;
    static void Check(string name, bool ok, string detail = "")
    {
        if (ok) Console.WriteLine("PASS " + name);
        else { Console.WriteLine("FAIL " + name + (detail.Length > 0 ? " (" + detail + ")" : "")); failures++; }
    }

    static int Main(string[] args)
    {
        Check("MultiCore defaults to true", Vm.MultiCore);

        using (var fs = File.OpenRead(args[0]))
        {
            var table = JarClassLoader.Load(fs);
            var vm = new Vm(table);

            int syncRes = Vm.AsInt(vm.InvokeStatic("DualCoreTest", "runSyncTest", "()I"));
            int instCount = syncRes / 10000;
            int statCount = syncRes % 10000;
            Check("synchronized instance method preserves exact count across 2 threads", instCount == 4000, "got " + instCount);
            Check("static synchronized method preserves exact count across 2 threads", statCount == 4000, "got " + statCount);

            // GIL mode (dual core off, per-app setting): the same counter must still be exact.
            // Fresh class table: static fields persist in a loaded table, so reusing one would add to the counts.
            Vm.MultiCore = false;
            using (var fs2 = File.OpenRead(args[0]))
            {
                var gilTable = JarClassLoader.Load(fs2);
                var gilVm = new Vm(gilTable);
                int gilRes = Vm.AsInt(gilVm.InvokeStatic("DualCoreTest", "runSyncTest", "()I"));
                Check("GIL mode: synchronized counters exact across 2 threads", gilRes / 10000 == 4000 && gilRes % 10000 == 4000, "got " + gilRes);
            }
            Vm.MultiCore = true;

            int initRes = Vm.AsInt(vm.InvokeStatic("DualCoreTest", "runInitBarrierTest", "()I"));
            int initRuns = initRes / 10000;
            int seen0 = (initRes % 10000) / 100;
            int seen1 = initRes % 100;
            Check("clinit runs exactly once under dual-core race", initRuns == 1, "got " + initRuns);
            Check("both threads wait for clinit completion (JVM 5.5 barrier)", seen0 == 42 && seen1 == 42, "got " + seen0 + "," + seen1);

            int parRes = Vm.AsInt(vm.InvokeStatic("DualCoreTest", "runParallelTest", "()I"));
            Check("parallel threads complete cleanly without deadlock", parRes == 1, "got " + parRes);
        }

        if (failures == 0) Console.WriteLine("ALL PASS");
        return failures;
    }
}
