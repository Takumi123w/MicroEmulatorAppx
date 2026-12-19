using System;
using System.Diagnostics;
using System.IO;
using MicroEmu.Interp;

public static class JitTest
{
    private static int fail;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) Console.WriteLine("PASS " + name);
        else { Console.WriteLine("FAIL " + name + (detail != "" ? ": " + detail : "")); fail++; }
    }

    public static int Main(string[] args)
    {
        string jarPath = args.Length > 0 ? args[0] : "jitbench.jar";
        ClassTable classes;
        using (var fs = File.OpenRead(jarPath)) classes = JarClassLoader.Load(fs);
        var vm = new Vm(classes);

        // 1. Run with interpreter only (JIT disabled) for baseline results + timing
        Jit.Enabled = false;
        Jit.ResetStats();
        int interpSum = (int)vm.InvokeStatic("JitBench", "sumLoop", "(I)I", 5000);
        int[] arrInterp = new int[512];
        int interpArr = (int)vm.InvokeStatic("JitBench", "arrayMix", "([I)I", (object)arrInterp);
        long interpLong = (long)vm.InvokeStatic("JitBench", "longArith", "(JI)J", 12345L, 2000);
        int interpFd = (int)vm.InvokeStatic("JitBench", "floatDoubleConv", "(FD)I", 3.5f, 12.75);
        int interpSw = (int)vm.InvokeStatic("JitBench", "switchTest", "(I)I", 2) + (int)vm.InvokeStatic("JitBench", "switchTest", "(I)I", 9);

        var objInterp = vm.NewInstance("JitBench", "()V");
        int interpField = (int)vm.InvokeVirtualInternal(182, objInterp, "JitBench", "instanceFieldAccum", "(I)I", new object[] { 1000 });

        var swInterp = Stopwatch.StartNew();
        for (int r = 0; r < 200; r++) vm.InvokeStatic("JitBench", "sumLoop", "(I)I", 2000);
        swInterp.Stop();

        // 2. Enable JIT with low threshold and verify compilation + exact parity + speedup
        Jit.Enabled = true;
        Jit.Threshold = 4;
        Jit.ResetStats();

        int jitSum = 0, jitArr = 0, jitFd = 0, jitSw = 0, jitField = 0;
        long jitLong = 0;
        int[] arrJit = null;

        for (int r = 0; r < 10; r++)
        {
            jitSum = (int)vm.InvokeStatic("JitBench", "sumLoop", "(I)I", 5000);
            arrJit = new int[512];
            jitArr = (int)vm.InvokeStatic("JitBench", "arrayMix", "([I)I", (object)arrJit);
            jitLong = (long)vm.InvokeStatic("JitBench", "longArith", "(JI)J", 12345L, 2000);
            jitFd = (int)vm.InvokeStatic("JitBench", "floatDoubleConv", "(FD)I", 3.5f, 12.75);
            jitSw = (int)vm.InvokeStatic("JitBench", "switchTest", "(I)I", 2) + (int)vm.InvokeStatic("JitBench", "switchTest", "(I)I", 9);
        }
        var objJit = vm.NewInstance("JitBench", "()V");
        for (int r = 0; r < 10; r++)
        {
            objJit = vm.NewInstance("JitBench", "()V");
            jitField = (int)vm.InvokeVirtualInternal(182, objJit, "JitBench", "instanceFieldAccum", "(I)I", new object[] { 1000 });
        }

        var swJit = Stopwatch.StartNew();
        for (int r = 0; r < 200; r++) vm.InvokeStatic("JitBench", "sumLoop", "(I)I", 2000);
        swJit.Stop();

        Check("JIT compiled hot methods", Jit.CompiledCount >= 5, "compiled=" + Jit.CompiledCount + " failed=" + Jit.FailedCount);
        Check("sumLoop matches interpreter", jitSum == interpSum, jitSum + " vs " + interpSum);
        Check("arrayMix matches interpreter", jitArr == interpArr, jitArr + " vs " + interpArr);
        Check("longArith matches interpreter", jitLong == interpLong, jitLong + " vs " + interpLong);
        Check("floatDoubleConv matches interpreter", jitFd == interpFd, jitFd + " vs " + interpFd);
        Check("switchTest matches interpreter", jitSw == interpSw, jitSw + " vs " + interpSw);
        Check("instanceFieldAccum matches interpreter", jitField == interpField, jitField + " vs " + interpField);

        Console.WriteLine("BENCH interp=" + swInterp.ElapsedMilliseconds + "ms jit=" + swJit.ElapsedMilliseconds + "ms compiled=" + Jit.CompiledCount + " failed=" + Jit.FailedCount);
        Console.WriteLine(fail == 0 ? "ALL PASS" : (fail + " FAIL"));
        return fail;
    }
}
