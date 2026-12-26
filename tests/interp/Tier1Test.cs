using System;
using System.Collections.Generic;
using System.IO;
using MicroEmu.Interp;

// Differential test for the RegisterIR tier-1 optimizer: every Tier1Bench method is run by the
// interpreter (expected result) and by the RegisterIR backend with tier 0 only and with tier 1 swapped
// in. Results and exceptions must be identical on every call.
public static class Tier1Test
{
    private static int fail;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) Console.WriteLine("PASS " + name);
        else { Console.WriteLine("FAIL " + name + (detail != "" ? ": " + detail : "")); fail++; }
    }

    private sealed class Case
    {
        public string Name;
        public string Desc;
        public Func<object[]> Args;
    }

    private static string Norm(Func<object> call)
    {
        try
        {
            object r = call();
            if (r == null) return "null";
            return r.GetType().Name + ":" + Convert.ToString(r, System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            return "EX:" + ex.GetType().Name;
        }
    }

    private static List<Case> Cases()
    {
        var list = new List<Case>();
        int[] ints = { 0, 1, -1, 2, 7, -5, 1000, 99999, -1000, int.MaxValue, int.MinValue };
        foreach (int v in ints)
        {
            int val = v;
            list.Add(new Case { Name = "constFold", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "constBranch", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "deadArith", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "divConstZero", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "idivFold", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "shifts", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "switchConst", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "switchVar", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "loopSum", Desc = "(I)I", Args = () => new object[] { Math.Abs(val % 40) } });
            list.Add(new Case { Name = "copyProp", Desc = "(II)I", Args = () => new object[] { val, -val } });
            list.Add(new Case { Name = "ifConstLeft", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "narrow", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "callConst", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "boolOps", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "negs", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "whileIinc", Desc = "(I)I", Args = () => new object[] { Math.Abs(val % 60) } });
            list.Add(new Case { Name = "deadBranchDiv", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "chainJumps", Desc = "(I)I", Args = () => new object[] { val } });
            list.Add(new Case { Name = "fusePatterns", Desc = "(I)I", Args = () => new object[] { Math.Abs(val % 300) } });
        }
        long[] longs = { 0L, 5L, -9L, long.MaxValue, long.MinValue, 123456789012L };
        foreach (long v in longs)
        {
            long val = v;
            list.Add(new Case { Name = "longMix", Desc = "(JI)J", Args = () => new object[] { val, 17 } });
            list.Add(new Case { Name = "cmpLong", Desc = "(J)I", Args = () => new object[] { val } });
        }
        float[] floats = { 0f, 1.25f, -3.5f, float.MaxValue };
        foreach (float f in floats)
        {
            float val = f;
            list.Add(new Case { Name = "floatMix", Desc = "(F)F", Args = () => new object[] { val } });
        }
        int[] arrLens = { 0, 3, 8, 12 };
        foreach (int len in arrLens)
        {
            int n = len;
            list.Add(new Case { Name = "arrDeadLoad", Desc = "([I)I", Args = () => new object[] { new int[n] } });
        }
        return list;
    }

    private static object[] Invoke(Vm vm, Case c)
    {
        return c.Args();
    }

    public static int Main(string[] args)
    {
        string jarPath = args.Length > 0 ? args[0] : "tier1bench.jar";
        var cases = Cases();

        // Expected results from the interpreter.
        Jit.Enabled = false;
        Jit.ResetStats();
        var expected = new string[cases.Count];
        {
            ClassTable classes;
            using (var fs = File.OpenRead(jarPath)) classes = JarClassLoader.Load(fs);
            var vm = new Vm(classes);
            for (int i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                expected[i] = Norm(() => vm.InvokeStatic("Tier1Bench", c.Name, c.Desc, c.Args()));
            }
        }

        RunMode("tier0", false, jarPath, cases, expected);
        RunMode("tier1", true, jarPath, cases, expected);

        Console.WriteLine(fail == 0 ? "ALL PASS" : (fail + " FAIL"));
        return fail;
    }

    private static void RunMode(string label, bool tier1, string jarPath, List<Case> cases, string[] expected)
    {
        ClassTable classes;
        using (var fs = File.OpenRead(jarPath)) classes = JarClassLoader.Load(fs);
        var vm = new Vm(classes);

        Jit.Enabled = true;
        Jit.PreferredBackend = JitBackend.RegisterIR;
        Jit.Threshold = 2;
        Jit.Tier1Enabled = tier1;
        Jit.Tier1Threshold = 3;
        Jit.ResetStats();

        int mismatches = 0;
        var firstBad = "";
        for (int round = 0; round < 12; round++)
        {
            for (int i = 0; i < cases.Count; i++)
            {
                var c = cases[i];
                string got = Norm(() => vm.InvokeStatic("Tier1Bench", c.Name, c.Desc, c.Args()));
                if (got != expected[i])
                {
                    mismatches++;
                    if (firstBad == "") firstBad = c.Name + c.Desc + " got " + got + " want " + expected[i];
                }
            }
        }

        Check(label + " results match interpreter", mismatches == 0, mismatches + " mismatches, first: " + firstBad);
        Check(label + " compiled methods", Jit.CompiledCount >= 10, "compiled=" + Jit.CompiledCount + " failed=" + Jit.FailedCount + " " + Jit.RejectReport);
        if (tier1)
            Check(label + " tier 1 swapped methods", Jit.Tier1CompiledCount >= 10, "tier1=" + Jit.Tier1CompiledCount);
        Console.WriteLine("INFO " + label + " compiled=" + Jit.CompiledCount + " tier1=" + Jit.Tier1CompiledCount + " " + Jit.RejectReport);
    }
}
