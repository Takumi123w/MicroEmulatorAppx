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

    private static long RunBackend(
        string label,
        JitBackend backend,
        string jarPath,
        int tier1Threshold,
        int interpSum, int interpArr, long interpLong, int interpFd, int interpSw, int interpField)
    {
        ClassTable classes;
        using (var fs = File.OpenRead(jarPath)) classes = JarClassLoader.Load(fs);
        var vm = new Vm(classes);

        Jit.Enabled = true;
        Jit.PreferredBackend = backend;
        Jit.Threshold = 4;
        Jit.Tier1Enabled = tier1Threshold > 0;
        Jit.Tier1Threshold = tier1Threshold > 0 ? tier1Threshold : 1024;
        Jit.ResetStats();

        int jitSum = 0, jitArr = 0, jitFd = 0, jitSw = 0, jitField = 0;
        long jitLong = 0;

        for (int r = 0; r < 10; r++)
        {
            jitSum = (int)vm.InvokeStatic("JitBench", "sumLoop", "(I)I", 5000);
            int[] arrJit = new int[512];
            jitArr = (int)vm.InvokeStatic("JitBench", "arrayMix", "([I)I", (object)arrJit);
            jitLong = (long)vm.InvokeStatic("JitBench", "longArith", "(JI)J", 12345L, 2000);
            jitFd = (int)vm.InvokeStatic("JitBench", "floatDoubleConv", "(FD)I", 3.5f, 12.75);
            jitSw = (int)vm.InvokeStatic("JitBench", "switchTest", "(I)I", 2) + (int)vm.InvokeStatic("JitBench", "switchTest", "(I)I", 9);
        }
        for (int r = 0; r < 10; r++)
        {
            var objJit = vm.NewInstance("JitBench", "()V");
            jitField = (int)vm.InvokeVirtualInternal(182, objJit, "JitBench", "instanceFieldAccum", "(I)I", new object[] { 1000 });
        }

        var sw = Stopwatch.StartNew();
        for (int r = 0; r < 200; r++) vm.InvokeStatic("JitBench", "sumLoop", "(I)I", 2000);
        sw.Stop();

        Check(label + " compiled hot methods", Jit.CompiledCount >= 5, "compiled=" + Jit.CompiledCount + " failed=" + Jit.FailedCount);
        if (tier1Threshold > 0)
            Check(label + " tier 1 swapped hot methods", Jit.Tier1CompiledCount >= 5, "tier1=" + Jit.Tier1CompiledCount);
        Check(label + " sumLoop matches interpreter", jitSum == interpSum, jitSum + " vs " + interpSum);
        Check(label + " arrayMix matches interpreter", jitArr == interpArr, jitArr + " vs " + interpArr);
        Check(label + " longArith matches interpreter", jitLong == interpLong, jitLong + " vs " + interpLong);
        Check(label + " floatDoubleConv matches interpreter", jitFd == interpFd, jitFd + " vs " + interpFd);
        Check(label + " switchTest matches interpreter", jitSw == interpSw, jitSw + " vs " + interpSw);
        Check(label + " instanceFieldAccum matches interpreter", jitField == interpField, jitField + " vs " + interpField);
        return sw.ElapsedMilliseconds;
    }

    public static int Main(string[] args)
    {
        string jarPath = args.Length > 0 ? args[0] : "jitbench.jar";
        ClassTable classes;
        using (var fs = File.OpenRead(jarPath)) classes = JarClassLoader.Load(fs);
        var vm = new Vm(classes);

        // 1. Interpreter baseline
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

        // 2. RegisterIR backend (UWP default)
        long regMs = RunBackend("RegisterIR", JitBackend.RegisterIR, jarPath, 0, interpSum, interpArr, interpLong, interpFd, interpSw, interpField);
        int regCompiled = Jit.RegCompiledCount;
        int regFailed = Jit.FailedCount;

        // 2b. RegisterIR with tier 1 (optimizing) swap after 5 invocations
        long tier1Ms = RunBackend("RegisterIR-Tier1", JitBackend.RegisterIR, jarPath, 5, interpSum, interpArr, interpLong, interpFd, interpSw, interpField);
        int tier1Compiled = Jit.Tier1CompiledCount;

        // 3. ExpressionTree backend (desktop CoreCLR default)
        long exprMs = RunBackend("ExpressionTree", JitBackend.ExpressionTree, jarPath, 0, interpSum, interpArr, interpLong, interpFd, interpSw, interpField);
        int exprCompiled = Jit.ExprCompiledCount;
        int exprFailed = Jit.FailedCount;

        Console.WriteLine("BENCH interp=" + swInterp.ElapsedMilliseconds + "ms reg=" + regMs + "ms(c=" + regCompiled + ",f=" + regFailed + ") reg-tier1=" + tier1Ms + "ms(t1=" + tier1Compiled + ") expr=" + exprMs + "ms(c=" + exprCompiled + ",f=" + exprFailed + ")");
        Console.WriteLine(fail == 0 ? "ALL PASS" : (fail + " FAIL"));
        return fail;
    }
}
