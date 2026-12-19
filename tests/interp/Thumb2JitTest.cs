// Differential test suite executing real emitted ARM Thumb-2 JIT machine code
// on Thumb2Emu and asserting bit-exact equivalence with the interpreter.
using System;
using System.IO;
using MicroEmu.Interp;

public static class Thumb2JitTest
{
    private static int fail;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) Console.WriteLine("PASS " + name);
        else { Console.WriteLine("FAIL " + name + (detail != "" ? ": " + detail : "")); fail++; }
    }

    private static Slot[] MakeSlots(params object[] args)
    {
        var s = new Slot[Math.Max(4, args.Length * 2)];
        int li = 0;
        for (int i = 0; i < args.Length; i++)
        {
            object a = args[i];
            if (a is int) s[li++] = Slots.MakeInt((int)a);
            else if (a is long) { s[li] = Slots.MakeLong((long)a); li += 2; }
            else if (a is float) s[li++] = Slots.MakeFloat((float)a);
            else if (a is double) { s[li] = Slots.MakeDouble((double)a); li += 2; }
            else s[li++] = Slots.MakeObj(a);
        }
        return s;
    }

    private static object RunThumb2(Vm vm, JClass cls, string name, string desc, object self, params object[] args)
    {
        var m = vm.FindMethod(cls, name, desc);
        if (m == null) throw new Exception("Method not found: " + name + desc);
        var cm = Jit.CompileThumb2(m);
        if (cm == null) throw new Exception("Thumb2 compile failed: " + name + desc);
        var emu = new Thumb2Emu();
        object[] fullArgs;
        if (self != null)
        {
            fullArgs = new object[args.Length + 1];
            fullArgs[0] = self;
            Array.Copy(args, 0, fullArgs, 1, args.Length);
        }
        else fullArgs = args;
        return emu.Execute(cm, vm, MakeSlots(fullArgs));
    }

    public static int Main(string[] args)
    {
        string jarPath = args.Length > 0 ? args[0] : "jitbench.jar";
        ClassTable classes;
        using (var fs = File.OpenRead(jarPath)) classes = JarClassLoader.Load(fs);
        var vm = new Vm(classes);
        var cls = classes.Get("JitBench");

        // 1. Verify ldr_address(0) regression fix (J2ME-for-WP ISSUES.md): emits MOVW #0, never LDR PC
        var asmTest = new Thumb2Assembler();
        asmTest.LdrLiteral(ArmReg.R0, 0);
        asmTest.LdrLiteral(ArmReg.R1, unchecked((int)0x12345678));
        asmTest.Bx(ArmReg.LR);
        byte[] litBytes = asmTest.ToArray();
        string dis = Thumb2Disasm.Disassemble(litBytes);
        Check("ldrLiteral(0) emits movw r0, #0x0000 (not PC-rel pool)", dis.Contains("movw r0, #0x0000"), dis);
        Check("ldrLiteral(0x12345678) emits ldr.w PC-rel literal", dis.Contains("ldr.w r1, [pc,"), dis);

        // 2. Interpreter baseline
        Jit.Enabled = false;
        int iSum = (int)vm.InvokeStatic("JitBench", "sumLoop", "(I)I", 5000);
        int[] arrInterp = new int[512];
        int iArr = (int)vm.InvokeStatic("JitBench", "arrayMix", "([I)I", (object)arrInterp);
        long iLong = (long)vm.InvokeStatic("JitBench", "longArith", "(JI)J", 12345L, 2000);
        int iFd = (int)vm.InvokeStatic("JitBench", "floatDoubleConv", "(FD)I", 3.5f, 12.75);
        int iSw = (int)vm.InvokeStatic("JitBench", "switchTest", "(I)I", 2) + (int)vm.InvokeStatic("JitBench", "switchTest", "(I)I", 9);
        var objInterp = vm.NewInstance("JitBench", "()V");
        int iField = (int)vm.InvokeVirtualInternal(182, objInterp, "JitBench", "instanceFieldAccum", "(I)I", new object[] { 1000 });

        // 3. Thumb-2 native machine code execution via Thumb2Emu
        var cmSum = Jit.CompileThumb2(vm.FindMethod(cls, "sumLoop", "(I)I"));
        Check("Thumb2 sumLoop is 100% pure native (0 helper calls)", cmSum != null && cmSum.IsPureNative,
            cmSum == null ? "null" : ("helpers=" + cmSum.HelperCallCount));
        int tSum = (int)RunThumb2(vm, cls, "sumLoop", "(I)I", null, 5000);
        Check("Thumb2 sumLoop matches interpreter", tSum == iSum, tSum + " vs " + iSum);

        int[] arrT2 = new int[512];
        int tArr = (int)RunThumb2(vm, cls, "arrayMix", "([I)I", null, arrT2);
        Check("Thumb2 arrayMix matches interpreter", tArr == iArr, tArr + " vs " + iArr);
        bool arrSame = true;
        for (int k = 0; k < arrT2.Length; k++) if (arrT2[k] != arrInterp[k]) { arrSame = false; break; }
        Check("Thumb2 arrayMix mutates array identically", arrSame);

        long tLong = (long)RunThumb2(vm, cls, "longArith", "(JI)J", null, 12345L, 2000);
        Check("Thumb2 longArith matches interpreter", tLong == iLong, tLong + " vs " + iLong);

        int tFd = (int)RunThumb2(vm, cls, "floatDoubleConv", "(FD)I", null, 3.5f, 12.75);
        Check("Thumb2 floatDoubleConv matches interpreter", tFd == iFd, tFd + " vs " + iFd);

        var cmSw = Jit.CompileThumb2(vm.FindMethod(cls, "switchTest", "(I)I"));
        Check("Thumb2 switchTest is 100% pure native (0 helper calls)", cmSw != null && cmSw.IsPureNative,
            cmSw == null ? "null" : ("helpers=" + cmSw.HelperCallCount));
        int tSw = (int)RunThumb2(vm, cls, "switchTest", "(I)I", null, 2) + (int)RunThumb2(vm, cls, "switchTest", "(I)I", null, 9);
        Check("Thumb2 switchTest matches interpreter", tSw == iSw, tSw + " vs " + iSw);

        var objT2 = vm.NewInstance("JitBench", "()V");
        int tField = (int)RunThumb2(vm, cls, "instanceFieldAccum", "(I)I", objT2, 1000);
        Check("Thumb2 instanceFieldAccum matches interpreter", tField == iField, tField + " vs " + iField);

        // 4. Test stop polling inside a pure native Thumb-2 loop
        bool stopped = false;
        try
        {
            var emuStop = new Thumb2Emu();
            emuStop.Execute(cmSum, vm, MakeSlots(100000), new int[] { 1 });
        }
        catch (VmStoppedException) { stopped = true; }
        Check("Thumb2 native loop honors stop flag polling", stopped);

        // 5. Verify disassembly output is clean and contains no .word unknown encodings
        string sumDis = Thumb2Disasm.Disassemble(cmSum.Code);
        Check("Thumb2 sumLoop disassembly has zero unknown .word opcodes", !sumDis.Contains(".word") && !sumDis.Contains(".short"), sumDis);

        // 6. Comprehensive full-opcode differential suite (Thumb2FullTest)
        string fullJar = args.Length > 1 ? args[1] : "thumb2full.jar";
        if (File.Exists(fullJar))
        {
            ClassTable fullClasses;
            using (var fs = File.OpenRead(fullJar)) fullClasses = JarClassLoader.Load(fs);
            var fvm = new Vm(fullClasses);
            var fcls = fullClasses.Get("Thumb2FullTest");
            Jit.Enabled = false;

            int ei = (int)fvm.InvokeStatic("Thumb2FullTest", "intOpsAndEdge", "(II)I", 123456, -37);
            int ti = (int)RunThumb2(fvm, fcls, "intOpsAndEdge", "(II)I", null, 123456, -37);
            Check("Thumb2 intOpsAndEdge (incl idiv/irem/narrowing)", ti == ei, ti + " vs " + ei);

            int eiMin = (int)fvm.InvokeStatic("Thumb2FullTest", "intOpsAndEdge", "(II)I", int.MinValue, -1);
            int tiMin = (int)RunThumb2(fvm, fcls, "intOpsAndEdge", "(II)I", null, int.MinValue, -1);
            Check("Thumb2 INT_MIN / -1 and % -1 Java semantics", tiMin == eiMin, tiMin + " vs " + eiMin);

            bool threwDiv0 = false;
            try { RunThumb2(fvm, fcls, "intDivByZero", "(II)I", null, 5, 0); }
            catch (JavaThrow) { threwDiv0 = true; }
            catch (ArithmeticException) { threwDiv0 = true; }
            Check("Thumb2 int div-by-zero propagates exception", threwDiv0);

            long el = (long)fvm.InvokeStatic("Thumb2FullTest", "longFull", "(JJI)J", 987654321012L, -1234567L, 5);
            long tl = (long)RunThumb2(fvm, fcls, "longFull", "(JJI)J", null, 987654321012L, -1234567L, 5);
            Check("Thumb2 longFull (all 64-bit ops incl lmul/ldiv/lrem/shifts/lcmp)", tl == el, tl + " vs " + el);

            int efd = (int)fvm.InvokeStatic("Thumb2FullTest", "floatDoubleFull", "(FFDD)I", 7.25f, 2.5f, 19.75, 4.25);
            int tfd = (int)RunThumb2(fvm, fcls, "floatDoubleFull", "(FFDD)I", null, 7.25f, 2.5f, 19.75, 4.25);
            Check("Thumb2 floatDoubleFull (NaN/fcmpl/fcmpg/sat conv)", tfd == efd, tfd + " vs " + efd);

            int[] swKeys = { -100, -23, 0, 7, 42, 109, 500, 9999, 70000, 12345 };
            bool swOk = true;
            for (int k = 0; k < swKeys.Length; k++)
            {
                int ek = (int)fvm.InvokeStatic("Thumb2FullTest", "bigLookupSwitch", "(I)I", swKeys[k]);
                int tk = (int)RunThumb2(fvm, fcls, "bigLookupSwitch", "(I)I", null, swKeys[k]);
                if (tk != ek) { swOk = false; break; }
            }
            Check("Thumb2 bigLookupSwitch (binary search tree)", swOk);

            int ea = (int)fvm.InvokeStatic("Thumb2FullTest", "typedArrays", "()I");
            int ta = (int)RunThumb2(fvm, fcls, "typedArrays", "()I", null);
            Check("Thumb2 typedArrays (b/c/s/l/f/d/o + newarray/instanceof/checkcast)", ta == ea, ta + " vs " + ea);

            var cmSpill = Jit.CompileThumb2(fvm.FindMethod(fcls, "spillManyRegs", "(I)I"));
            int es = (int)fvm.InvokeStatic("Thumb2FullTest", "spillManyRegs", "(I)I", 200);
            int ts = (int)RunThumb2(fvm, fcls, "spillManyRegs", "(I)I", null, 200);
            Check("Thumb2 spillManyRegs (>6 pinned regs, pure native)", cmSpill.IsPureNative && ts == es,
                "pure=" + cmSpill.IsPureNative + " " + ts + " vs " + es);

            var fo1 = fvm.NewInstance("Thumb2FullTest", "()V");
            int ec = (int)fvm.InvokeVirtualInternal(182, fo1, "Thumb2FullTest", "callsAndStatics", "(I)I", new object[] { 50 });
            var fo2 = fvm.NewInstance("Thumb2FullTest", "()V");
            int tc = (int)RunThumb2(fvm, fcls, "callsAndStatics", "(I)I", fo2, 50);
            Check("Thumb2 callsAndStatics (invoke + getstatic/putstatic + getfield)", tc == ec, tc + " vs " + ec);
        }

        Console.WriteLine("THUMB2 STATS sumLoop=" + cmSum.Code.Length + "B(pure=" + cmSum.IsPureNative + ") switchTest=" + cmSw.Code.Length + "B(pure=" + cmSw.IsPureNative + ")");
        Console.WriteLine(fail == 0 ? "ALL PASS" : (fail + " FAIL"));
        return fail;
    }
}
