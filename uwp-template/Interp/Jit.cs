// Tiered JIT compiler for MicroEmu.Interp.
// Two UWP-safe backends (zero System.Reflection.Emit, zero unsafe, C# 7.3):
//   1. RegisterIR (UWP / Windows 10 Mobile default):
//      Compiles type-consistent Java bytecode + Exec superinstructions into a compact
//      register-based instruction stream operating on unboxed thread-local int[]/long[]/
//      float[]/double[]/object[] register files. Eliminates 32-byte Slot struct copying,
//      .T tag checks, and operand stack (sp) traffic without falling back to the slow
//      boxing System.Linq.Expressions.Interpreter on UWP.
//   2. ExpressionTree (desktop CoreCLR default when native emit is available):
//      Lowers the same verified IR to strongly-typed CLR Expression Trees compiled to
//      native machine code via DynamicMethod.
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;

namespace MicroEmu.Interp
{
    public enum JitBackend
    {
        Auto = 0,
        RegisterIR = 1,
        ExpressionTree = 2,
        Thumb2 = 3
    }

    public static class Jit
    {
        public static volatile bool Enabled = true;
        public static volatile JitBackend PreferredBackend = JitBackend.Auto;
        public static int Threshold = 64;
        // Tier 1 (optimizing RegisterIR): a RegisterIR method that has been invoked this many times
        // is re-optimized once and its compiled entry is swapped. 0 or negative disables tier-up.
        public static volatile bool Tier1Enabled = true;
        public static int Tier1Threshold = 1024;

        private static int _compiledCount;
        private static int _failedCount;
        private static int _regCompiledCount;
        private static int _exprCompiledCount;
        private static int _thumb2CompiledCount;
        private static int _tier1CompiledCount;
        private static int _nativeProbeState; // 0 = unknown, 1 = native emit supported, -1 = interpreted fallback
        // Compilation rejection counters (diagnostics only, incremented once per method compile attempt).
        // 0=eligible 1=size 2=scan 3=noloop 4=callheavy 5=types 6=backend
        private static readonly int[] _rejectCounts = new int[7];
        public static string LastScanReject;

        public static string RejectReport
        {
            get
            {
                return "reject(eligible=" + Volatile.Read(ref _rejectCounts[0]) +
                    " size=" + Volatile.Read(ref _rejectCounts[1]) +
                    " scan=" + Volatile.Read(ref _rejectCounts[2]) +
                    " noloop=" + Volatile.Read(ref _rejectCounts[3]) +
                    " callheavy=" + Volatile.Read(ref _rejectCounts[4]) +
                    " types=" + Volatile.Read(ref _rejectCounts[5]) +
                    " backend=" + Volatile.Read(ref _rejectCounts[6]) + ")";
            }
        }

        public static int CompiledCount { get { return Volatile.Read(ref _compiledCount); } }
        public static int RegCompiledCount { get { return Volatile.Read(ref _regCompiledCount); } }
        public static int ExprCompiledCount { get { return Volatile.Read(ref _exprCompiledCount); } }
        public static int Thumb2CompiledCount { get { return Volatile.Read(ref _thumb2CompiledCount); } }
        public static int Tier1CompiledCount { get { return Volatile.Read(ref _tier1CompiledCount); } }
        public static int FailedCount { get { return Volatile.Read(ref _failedCount); } }

        public static JitBackend ActiveBackend
        {
            get
            {
                var pref = PreferredBackend;
                if (pref == JitBackend.RegisterIR) return JitBackend.RegisterIR;
                if (pref == JitBackend.Thumb2)
                    return NativeThumb2Bridge.IsAvailable ? JitBackend.Thumb2 : JitBackend.RegisterIR;
                if (pref == JitBackend.ExpressionTree)
                    return IsNativeBackendAvailable() ? JitBackend.ExpressionTree : JitBackend.RegisterIR;
#if NETFX_CORE || WINDOWS_UWP
                return JitBackend.RegisterIR;
#else
                return IsNativeBackendAvailable() ? JitBackend.ExpressionTree : JitBackend.RegisterIR;
#endif
            }
        }

        public static void ResetStats()
        {
            Volatile.Write(ref _compiledCount, 0);
            Volatile.Write(ref _regCompiledCount, 0);
            Volatile.Write(ref _exprCompiledCount, 0);
            Volatile.Write(ref _thumb2CompiledCount, 0);
            Volatile.Write(ref _tier1CompiledCount, 0);
            Volatile.Write(ref _failedCount, 0);
            for (int i = 0; i < _rejectCounts.Length; i++) Volatile.Write(ref _rejectCounts[i], 0);
        }

        public static bool IsNativeBackendAvailable()
        {
            int st = Volatile.Read(ref _nativeProbeState);
            if (st != 0) return st == 1;
            bool ok = false;
            try
            {
                var probe = Expression.Lambda<Func<int>>(Expression.Constant(1)).Compile();
                var mi = probe.GetMethodInfo();
                var dt = mi != null ? mi.DeclaringType : null;
                string dtName = dt != null ? dt.FullName : null;
                string tgtName = probe.Target != null ? probe.Target.GetType().FullName : null;
                if ((dtName == null || dtName.IndexOf("Interpreter", StringComparison.Ordinal) < 0)
                    && (tgtName == null || tgtName.IndexOf("LightLambda", StringComparison.Ordinal) < 0))
                {
                    ok = true;
                }
            }
            catch
            {
                ok = false;
            }
            Volatile.Write(ref _nativeProbeState, ok ? 1 : -1);
            return ok;
        }

        public enum JType : byte
        {
            None = 0,
            Int = 1,
            Long = 2,
            Float = 3,
            Double = 4,
            Obj = 5,
            Null = 6,
            Conflict = 7
        }

        private static bool IsCat2(JType t) { return t == JType.Long || t == JType.Double; }

        private static JType TypeFromDesc(string desc)
        {
            if (string.IsNullOrEmpty(desc)) return JType.Obj;
            switch (desc[0])
            {
                case 'Z':
                case 'B':
                case 'C':
                case 'S':
                case 'I': return JType.Int;
                case 'J': return JType.Long;
                case 'F': return JType.Float;
                case 'D': return JType.Double;
                default: return JType.Obj;
            }
        }

        private static Type ClrType(JType t)
        {
            switch (t)
            {
                case JType.Int: return typeof(int);
                case JType.Long: return typeof(long);
                case JType.Float: return typeof(float);
                case JType.Double: return typeof(double);
                default: return typeof(object);
            }
        }

        private static JType MergeType(JType a, JType b)
        {
            if (a == JType.None) return b;
            if (b == JType.None) return a;
            if (a == b) return a;
            if ((a == JType.Obj && b == JType.Null) || (a == JType.Null && b == JType.Obj)) return JType.Obj;
            return JType.Conflict;
        }

        // Cached reflection MethodInfos for ExpressionTree backend.
        private static readonly MethodInfo M_SlotInt = typeof(Slots).GetMethod("Int", new[] { typeof(Slot) });
        private static readonly MethodInfo M_SlotLong = typeof(Slots).GetMethod("Long", new[] { typeof(Slot) });
        private static readonly MethodInfo M_SlotFloat = typeof(Slots).GetMethod("Float", new[] { typeof(Slot) });
        private static readonly MethodInfo M_SlotDouble = typeof(Slots).GetMethod("Double", new[] { typeof(Slot) });
        private static readonly MethodInfo M_SlotObj = typeof(Slots).GetMethod("Obj", new[] { typeof(Slot) });
        private static readonly MethodInfo M_AsInt = typeof(Vm).GetMethod("AsInt", new[] { typeof(object) });
        private static readonly MethodInfo M_AsLong = typeof(Vm).GetMethod("AsLong", new[] { typeof(object) });
        private static readonly MethodInfo M_AsFloat = typeof(Vm).GetMethod("AsFloat", new[] { typeof(object) });
        private static readonly MethodInfo M_AsDouble = typeof(Vm).GetMethod("AsDouble", new[] { typeof(object) });
        private static readonly MethodInfo M_BoxInt = typeof(Vm).GetMethod("Box", new[] { typeof(int) });
        private static readonly MethodInfo M_ThrowIfStopped = typeof(Exec).GetMethod("ThrowIfStopped", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_WrapJitException = typeof(Exec).GetMethod("WrapJitException", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_GetStatic = typeof(Exec).GetMethod("GetStaticFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_PutStatic = typeof(Exec).GetMethod("PutStaticFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_GetField = typeof(Exec).GetMethod("GetFieldFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_PutField = typeof(Exec).GetMethod("PutFieldFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_InvokeStatic = typeof(Exec).GetMethod("InvokeStaticFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_InvokeVirtual = typeof(Exec).GetMethod("InvokeVirtualFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_RentArgs = typeof(Exec).GetMethod("RentArgs", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_ReturnArgs = typeof(Exec).GetMethod("ReturnArgs", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo F_EmptyArgs = typeof(Exec).GetField("EmptyArgs", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_CheckCast = typeof(Exec).GetMethod("CheckCastFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_InstanceOf = typeof(Exec).GetMethod("InstanceOfFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_NewPrimArray = typeof(Exec).GetMethod("NewPrimArrayFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_NewObjArray = typeof(Exec).GetMethod("NewObjectArrayFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_F2I = typeof(Exec).GetMethod("JavaF2I", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_F2L = typeof(Exec).GetMethod("JavaF2L", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_D2I = typeof(Exec).GetMethod("JavaD2I", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_D2L = typeof(Exec).GetMethod("JavaD2L", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_CmpLong = typeof(Exec).GetMethod("CompareLongFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_CmpFloat = typeof(Exec).GetMethod("CompareFloatFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_CmpDouble = typeof(Exec).GetMethod("CompareDoubleFromJit", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

        internal static Func<Vm, Slot[], object> TryCompile(JMethod m)
        {
            if (Interlocked.CompareExchange(ref m.JitState, 1, 0) != 0)
                return Volatile.Read(ref m.JitCompiled);

            try
            {
                if (!IsEligible(m))
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _rejectCounts[0]);
                    return null;
                }

                var dm = (Exec.DecodedMethod)Volatile.Read(ref m.DecodedCode) ?? Exec.GetOrDecode(m);
                var insns = dm.Insns;
                if (insns == null || insns.Length == 0 || insns.Length > 2000)
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _rejectCounts[1]);
                    return null;
                }

                var isTarget = new bool[insns.Length];
                var isBackTarget = new bool[insns.Length];
                bool hasLoop;
                int callCount;
                if (!ScanTargets(insns, isTarget, isBackTarget, out hasLoop, out callCount,
                                 ActiveBackend != JitBackend.Thumb2))
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _rejectCounts[2]);
                    return null;
                }
                if (!hasLoop && (insns.Length < 8 || (callCount > 0 && insns.Length < 24)))
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _rejectCounts[3]);
                    return null;
                }
                if (callCount > 0 && callCount * 3 > insns.Length)
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _rejectCounts[4]);
                    return null;
                }

                JType[][] stackIn;
                JType[] localTypes;
                bool[] reachable;
                if (!InferTypes(m, insns, out stackIn, out localTypes, out reachable))
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _failedCount);
                    Interlocked.Increment(ref _rejectCounts[5]);
                    return null;
                }

                var backend = ActiveBackend;
                Func<Vm, Slot[], object> fn;
                if (backend == JitBackend.Thumb2)
                {
                    var rm = BuildRegMethod(m, insns, stackIn, localTypes, reachable, isTarget, isBackTarget);
                    if (rm == null) fn = null;
                    else
                    {
                        var t2 = Thumb2Jit.Compile(rm);
                        IntPtr entry = t2 != null ? NativeThumb2Bridge.Upload(t2.Code) : IntPtr.Zero;
                        if (entry != IntPtr.Zero)
                        {
                            var capturedRm = rm;
                            fn = (vm, slots) => NativeThumb2Bridge.Execute(entry, capturedRm, vm, slots);
                            Interlocked.Increment(ref _thumb2CompiledCount);
                        }
                        else
                        {
                            var capturedRm = rm;
                            fn = (vm, slots) => RunRegisterIr(capturedRm, vm, slots);
                            Interlocked.Increment(ref _regCompiledCount);
                        }
                    }
                }
                else if (backend == JitBackend.ExpressionTree)
                {
                    fn = BuildExpression(m, insns, stackIn, localTypes, reachable, isTarget, isBackTarget);
                    if (fn != null) Interlocked.Increment(ref _exprCompiledCount);
                }
                else
                {
                    fn = BuildRegisterIr(m, insns, stackIn, localTypes, reachable, isTarget, isBackTarget);
                    if (fn != null) Interlocked.Increment(ref _regCompiledCount);
                }

                if (fn == null)
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _failedCount);
                    Interlocked.Increment(ref _rejectCounts[6]);
                    return null;
                }

                Volatile.Write(ref m.JitCompiled, fn);
                Interlocked.Increment(ref _compiledCount);
                return fn;
            }
            catch (PlatformNotSupportedException)
            {
                Volatile.Write(ref m.JitState, -1);
                Interlocked.Increment(ref _failedCount);
                Interlocked.Increment(ref _rejectCounts[6]);
                return null;
            }
            catch (NotSupportedException)
            {
                Volatile.Write(ref m.JitState, -1);
                Interlocked.Increment(ref _failedCount);
                Interlocked.Increment(ref _rejectCounts[6]);
                return null;
            }
            catch (Exception)
            {
                Volatile.Write(ref m.JitState, -1);
                Interlocked.Increment(ref _failedCount);
                Interlocked.Increment(ref _rejectCounts[6]);
                return null;
            }
        }

        private static bool IsEligible(JMethod m)
        {
            if (m == null || m.Code == null || m.Code.Length == 0) return false;
            if (m.IsSynchronized) return false;
            if (m.Name == "<clinit>") return false;
            if (m.Handlers != null && m.Handlers.Length > 0) return false;
            return true;
        }

        private static bool ScanTargets(Exec.DecodedInsn[] insns, bool[] isTarget, bool[] isBackTarget,
            out bool hasLoop, out int callCount, bool allowGraphicsCalls = false)
        {
            hasLoop = false;
            callCount = 0;
            for (int i = 0; i < insns.Length; i++)
            {
                int op = insns[i].Op;
                switch (op)
                {
                    case 93:  // dup2_x1
                    case 94:  // dup2_x2
                    case 168: // jsr
                    case 169: // ret
                    case 186: // invokedynamic
                    case 187: // new
                    case 191: // athrow
                    case 194: // monitorenter
                    case 195: // monitorexit
                    case 197: // multianewarray
                    case 201: // jsr_w
                        LastScanReject = "op" + op;
                        return false;
                }

                if ((op >= 153 && op <= 167) || op == 198 || op == 199 || op == 200
                    || op == Exec.OP_IINC_GOTO
                    || (op >= Exec.OP_LOAD_IFZ_BASE && op <= Exec.OP_LOAD_IFZ_BASE + 5)
                    || (op >= Exec.OP_LOAD_ICONST_IF_BASE && op <= Exec.OP_LOAD_ICONST_IF_BASE + 5)
                    || (op >= Exec.OP_LOAD_LOAD_IF_BASE && op <= Exec.OP_LOAD_LOAD_IF_BASE + 5))
                {
                    int t = insns[i].Target;
                    if (t < 0 || t >= insns.Length) return false;
                    isTarget[t] = true;
                    if (t <= i) { isBackTarget[t] = true; hasLoop = true; }
                }
                else if (op == 170 || op == 171)
                {
                    var sw = (Exec.SwitchData)insns[i].Obj;
                    if (sw.DefaultTarget < 0 || sw.DefaultTarget >= insns.Length) return false;
                    isTarget[sw.DefaultTarget] = true;
                    if (sw.DefaultTarget <= i) { isBackTarget[sw.DefaultTarget] = true; hasLoop = true; }
                    for (int k = 0; k < sw.Targets.Length; k++)
                    {
                        int t = sw.Targets[k];
                        if (t < 0 || t >= insns.Length) return false;
                        isTarget[t] = true;
                        if (t <= i) { isBackTarget[t] = true; hasLoop = true; }
                    }
                }
                else if (op == 182 || op == 183 || op == 184 || op == 185)
                {
                    callCount++;
                    var mr = (Exec.MemberRef)insns[i].Obj;
                    if (mr != null)
                    {
                        if (op == 183 && mr.Name == "<init>") { LastScanReject = "init"; return false; }
                        // Managed backends dispatch host graphics calls directly; only the native
                        // Thumb-2 backend pays a managed callback per call, so keep it conservative.
                        if (!allowGraphicsCalls && op == 182 && mr.Owner == "javax/microedition/lcdui/Graphics")
                        { LastScanReject = "Graphics"; return false; }
                    }
                }
            }
            return true;
        }

        // ---------- Type inference (shared by both backends) ----------

        private static bool InferTypes(
            JMethod m,
            Exec.DecodedInsn[] insns,
            out JType[][] stackIn,
            out JType[] localTypes,
            out bool[] reachable)
        {
            int n = insns.Length;
            stackIn = new JType[n][];
            reachable = new bool[n];
            localTypes = new JType[Math.Max(1, m.MaxLocals)];

            int li = 0;
            if (!m.IsStatic)
            {
                if (li >= localTypes.Length) return false;
                localTypes[li++] = JType.Obj;
            }
            if (m.Params != null)
            {
                for (int p = 0; p < m.Params.Length; p++)
                {
                    var pt = TypeFromDesc(m.Params[p]);
                    if (li >= localTypes.Length) return false;
                    localTypes[li++] = pt;
                    if (IsCat2(pt)) li++;
                }
            }

            var worklist = new Queue<int>();
            stackIn[0] = new JType[0];
            reachable[0] = true;
            worklist.Enqueue(0);

            var stack = new List<JType>(Math.Max(8, m.MaxStack + 4));

            while (worklist.Count > 0)
            {
                int i = worklist.Dequeue();
                var curIn = stackIn[i];
                stack.Clear();
                for (int k = 0; k < curIn.Length; k++) stack.Add(curIn[k]);

                var insn = insns[i];
                int op = insn.Op;
                bool fallsThrough = true;
                int branchTarget = -1;
                Exec.SwitchData switchData = null;

                switch (op)
                {
                    case Exec.OP_ICONST_STORE:
                        if (!AssignLocal(localTypes, insn.Arg1, JType.Int)) return false;
                        break;
                    case Exec.OP_LOAD_STORE:
                    {
                        var lt = GetLocal(localTypes, insn.Arg2);
                        if (lt == JType.None || lt == JType.Conflict) return false;
                        if (!AssignLocal(localTypes, insn.Arg1, lt)) return false;
                        break;
                    }
                    case Exec.OP_LOAD_ICONST_IADD:
                    case Exec.OP_LOAD_ICONST_ISUB:
                    case Exec.OP_LOAD_ICONST_IMUL:
                    case Exec.OP_LOAD_ICONST_ISHL:
                    case Exec.OP_LOAD_ICONST_ISHR:
                    case Exec.OP_LOAD_ICONST_IUSHR:
                    case Exec.OP_LOAD_ICONST_IAND:
                        if (!ExpectLocalInt(localTypes, insn.Arg1)) return false;
                        stack.Add(JType.Int);
                        break;
                    case Exec.OP_LOAD_LOAD_IADD:
                    case Exec.OP_LOAD_LOAD_ISUB:
                    case Exec.OP_LOAD_LOAD_IMUL:
                        if (!ExpectLocalInt(localTypes, insn.Arg1) || !ExpectLocalInt(localTypes, insn.Arg2)) return false;
                        stack.Add(JType.Int);
                        break;
                    case Exec.OP_LOAD_LOAD_IALOAD:
                    case Exec.OP_LOAD_LOAD_BALOAD:
                    case Exec.OP_LOAD_LOAD_SALOAD:
                        if (!ExpectLocalObj(localTypes, insn.Arg1) || !ExpectLocalInt(localTypes, insn.Arg2)) return false;
                        stack.Add(JType.Int);
                        break;
                    case Exec.OP_LOAD_LOAD_AALOAD:
                        if (!ExpectLocalObj(localTypes, insn.Arg1) || !ExpectLocalInt(localTypes, insn.Arg2)) return false;
                        stack.Add(JType.Obj);
                        break;
                    case Exec.OP_ALOAD0_GETFIELD:
                    {
                        if (!ExpectLocalObj(localTypes, 0)) return false;
                        stack.Add(TypeFromDesc(((Exec.FieldRef)insn.Obj).Desc));
                        break;
                    }
                    case Exec.OP_IINC_GOTO:
                        if (!ExpectLocalInt(localTypes, insn.Arg1)) return false;
                        fallsThrough = false;
                        branchTarget = insn.Target;
                        break;
                    case Exec.OP_LOAD_IFZ_BASE:
                    case Exec.OP_LOAD_IFZ_BASE + 1:
                    case Exec.OP_LOAD_IFZ_BASE + 2:
                    case Exec.OP_LOAD_IFZ_BASE + 3:
                    case Exec.OP_LOAD_IFZ_BASE + 4:
                    case Exec.OP_LOAD_IFZ_BASE + 5:
                    case Exec.OP_LOAD_ICONST_IF_BASE:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 1:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 2:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 3:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 4:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 5:
                        if (!ExpectLocalInt(localTypes, insn.Arg1)) return false;
                        branchTarget = insn.Target;
                        break;
                    case Exec.OP_LOAD_LOAD_IF_BASE:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 1:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 2:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 3:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 4:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 5:
                        if (!ExpectLocalInt(localTypes, insn.Arg1) || !ExpectLocalInt(localTypes, insn.Arg2)) return false;
                        branchTarget = insn.Target;
                        break;
                    case Exec.OP_ICONST: stack.Add(JType.Int); break;
                    case Exec.OP_LOAD:
                    {
                        var lt = GetLocal(localTypes, insn.Arg1);
                        if (lt == JType.None || lt == JType.Conflict) return false;
                        stack.Add(lt);
                        break;
                    }
                    case Exec.OP_STORE:
                        if (stack.Count < 1) return false;
                        if (!AssignLocal(localTypes, insn.Arg1, Pop(stack))) return false;
                        break;
                    case Exec.OP_LDC:
                    {
                        object v = insn.Obj;
                        if (v is int) stack.Add(JType.Int);
                        else if (v is long) stack.Add(JType.Long);
                        else if (v is float) stack.Add(JType.Float);
                        else if (v is double) stack.Add(JType.Double);
                        else stack.Add(v == null ? JType.Null : JType.Obj);
                        break;
                    }
                    case 0: break;
                    case 1: stack.Add(JType.Null); break;
                    case 9: case 10: stack.Add(JType.Long); break;
                    case 11: case 12: case 13: stack.Add(JType.Float); break;
                    case 14: case 15: stack.Add(JType.Double); break;
                    case 46: case 51: case 52: case 53:
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Int); break;
                    case 47: if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Long); break;
                    case 48: if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Float); break;
                    case 49: if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Double); break;
                    case 50: if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Obj); break;
                    case 79: case 80: case 81: case 82: case 83: case 84: case 85: case 86:
                        if (stack.Count < 3) return false; Pop(stack); Pop(stack); Pop(stack); break;
                    case 87: if (stack.Count < 1) return false; Pop(stack); break;
                    case 88:
                    {
                        if (stack.Count < 1) return false;
                        var v1 = Pop(stack);
                        if (!IsCat2(v1)) { if (stack.Count < 1) return false; Pop(stack); }
                        break;
                    }
                    case 89: if (stack.Count < 1) return false; stack.Add(stack[stack.Count - 1]); break;
                    case 90:
                    {
                        if (stack.Count < 2) return false;
                        var v1 = Pop(stack); var v2 = Pop(stack);
                        stack.Add(v1); stack.Add(v2); stack.Add(v1);
                        break;
                    }
                    case 91:
                    {
                        if (stack.Count < 2) return false;
                        var v1 = Pop(stack); var v2 = Pop(stack);
                        if (IsCat2(v2)) { stack.Add(v1); stack.Add(v2); stack.Add(v1); }
                        else { if (stack.Count < 1) return false; var v3 = Pop(stack); stack.Add(v1); stack.Add(v3); stack.Add(v2); stack.Add(v1); }
                        break;
                    }
                    case 92:
                    {
                        if (stack.Count < 1) return false;
                        var v1 = Pop(stack);
                        if (IsCat2(v1)) { stack.Add(v1); stack.Add(v1); }
                        else { if (stack.Count < 1) return false; var v2 = Pop(stack); stack.Add(v2); stack.Add(v1); stack.Add(v2); stack.Add(v1); }
                        break;
                    }
                    case 95:
                    {
                        if (stack.Count < 2) return false;
                        var v1 = Pop(stack); var v2 = Pop(stack);
                        stack.Add(v1); stack.Add(v2);
                        break;
                    }
                    case 96: case 100: case 104: case 108: case 112:
                    case 120: case 122: case 124:
                    case 126: case 128: case 130:
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Int); break;
                    case 97: case 101: case 105: case 109: case 113:
                    case 121: case 123: case 125:
                    case 127: case 129: case 131:
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Long); break;
                    case 98: case 102: case 106: case 110: case 114:
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Float); break;
                    case 99: case 103: case 107: case 111: case 115:
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Double); break;
                    case 116: if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Int); break;
                    case 117: if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Long); break;
                    case 118: if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Float); break;
                    case 119: if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Double); break;
                    case 132: if (!ExpectLocalInt(localTypes, insn.Arg1)) return false; break;
                    case 133: case 140: case 143: if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Long); break;
                    case 134: case 137: case 144: if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Float); break;
                    case 135: case 138: case 141: if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Double); break;
                    case 136: case 139: case 142: case 145: case 146: case 147:
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Int); break;
                    case 148: case 149: case 150: case 151: case 152:
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Int); break;
                    case 153: case 154: case 155: case 156: case 157: case 158:
                    case 198: case 199:
                        if (stack.Count < 1) return false; Pop(stack); branchTarget = insn.Target; break;
                    case 159: case 160: case 161: case 162: case 163: case 164:
                    case 165: case 166:
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); branchTarget = insn.Target; break;
                    case 167: case 200:
                        fallsThrough = false; branchTarget = insn.Target; break;
                    case 170: case 171:
                        if (stack.Count < 1) return false; Pop(stack); fallsThrough = false; switchData = (Exec.SwitchData)insn.Obj; break;
                    case 172: case 173: case 174: case 175: case 176:
                        if (stack.Count < 1) return false; Pop(stack); fallsThrough = false; break;
                    case 177:
                        fallsThrough = false; break;
                    case 178:
                        stack.Add(TypeFromDesc(((Exec.FieldRef)insn.Obj).Desc)); break;
                    case 179:
                        if (stack.Count < 1) return false; Pop(stack); break;
                    case 180:
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(TypeFromDesc(((Exec.FieldRef)insn.Obj).Desc)); break;
                    case 181:
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); break;
                    case 182: case 183: case 184: case 185:
                    {
                        var mr = (Exec.MemberRef)insn.Obj;
                        int nArgs = mr.Params.Length;
                        if (stack.Count < nArgs) return false;
                        for (int a = 0; a < nArgs; a++) Pop(stack);
                        if (op != 184) { if (stack.Count < 1) return false; Pop(stack); }
                        if (!mr.ReturnsVoid)
                            stack.Add(TypeFromDesc(mr.Desc.Substring(mr.Desc.IndexOf(')') + 1)));
                        break;
                    }
                    case 188: case 189:
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Obj); break;
                    case 190:
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Int); break;
                    case 192:
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Obj); break;
                    case 193:
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Int); break;
                    default:
                        return false;
                }

                if (fallsThrough)
                {
                    if (i + 1 >= n) return false;
                    if (!MergeSucc(i + 1, stack, stackIn, reachable, worklist)) return false;
                }
                if (branchTarget >= 0 && !MergeSucc(branchTarget, stack, stackIn, reachable, worklist)) return false;
                if (switchData != null)
                {
                    if (!MergeSucc(switchData.DefaultTarget, stack, stackIn, reachable, worklist)) return false;
                    for (int k = 0; k < switchData.Targets.Length; k++)
                        if (!MergeSucc(switchData.Targets[k], stack, stackIn, reachable, worklist)) return false;
                }
            }

            return true;
        }

        private static bool MergeSucc(int target, List<JType> outStack, JType[][] stackIn, bool[] reachable, Queue<int> worklist)
        {
            if (!reachable[target])
            {
                reachable[target] = true;
                stackIn[target] = outStack.ToArray();
                worklist.Enqueue(target);
                return true;
            }
            var existing = stackIn[target];
            if (existing.Length != outStack.Count) return false;
            bool changed = false;
            for (int k = 0; k < existing.Length; k++)
            {
                var merged = MergeType(existing[k], outStack[k]);
                if (merged == JType.Conflict) return false;
                if (merged != existing[k]) { existing[k] = merged; changed = true; }
            }
            if (changed) worklist.Enqueue(target);
            return true;
        }

        private static JType Pop(List<JType> stack)
        {
            int idx = stack.Count - 1;
            var t = stack[idx];
            stack.RemoveAt(idx);
            return t;
        }

        private static JType GetLocal(JType[] localTypes, int idx)
        {
            if (idx < 0 || idx >= localTypes.Length) return JType.Conflict;
            return localTypes[idx];
        }

        private static bool AssignLocal(JType[] localTypes, int idx, JType t)
        {
            if (idx < 0 || idx >= localTypes.Length) return false;
            var merged = MergeType(localTypes[idx], t);
            if (merged == JType.Conflict) return false;
            localTypes[idx] = merged;
            return true;
        }

        private static bool ExpectLocalInt(JType[] localTypes, int idx) { return GetLocal(localTypes, idx) == JType.Int; }
        private static bool ExpectLocalObj(JType[] localTypes, int idx) { var t = GetLocal(localTypes, idx); return t == JType.Obj || t == JType.Null; }

        // =====================================================================
        // Backend 1: Typed Register-Based Compiled IR (UWP / ARM32 default)
        // Zero Slot struct copying, zero .T tag checks, zero operand stack sp.
        // =====================================================================

        internal const byte
            R_NOP = 0,
            R_MOV_I = 1, R_MOV_L = 2, R_MOV_F = 3, R_MOV_D = 4, R_MOV_O = 5,
            R_CONST_I = 6, R_CONST_L = 7, R_CONST_F = 8, R_CONST_D = 9, R_CONST_O = 10,
            R_IADD = 11, R_ISUB = 12, R_IMUL = 13, R_IDIV = 14, R_IREM = 15,
            R_IAND = 16, R_IOR = 17, R_IXOR = 18, R_ISHL = 19, R_ISHR = 20, R_IUSHR = 21,
            R_IADDC = 22, R_ISUBC = 23, R_IMULC = 24, R_IANDC = 25, R_ISHLC = 26, R_ISHRC = 27, R_IUSHRC = 28,
            R_IINC = 29, R_IINC_GOTO = 30,
            R_LADD = 31, R_LSUB = 32, R_LMUL = 33, R_LDIV = 34, R_LREM = 35,
            R_LAND = 36, R_LOR = 37, R_LXOR = 38, R_LSHL = 39, R_LSHR = 40, R_LUSHR = 41,
            R_FADD = 42, R_FSUB = 43, R_FMUL = 44, R_FDIV = 45, R_FREM = 46,
            R_DADD = 47, R_DSUB = 48, R_DMUL = 49, R_DDIV = 50, R_DREM = 51,
            R_INEG = 52, R_LNEG = 53, R_FNEG = 54, R_DNEG = 55,
            R_I2L = 56, R_I2F = 57, R_I2D = 58, R_L2I = 59, R_L2F = 60, R_L2D = 61,
            R_F2I = 62, R_F2L = 63, R_F2D = 64, R_D2I = 65, R_D2L = 66, R_D2F = 67,
            R_I2B = 68, R_I2C = 69, R_I2S = 70,
            R_LCMP = 71, R_FCMPL = 72, R_FCMPG = 73, R_DCMPL = 74, R_DCMPG = 75,
            R_IALOAD = 76, R_LALOAD = 77, R_FALOAD = 78, R_DALOAD = 79, R_AALOAD = 80, R_BALOAD = 81, R_CALOAD = 82, R_SALOAD = 83,
            R_IASTORE = 84, R_LASTORE = 85, R_FASTORE = 86, R_DASTORE = 87, R_AASTORE = 88, R_BASTORE = 89, R_CASTORE = 90, R_SASTORE = 91,
            R_ARRAYLEN = 92, R_NEWARRAY = 93, R_ANEWARRAY = 94, R_CHECKCAST = 95, R_INSTANCEOF = 96,
            R_GOTO = 97,
            R_IFZ_BASE = 98,      // 98..103
            R_IFICMP_BASE = 104,  // 104..109
            R_IFICMPC_BASE = 110, // 110..115
            R_IFACMPEQ = 116, R_IFACMPNE = 117, R_IFNULL = 118, R_IFNONNULL = 119,
            R_TABLESWITCH = 120, R_LOOKUPSWITCH = 121,
            R_RET_I = 122, R_RET_L = 123, R_RET_F = 124, R_RET_D = 125, R_RET_O = 126, R_RET_V = 127,
            R_GETSTATIC = 128, R_PUTSTATIC = 129, R_GETFIELD = 130, R_PUTFIELD = 131,
            R_INVOKE = 132,
            R_CHKSTOP = 133,
            R_IINC_IF_BASE = 134,     // 134..139: ir[D] += B; if (ir[D] <op> Imm2) ip = Imm
            R_IINC_IF_REG_BASE = 140, // 140..145: ir[D] += B; if (ir[D] <op> ir[A]) ip = Imm
            R_IMAC = 146, R_IMACK = 147, R_IMULKADD = 148, R_IMULKADDK = 149; // superinstructions (see FuseSuperinstructions)

        public struct RegInsn
        {
            public byte Op;
            public byte Flags; // e.g. return/value type or invoke op offset
            public short D;
            public short A;
            public short B;
            public int Imm;
            public int Imm2;
            public object Obj;
        }

        public sealed class RegInvokeInfo
        {
            public int ByteOp;
            public Exec.MemberRef Mr;
            public int RecvReg;
            public int[] ArgRegs;
            public JType[] ArgTypes;
            public JType RetType;
        }

        public sealed class RegSwitchInfo
        {
            public int Low;
            public int DefaultTarget;
            public int[] Keys;
            public int[] Targets;
        }

        public sealed class RegMethod
        {
            public JMethod Method;
            public RegInsn[] Code;
            public int IntCount, LongCount, FloatCount, DoubleCount, ObjCount;
            public int[] ParamLocalIdx;
            public int[] ParamRegIdx;
            public JType[] ParamTypes;
            public long[] LongConsts;
            public float[] FloatConsts;
            public double[] DoubleConsts;
        }

        [ThreadStatic] private static Stack<int[]> _irPool;
        [ThreadStatic] private static Stack<long[]> _lrPool;
        [ThreadStatic] private static Stack<float[]> _frPool;
        [ThreadStatic] private static Stack<double[]> _drPool;
        [ThreadStatic] private static Stack<object[]> _orPool;

        internal static int[] RentI(int n)
        {
            if (n == 0) return null;
            var p = _irPool;
            if (p != null && p.Count > 0) { var a = p.Pop(); if (a.Length >= n) return a; }
            return new int[Math.Max(8, n)];
        }
        internal static void ReturnI(int[] a)
        {
            if (a == null) return;
            var p = _irPool ?? (_irPool = new Stack<int[]>(16));
            if (p.Count < 32) p.Push(a);
        }
        internal static long[] RentL(int n)
        {
            if (n == 0) return null;
            var p = _lrPool;
            if (p != null && p.Count > 0) { var a = p.Pop(); if (a.Length >= n) return a; }
            return new long[Math.Max(4, n)];
        }
        internal static void ReturnL(long[] a)
        {
            if (a == null) return;
            var p = _lrPool ?? (_lrPool = new Stack<long[]>(8));
            if (p.Count < 16) p.Push(a);
        }
        internal static float[] RentF(int n)
        {
            if (n == 0) return null;
            var p = _frPool;
            if (p != null && p.Count > 0) { var a = p.Pop(); if (a.Length >= n) return a; }
            return new float[Math.Max(4, n)];
        }
        internal static void ReturnF(float[] a)
        {
            if (a == null) return;
            var p = _frPool ?? (_frPool = new Stack<float[]>(8));
            if (p.Count < 16) p.Push(a);
        }
        internal static double[] RentD(int n)
        {
            if (n == 0) return null;
            var p = _drPool;
            if (p != null && p.Count > 0) { var a = p.Pop(); if (a.Length >= n) return a; }
            return new double[Math.Max(4, n)];
        }
        internal static void ReturnD(double[] a)
        {
            if (a == null) return;
            var p = _drPool ?? (_drPool = new Stack<double[]>(8));
            if (p.Count < 16) p.Push(a);
        }
        internal static object[] RentO(int n)
        {
            if (n == 0) return null;
            var p = _orPool;
            if (p != null && p.Count > 0) { var a = p.Pop(); if (a.Length >= n) return a; }
            return new object[Math.Max(4, n)];
        }
        internal static void ReturnO(object[] a, int clearLen)
        {
            if (a == null) return;
            Array.Clear(a, 0, Math.Min(a.Length, clearLen));
            var p = _orPool ?? (_orPool = new Stack<object[]>(16));
            if (p.Count < 32) p.Push(a);
        }

        private sealed class RegAllocator
        {
            public int ICount, LCount, FCount, DCount, OCount;
            private readonly Dictionary<int, int> _stackRegs = new Dictionary<int, int>();

            public int AllocLocal(JType t)
            {
                switch (t)
                {
                    case JType.Int: return ICount++;
                    case JType.Long: return LCount++;
                    case JType.Float: return FCount++;
                    case JType.Double: return DCount++;
                    default: return OCount++;
                }
            }

            public int StackReg(int depth, JType t)
            {
                if (t == JType.Null) t = JType.Obj;
                int key = (depth << 4) | (byte)t;
                int r;
                if (!_stackRegs.TryGetValue(key, out r))
                {
                    r = AllocLocal(t);
                    _stackRegs[key] = r;
                }
                return r;
            }
        }

        public static Thumb2CompiledMethod CompileThumb2(JMethod m)
        {
            var rm = CompileToRegMethod(m);
            return rm != null ? Thumb2Jit.Compile(rm) : null;
        }

        internal static RegMethod CompileToRegMethod(JMethod m)
        {
            if (!IsEligible(m)) return null;
            var dm = (Exec.DecodedMethod)Volatile.Read(ref m.DecodedCode) ?? Exec.GetOrDecode(m);
            var insns = dm.Insns;
            if (insns == null || insns.Length == 0 || insns.Length > 2000) return null;
            var isTarget = new bool[insns.Length];
            var isBackTarget = new bool[insns.Length];
            bool hasLoop;
            int callCount;
            if (!ScanTargets(insns, isTarget, isBackTarget, out hasLoop, out callCount)) return null;
            JType[][] stackIn;
            JType[] localTypes;
            bool[] reachable;
            if (!InferTypes(m, insns, out stackIn, out localTypes, out reachable)) return null;
            return BuildRegMethod(m, insns, stackIn, localTypes, reachable, isTarget, isBackTarget);
        }

        private static Func<Vm, Slot[], object> BuildRegisterIr(
            JMethod m,
            Exec.DecodedInsn[] insns,
            JType[][] stackIn,
            JType[] localTypes,
            bool[] reachable,
            bool[] isTarget,
            bool[] isBackTarget)
        {
            var rm = BuildRegMethod(m, insns, stackIn, localTypes, reachable, isTarget, isBackTarget);
            if (rm == null) return null;
            return MakeTieredRegisterIr(m, rm);
        }

        // Tier 0 entry: runs the baseline RegisterIR and counts invocations. Once the count reaches
        // Tier1Threshold, the method is re-optimized (OptimizeTier1) and m.JitCompiled is swapped, so
        // the next call from Exec goes straight to the optimized code. The swap is attempted once.
        private sealed class RegTierState
        {
            public int Calls;
            public int Tried;
        }

        private static Func<Vm, Slot[], object> MakeTieredRegisterIr(JMethod m, RegMethod rm)
        {
            var st = new RegTierState();
            return (vm, slots) =>
            {
                if (st.Tried == 0 && Tier1Enabled && Tier1Threshold > 0 && ++st.Calls >= Tier1Threshold)
                {
                    st.Tried = 1;
                    TierUpRegisterIr(m, rm);
                }
                return RunRegisterIr(rm, vm, slots);
            };
        }

        private static void TierUpRegisterIr(JMethod m, RegMethod rm)
        {
            RegMethod opt = OptimizeTier1(rm);
            if (opt == null) return;
            Func<Vm, Slot[], object> fn = (vm, slots) => RunRegisterIr(opt, vm, slots);
            Volatile.Write(ref m.JitCompiled, fn);
            Interlocked.Increment(ref _tier1CompiledCount);
        }

        private static RegMethod BuildRegMethod(
            JMethod m,
            Exec.DecodedInsn[] insns,
            JType[][] stackIn,
            JType[] localTypes,
            bool[] reachable,
            bool[] isTarget,
            bool[] isBackTarget)
        {
            var alloc = new RegAllocator();
            var localReg = new int[localTypes.Length];
            for (int i = 0; i < localTypes.Length; i++)
            {
                var lt = localTypes[i];
                if (lt == JType.None) { localReg[i] = -1; continue; }
                if (lt == JType.Null) lt = JType.Obj;
                localReg[i] = alloc.AllocLocal(lt);
            }
            int localICount = alloc.ICount, localLCount = alloc.LCount, localFCount = alloc.FCount, localDCount = alloc.DCount, localOCount = alloc.OCount;

            // Collect parameter mapping for fast entry copy.
            var pLocal = new List<int>();
            var pReg = new List<int>();
            var pType = new List<JType>();
            int li = 0;
            if (!m.IsStatic)
            {
                if (localReg[li] >= 0) { pLocal.Add(li); pReg.Add(localReg[li]); pType.Add(JType.Obj); }
                li++;
            }
            if (m.Params != null)
            {
                for (int p = 0; p < m.Params.Length; p++)
                {
                    var pt = TypeFromDesc(m.Params[p]);
                    if (localReg[li] >= 0) { pLocal.Add(li); pReg.Add(localReg[li]); pType.Add(pt); }
                    li++;
                    if (IsCat2(pt)) li++;
                }
            }

            var lConsts = new List<long>();
            var fConsts = new List<float>();
            var dConsts = new List<double>();
            var outCode = new List<RegInsn>(insns.Length + 8);
            var insnMap = new int[insns.Length];
            var branchFixups = new List<int>();
            var switchFixups = new List<RegSwitchInfo>();
            var stack = new List<JType>(Math.Max(8, m.MaxStack + 4));

            for (int i = 0; i < insns.Length; i++)
            {
                insnMap[i] = outCode.Count;
                if (!reachable[i]) continue;

                stack.Clear();
                var curIn = stackIn[i];
                for (int k = 0; k < curIn.Length; k++) stack.Add(curIn[k]);

                var insn = insns[i];
                int op = insn.Op;

                switch (op)
                {
                    case Exec.OP_ICONST_STORE:
                        outCode.Add(new RegInsn { Op = R_CONST_I, D = (short)localReg[insn.Arg1], Imm = insn.Arg2 });
                        break;
                    case Exec.OP_LOAD_STORE:
                    {
                        var lt = localTypes[insn.Arg2];
                        outCode.Add(new RegInsn { Op = MovOp(lt), D = (short)localReg[insn.Arg1], A = (short)localReg[insn.Arg2] });
                        break;
                    }
                    case Exec.OP_LOAD_ICONST_IADD:
                    case Exec.OP_LOAD_ICONST_ISUB:
                    case Exec.OP_LOAD_ICONST_IMUL:
                    case Exec.OP_LOAD_ICONST_ISHL:
                    case Exec.OP_LOAD_ICONST_ISHR:
                    case Exec.OP_LOAD_ICONST_IUSHR:
                    case Exec.OP_LOAD_ICONST_IAND:
                    {
                        byte rop = op == Exec.OP_LOAD_ICONST_IADD ? R_IADDC :
                                   op == Exec.OP_LOAD_ICONST_ISUB ? R_ISUBC :
                                   op == Exec.OP_LOAD_ICONST_IMUL ? R_IMULC :
                                   op == Exec.OP_LOAD_ICONST_ISHL ? R_ISHLC :
                                   op == Exec.OP_LOAD_ICONST_ISHR ? R_ISHRC :
                                   op == Exec.OP_LOAD_ICONST_IUSHR ? R_IUSHRC : R_IANDC;
                        int d = alloc.StackReg(stack.Count, JType.Int);
                        outCode.Add(new RegInsn { Op = rop, D = (short)d, A = (short)localReg[insn.Arg1], Imm = insn.Arg2 });
                        break;
                    }
                    case Exec.OP_LOAD_LOAD_IADD:
                    case Exec.OP_LOAD_LOAD_ISUB:
                    case Exec.OP_LOAD_LOAD_IMUL:
                    {
                        byte rop = op == Exec.OP_LOAD_LOAD_IADD ? R_IADD : op == Exec.OP_LOAD_LOAD_ISUB ? R_ISUB : R_IMUL;
                        int d = alloc.StackReg(stack.Count, JType.Int);
                        outCode.Add(new RegInsn { Op = rop, D = (short)d, A = (short)localReg[insn.Arg1], B = (short)localReg[insn.Arg2] });
                        break;
                    }
                    case Exec.OP_LOAD_LOAD_IALOAD:
                    case Exec.OP_LOAD_LOAD_BALOAD:
                    case Exec.OP_LOAD_LOAD_SALOAD:
                    case Exec.OP_LOAD_LOAD_AALOAD:
                    {
                        byte rop = op == Exec.OP_LOAD_LOAD_IALOAD ? R_IALOAD :
                                   op == Exec.OP_LOAD_LOAD_BALOAD ? R_BALOAD :
                                   op == Exec.OP_LOAD_LOAD_SALOAD ? R_SALOAD : R_AALOAD;
                        var dt = op == Exec.OP_LOAD_LOAD_AALOAD ? JType.Obj : JType.Int;
                        int d = alloc.StackReg(stack.Count, dt);
                        outCode.Add(new RegInsn { Op = rop, D = (short)d, A = (short)localReg[insn.Arg1], B = (short)localReg[insn.Arg2] });
                        break;
                    }
                    case Exec.OP_ALOAD0_GETFIELD:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        var ft = TypeFromDesc(fr.Desc);
                        int d = alloc.StackReg(stack.Count, ft);
                        outCode.Add(new RegInsn { Op = R_GETFIELD, Flags = (byte)ft, D = (short)d, A = (short)localReg[0], Obj = fr });
                        break;
                    }
                    case Exec.OP_IINC_GOTO:
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = R_IINC_GOTO, D = (short)localReg[insn.Arg1], A = (short)insn.Arg2, Imm = insn.Target });
                        break;
                    case Exec.OP_LOAD_IFZ_BASE:
                    case Exec.OP_LOAD_IFZ_BASE + 1:
                    case Exec.OP_LOAD_IFZ_BASE + 2:
                    case Exec.OP_LOAD_IFZ_BASE + 3:
                    case Exec.OP_LOAD_IFZ_BASE + 4:
                    case Exec.OP_LOAD_IFZ_BASE + 5:
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = (byte)(R_IFZ_BASE + (op - Exec.OP_LOAD_IFZ_BASE)), A = (short)localReg[insn.Arg1], Imm = insn.Target });
                        break;
                    case Exec.OP_LOAD_ICONST_IF_BASE:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 1:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 2:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 3:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 4:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 5:
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = (byte)(R_IFICMPC_BASE + (op - Exec.OP_LOAD_ICONST_IF_BASE)), A = (short)localReg[insn.Arg1], B = (short)0, Imm = insn.Target, Imm2 = insn.Arg2 });
                        break;
                    case Exec.OP_LOAD_LOAD_IF_BASE:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 1:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 2:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 3:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 4:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 5:
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = (byte)(R_IFICMP_BASE + (op - Exec.OP_LOAD_LOAD_IF_BASE)), A = (short)localReg[insn.Arg1], B = (short)localReg[insn.Arg2], Imm = insn.Target });
                        break;
                    case Exec.OP_ICONST:
                        outCode.Add(new RegInsn { Op = R_CONST_I, D = (short)alloc.StackReg(stack.Count, JType.Int), Imm = insn.Arg1 });
                        break;
                    case Exec.OP_LOAD:
                    {
                        var lt = localTypes[insn.Arg1];
                        int d = alloc.StackReg(stack.Count, lt);
                        outCode.Add(new RegInsn { Op = MovOp(lt), D = (short)d, A = (short)localReg[insn.Arg1] });
                        break;
                    }
                    case Exec.OP_STORE:
                    {
                        JType vt;
                        int s = PopReg(alloc, stack, out vt);
                        outCode.Add(new RegInsn { Op = MovOp(localTypes[insn.Arg1]), D = (short)localReg[insn.Arg1], A = (short)s });
                        break;
                    }
                    case Exec.OP_LDC:
                    {
                        object v = insn.Obj;
                        if (v is int)
                            outCode.Add(new RegInsn { Op = R_CONST_I, D = (short)alloc.StackReg(stack.Count, JType.Int), Imm = (int)v });
                        else if (v is long)
                        {
                            int ci = lConsts.Count; lConsts.Add((long)v);
                            outCode.Add(new RegInsn { Op = R_CONST_L, D = (short)alloc.StackReg(stack.Count, JType.Long), Imm = ci });
                        }
                        else if (v is float)
                        {
                            int ci = fConsts.Count; fConsts.Add((float)v);
                            outCode.Add(new RegInsn { Op = R_CONST_F, D = (short)alloc.StackReg(stack.Count, JType.Float), Imm = ci });
                        }
                        else if (v is double)
                        {
                            int ci = dConsts.Count; dConsts.Add((double)v);
                            outCode.Add(new RegInsn { Op = R_CONST_D, D = (short)alloc.StackReg(stack.Count, JType.Double), Imm = ci });
                        }
                        else
                            outCode.Add(new RegInsn { Op = R_CONST_O, D = (short)alloc.StackReg(stack.Count, JType.Obj), Obj = v });
                        break;
                    }
                    case 0: break;
                    case 1:
                        outCode.Add(new RegInsn { Op = R_CONST_O, D = (short)alloc.StackReg(stack.Count, JType.Obj), Obj = null });
                        break;
                    case 9: case 10:
                    {
                        int ci = lConsts.Count; lConsts.Add((long)(op - 9));
                        outCode.Add(new RegInsn { Op = R_CONST_L, D = (short)alloc.StackReg(stack.Count, JType.Long), Imm = ci });
                        break;
                    }
                    case 11: case 12: case 13:
                    {
                        int ci = fConsts.Count; fConsts.Add((float)(op - 11));
                        outCode.Add(new RegInsn { Op = R_CONST_F, D = (short)alloc.StackReg(stack.Count, JType.Float), Imm = ci });
                        break;
                    }
                    case 14: case 15:
                    {
                        int ci = dConsts.Count; dConsts.Add((double)(op - 14));
                        outCode.Add(new RegInsn { Op = R_CONST_D, D = (short)alloc.StackReg(stack.Count, JType.Double), Imm = ci });
                        break;
                    }
                    case 46: case 47: case 48: case 49: case 50: case 51: case 52: case 53:
                    {
                        JType it, at;
                        int idxR = PopReg(alloc, stack, out it);
                        int arrR = PopReg(alloc, stack, out at);
                        var dt = op == 47 ? JType.Long : op == 48 ? JType.Float : op == 49 ? JType.Double : op == 50 ? JType.Obj : JType.Int;
                        byte rop = (byte)(R_IALOAD + (op - 46));
                        outCode.Add(new RegInsn { Op = rop, D = (short)alloc.StackReg(stack.Count, dt), A = (short)arrR, B = (short)idxR });
                        break;
                    }
                    case 79: case 80: case 81: case 82: case 83: case 84: case 85: case 86:
                    {
                        JType vt, it, at;
                        int valR = PopReg(alloc, stack, out vt);
                        int idxR = PopReg(alloc, stack, out it);
                        int arrR = PopReg(alloc, stack, out at);
                        byte rop = (byte)(R_IASTORE + (op - 79));
                        outCode.Add(new RegInsn { Op = rop, D = (short)valR, A = (short)arrR, B = (short)idxR });
                        break;
                    }
                    case 87: break;
                    case 88: break;
                    case 89:
                    {
                        var t1 = stack[stack.Count - 1];
                        int s1 = alloc.StackReg(stack.Count - 1, t1);
                        int d = alloc.StackReg(stack.Count, t1);
                        outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)d, A = (short)s1 });
                        break;
                    }
                    case 90:
                    case 91:
                    case 92:
                    case 95:
                    {
                        // Safe stack shuffle using fresh temp registers.
                        JType t1, t2;
                        int r1 = PopReg(alloc, stack, out t1);
                        int tmp1 = alloc.AllocLocal(t1);
                        outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)tmp1, A = (short)r1 });
                        if (op == 92 && IsCat2(t1))
                        {
                            int d1 = PushReg(alloc, stack, t1);
                            int d2 = PushReg(alloc, stack, t1);
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)d1, A = (short)tmp1 });
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)d2, A = (short)tmp1 });
                            break;
                        }
                        int r2 = PopReg(alloc, stack, out t2);
                        int tmp2 = alloc.AllocLocal(t2);
                        outCode.Add(new RegInsn { Op = MovOp(t2), D = (short)tmp2, A = (short)r2 });
                        if (op == 90 || (op == 91 && IsCat2(t2)))
                        {
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)PushReg(alloc, stack, t1), A = (short)tmp1 });
                            outCode.Add(new RegInsn { Op = MovOp(t2), D = (short)PushReg(alloc, stack, t2), A = (short)tmp2 });
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)PushReg(alloc, stack, t1), A = (short)tmp1 });
                        }
                        else if (op == 91)
                        {
                            JType t3;
                            int r3 = PopReg(alloc, stack, out t3);
                            int tmp3 = alloc.AllocLocal(t3);
                            outCode.Add(new RegInsn { Op = MovOp(t3), D = (short)tmp3, A = (short)r3 });
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)PushReg(alloc, stack, t1), A = (short)tmp1 });
                            outCode.Add(new RegInsn { Op = MovOp(t3), D = (short)PushReg(alloc, stack, t3), A = (short)tmp3 });
                            outCode.Add(new RegInsn { Op = MovOp(t2), D = (short)PushReg(alloc, stack, t2), A = (short)tmp2 });
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)PushReg(alloc, stack, t1), A = (short)tmp1 });
                        }
                        else if (op == 92)
                        {
                            outCode.Add(new RegInsn { Op = MovOp(t2), D = (short)PushReg(alloc, stack, t2), A = (short)tmp2 });
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)PushReg(alloc, stack, t1), A = (short)tmp1 });
                            outCode.Add(new RegInsn { Op = MovOp(t2), D = (short)PushReg(alloc, stack, t2), A = (short)tmp2 });
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)PushReg(alloc, stack, t1), A = (short)tmp1 });
                        }
                        else // swap
                        {
                            outCode.Add(new RegInsn { Op = MovOp(t1), D = (short)PushReg(alloc, stack, t1), A = (short)tmp1 });
                            outCode.Add(new RegInsn { Op = MovOp(t2), D = (short)PushReg(alloc, stack, t2), A = (short)tmp2 });
                        }
                        break;
                    }
                    case 96: case 100: case 104: case 108: case 112:
                    case 120: case 122: case 124:
                    case 126: case 128: case 130:
                    {
                        JType tb, ta;
                        int b = PopReg(alloc, stack, out tb);
                        int a = PopReg(alloc, stack, out ta);
                        byte rop = op == 96 ? R_IADD : op == 100 ? R_ISUB : op == 104 ? R_IMUL : op == 108 ? R_IDIV : op == 112 ? R_IREM :
                                   op == 120 ? R_ISHL : op == 122 ? R_ISHR : op == 124 ? R_IUSHR :
                                   op == 126 ? R_IAND : op == 128 ? R_IOR : R_IXOR;
                        outCode.Add(new RegInsn { Op = rop, D = (short)alloc.StackReg(stack.Count, JType.Int), A = (short)a, B = (short)b });
                        break;
                    }
                    case 97: case 101: case 105: case 109: case 113:
                    case 121: case 123: case 125:
                    case 127: case 129: case 131:
                    {
                        JType tb, ta;
                        int b = PopReg(alloc, stack, out tb);
                        int a = PopReg(alloc, stack, out ta);
                        byte rop = op == 97 ? R_LADD : op == 101 ? R_LSUB : op == 105 ? R_LMUL : op == 109 ? R_LDIV : op == 113 ? R_LREM :
                                   op == 121 ? R_LSHL : op == 123 ? R_LSHR : op == 125 ? R_LUSHR :
                                   op == 127 ? R_LAND : op == 129 ? R_LOR : R_LXOR;
                        outCode.Add(new RegInsn { Op = rop, D = (short)alloc.StackReg(stack.Count, JType.Long), A = (short)a, B = (short)b });
                        break;
                    }
                    case 98: case 102: case 106: case 110: case 114:
                    {
                        JType tb, ta;
                        int b = PopReg(alloc, stack, out tb);
                        int a = PopReg(alloc, stack, out ta);
                        byte rop = op == 98 ? R_FADD : op == 102 ? R_FSUB : op == 106 ? R_FMUL : op == 110 ? R_FDIV : R_FREM;
                        outCode.Add(new RegInsn { Op = rop, D = (short)alloc.StackReg(stack.Count, JType.Float), A = (short)a, B = (short)b });
                        break;
                    }
                    case 99: case 103: case 107: case 111: case 115:
                    {
                        JType tb, ta;
                        int b = PopReg(alloc, stack, out tb);
                        int a = PopReg(alloc, stack, out ta);
                        byte rop = op == 99 ? R_DADD : op == 103 ? R_DSUB : op == 107 ? R_DMUL : op == 111 ? R_DDIV : R_DREM;
                        outCode.Add(new RegInsn { Op = rop, D = (short)alloc.StackReg(stack.Count, JType.Double), A = (short)a, B = (short)b });
                        break;
                    }
                    case 116: case 117: case 118: case 119:
                    {
                        JType ta;
                        int a = PopReg(alloc, stack, out ta);
                        byte rop = (byte)(R_INEG + (op - 116));
                        var dt = ArithType(op - 116);
                        outCode.Add(new RegInsn { Op = rop, D = (short)alloc.StackReg(stack.Count, dt), A = (short)a });
                        break;
                    }
                    case 132:
                        outCode.Add(new RegInsn { Op = R_IINC, D = (short)localReg[insn.Arg1], Imm = insn.Arg2 });
                        break;
                    case 133: case 134: case 135: case 136: case 137: case 138: case 139: case 140:
                    case 141: case 142: case 143: case 144: case 145: case 146: case 147:
                    {
                        JType ta;
                        int a = PopReg(alloc, stack, out ta);
                        byte rop = (byte)(R_I2L + (op - 133));
                        JType dt = (op == 133 || op == 140 || op == 143) ? JType.Long :
                                   (op == 134 || op == 137 || op == 144) ? JType.Float :
                                   (op == 135 || op == 138 || op == 141) ? JType.Double : JType.Int;
                        outCode.Add(new RegInsn { Op = rop, D = (short)alloc.StackReg(stack.Count, dt), A = (short)a });
                        break;
                    }
                    case 148: case 149: case 150: case 151: case 152:
                    {
                        JType tb, ta;
                        int b = PopReg(alloc, stack, out tb);
                        int a = PopReg(alloc, stack, out ta);
                        byte rop = (byte)(R_LCMP + (op - 148));
                        outCode.Add(new RegInsn { Op = rop, D = (short)alloc.StackReg(stack.Count, JType.Int), A = (short)a, B = (short)b });
                        break;
                    }
                    case 153: case 154: case 155: case 156: case 157: case 158:
                    {
                        JType ta;
                        int a = PopReg(alloc, stack, out ta);
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = (byte)(R_IFZ_BASE + (op - 153)), A = (short)a, Imm = insn.Target });
                        break;
                    }
                    case 159: case 160: case 161: case 162: case 163: case 164:
                    {
                        JType tb, ta;
                        int b = PopReg(alloc, stack, out tb);
                        int a = PopReg(alloc, stack, out ta);
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = (byte)(R_IFICMP_BASE + (op - 159)), A = (short)a, B = (short)b, Imm = insn.Target });
                        break;
                    }
                    case 165: case 166:
                    {
                        JType tb, ta;
                        int b = PopReg(alloc, stack, out tb);
                        int a = PopReg(alloc, stack, out ta);
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = op == 165 ? R_IFACMPEQ : R_IFACMPNE, A = (short)a, B = (short)b, Imm = insn.Target });
                        break;
                    }
                    case 167: case 200:
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = R_GOTO, Imm = insn.Target });
                        break;
                    case 170:
                    {
                        JType ta;
                        int a = PopReg(alloc, stack, out ta);
                        var sw = (Exec.SwitchData)insn.Obj;
                        var rsi = new RegSwitchInfo { Low = sw.Low, DefaultTarget = sw.DefaultTarget, Targets = (int[])sw.Targets.Clone() };
                        switchFixups.Add(rsi);
                        outCode.Add(new RegInsn { Op = R_TABLESWITCH, A = (short)a, Obj = rsi });
                        break;
                    }
                    case 171:
                    {
                        JType ta;
                        int a = PopReg(alloc, stack, out ta);
                        var sw = (Exec.SwitchData)insn.Obj;
                        var rsi = new RegSwitchInfo { DefaultTarget = sw.DefaultTarget, Keys = (int[])sw.Keys.Clone(), Targets = (int[])sw.Targets.Clone() };
                        switchFixups.Add(rsi);
                        outCode.Add(new RegInsn { Op = R_LOOKUPSWITCH, A = (short)a, Obj = rsi });
                        break;
                    }
                    case 198: case 199:
                    {
                        JType ta;
                        int a = PopReg(alloc, stack, out ta);
                        branchFixups.Add(outCode.Count);
                        outCode.Add(new RegInsn { Op = op == 198 ? R_IFNULL : R_IFNONNULL, A = (short)a, Imm = insn.Target });
                        break;
                    }
                    case 172: case 173: case 174: case 175: case 176:
                    {
                        JType rt;
                        int r = PopReg(alloc, stack, out rt);
                        byte rop = rt == JType.Int ? R_RET_I : rt == JType.Long ? R_RET_L : rt == JType.Float ? R_RET_F : rt == JType.Double ? R_RET_D : R_RET_O;
                        outCode.Add(new RegInsn { Op = rop, A = (short)r });
                        break;
                    }
                    case 177:
                        outCode.Add(new RegInsn { Op = R_RET_V });
                        break;
                    case 178:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        var ft = TypeFromDesc(fr.Desc);
                        outCode.Add(new RegInsn { Op = R_GETSTATIC, Flags = (byte)ft, D = (short)alloc.StackReg(stack.Count, ft), Obj = fr });
                        break;
                    }
                    case 179:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        JType vt;
                        int vr = PopReg(alloc, stack, out vt);
                        outCode.Add(new RegInsn { Op = R_PUTSTATIC, Flags = (byte)vt, A = (short)vr, Obj = fr });
                        break;
                    }
                    case 180:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        var ft = TypeFromDesc(fr.Desc);
                        JType rt;
                        int rr = PopReg(alloc, stack, out rt);
                        outCode.Add(new RegInsn { Op = R_GETFIELD, Flags = (byte)ft, D = (short)alloc.StackReg(stack.Count, ft), A = (short)rr, Obj = fr });
                        break;
                    }
                    case 181:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        JType vt, rt;
                        int vr = PopReg(alloc, stack, out vt);
                        int rr = PopReg(alloc, stack, out rt);
                        outCode.Add(new RegInsn { Op = R_PUTFIELD, Flags = (byte)vt, A = (short)rr, B = (short)vr, Obj = fr });
                        break;
                    }
                    case 182: case 183: case 184: case 185:
                    {
                        var mr = (Exec.MemberRef)insn.Obj;
                        int nArgs = mr.Params.Length;
                        var argRegs = new int[nArgs];
                        var argTypes = new JType[nArgs];
                        for (int a = nArgs - 1; a >= 0; a--)
                            argRegs[a] = PopReg(alloc, stack, out argTypes[a]);
                        int recvReg = -1;
                        if (op != 184) { JType rt; recvReg = PopReg(alloc, stack, out rt); }
                        var retType = mr.ReturnsVoid ? JType.None : TypeFromDesc(mr.Desc.Substring(mr.Desc.IndexOf(')') + 1));
                        int destReg = mr.ReturnsVoid ? -1 : alloc.StackReg(stack.Count, retType);
                        outCode.Add(new RegInsn
                        {
                            Op = R_INVOKE,
                            D = (short)destReg,
                            Obj = new RegInvokeInfo
                            {
                                ByteOp = op,
                                Mr = mr,
                                RecvReg = recvReg,
                                ArgRegs = argRegs,
                                ArgTypes = argTypes,
                                RetType = retType
                            }
                        });
                        break;
                    }
                    case 188:
                    {
                        JType nt;
                        int nr = PopReg(alloc, stack, out nt);
                        outCode.Add(new RegInsn { Op = R_NEWARRAY, D = (short)alloc.StackReg(stack.Count, JType.Obj), A = (short)nr, Imm = insn.Arg1 });
                        break;
                    }
                    case 189:
                    {
                        JType nt;
                        int nr = PopReg(alloc, stack, out nt);
                        outCode.Add(new RegInsn { Op = R_ANEWARRAY, D = (short)alloc.StackReg(stack.Count, JType.Obj), A = (short)nr });
                        break;
                    }
                    case 190:
                    {
                        JType at;
                        int ar = PopReg(alloc, stack, out at);
                        outCode.Add(new RegInsn { Op = R_ARRAYLEN, D = (short)alloc.StackReg(stack.Count, JType.Int), A = (short)ar });
                        break;
                    }
                    case 192:
                    {
                        JType ot;
                        int orr = PopReg(alloc, stack, out ot);
                        outCode.Add(new RegInsn { Op = R_CHECKCAST, D = (short)alloc.StackReg(stack.Count, JType.Obj), A = (short)orr, Obj = ((Exec.ClassRef)insn.Obj).Name });
                        break;
                    }
                    case 193:
                    {
                        JType ot;
                        int orr = PopReg(alloc, stack, out ot);
                        outCode.Add(new RegInsn { Op = R_INSTANCEOF, D = (short)alloc.StackReg(stack.Count, JType.Int), A = (short)orr, Obj = ((Exec.ClassRef)insn.Obj).Name });
                        break;
                    }
                    default:
                        return null;
                }
            }

            // Patch branch targets from decoded insn index -> register insn index.
            var codeArr = outCode.ToArray();
            for (int k = 0; k < branchFixups.Count; k++)
            {
                int ci = branchFixups[k];
                codeArr[ci].Imm = insnMap[codeArr[ci].Imm];
            }
            for (int k = 0; k < switchFixups.Count; k++)
            {
                var rsi = switchFixups[k];
                rsi.DefaultTarget = insnMap[rsi.DefaultTarget];
                for (int j = 0; j < rsi.Targets.Length; j++)
                    rsi.Targets[j] = insnMap[rsi.Targets[j]];
            }

            codeArr = OptimizeRegisterIr(codeArr, switchFixups, localICount, localLCount, localFCount, localDCount, localOCount);

            var rm = new RegMethod
            {
                Method = m,
                Code = codeArr,
                IntCount = alloc.ICount,
                LongCount = alloc.LCount,
                FloatCount = alloc.FCount,
                DoubleCount = alloc.DCount,
                ObjCount = alloc.OCount,
                ParamLocalIdx = pLocal.ToArray(),
                ParamRegIdx = pReg.ToArray(),
                ParamTypes = pType.ToArray(),
                LongConsts = lConsts.Count > 0 ? lConsts.ToArray() : null,
                FloatConsts = fConsts.Count > 0 ? fConsts.ToArray() : null,
                DoubleConsts = dConsts.Count > 0 ? dConsts.ToArray() : null
            };
            return rm;
        }

        private static byte ProducerMovKind(byte op)
        {
            if (op == R_CONST_I || (op >= R_IADD && op <= R_IUSHRC) || op == R_INEG
                || op == R_I2L || op == R_I2B || op == R_I2C || op == R_I2S
                || op == R_L2I || op == R_F2I || op == R_D2I
                || (op >= R_LCMP && op <= R_DCMPG)
                || op == R_IALOAD || op == R_BALOAD || op == R_CALOAD || op == R_SALOAD
                || op == R_ARRAYLEN || op == R_INSTANCEOF)
            {
                if (op == R_I2L) return R_MOV_L;
                return R_MOV_I;
            }
            if (op == R_CONST_L || (op >= R_LADD && op <= R_LUSHR) || op == R_LNEG || op == R_F2L || op == R_D2L || op == R_LALOAD)
                return R_MOV_L;
            if (op == R_CONST_F || (op >= R_FADD && op <= R_FREM) || op == R_FNEG || op == R_I2F || op == R_L2F || op == R_D2F || op == R_FALOAD)
                return R_MOV_F;
            if (op == R_CONST_D || (op >= R_DADD && op <= R_DREM) || op == R_DNEG || op == R_I2D || op == R_L2D || op == R_F2D || op == R_DALOAD)
                return R_MOV_D;
            if (op == R_CONST_O || op == R_AALOAD)
                return R_MOV_O;
            return 0;
        }

        private static bool IsBranchOp(byte op)
        {
            return op == R_GOTO || op == R_IINC_GOTO
                || (op >= R_IFZ_BASE && op <= R_IFNONNULL)
                || (op >= R_IINC_IF_BASE && op <= R_IINC_IF_REG_BASE + 5);
        }

        private static bool IsLocalReg(byte movKind, int reg, int li, int ll, int lf, int ld, int lo)
        {
            switch (movKind)
            {
                case R_MOV_I: return reg >= 0 && reg < li;
                case R_MOV_L: return reg >= 0 && reg < ll;
                case R_MOV_F: return reg >= 0 && reg < lf;
                case R_MOV_D: return reg >= 0 && reg < ld;
                case R_MOV_O: return reg >= 0 && reg < lo;
                default: return false;
            }
        }

        private static RegInsn[] OptimizeRegisterIr(
            RegInsn[] code, List<RegSwitchInfo> switches,
            int localI, int localL, int localF, int localD, int localO)
        {
            int len = code.Length;
            if (len < 2) return code;

            var isTarget = new bool[len];
            for (int i = 0; i < len; i++)
            {
                if (IsBranchOp(code[i].Op))
                {
                    int t = code[i].Imm;
                    if ((uint)t < (uint)len) isTarget[t] = true;
                }
            }
            for (int k = 0; k < switches.Count; k++)
            {
                var sw = switches[k];
                if ((uint)sw.DefaultTarget < (uint)len) isTarget[sw.DefaultTarget] = true;
                for (int j = 0; j < sw.Targets.Length; j++)
                    if ((uint)sw.Targets[j] < (uint)len) isTarget[sw.Targets[j]] = true;
            }

            bool changed = false;
            for (int i = 0; i < len - 1; i++)
            {
                if (isTarget[i + 1]) continue;
                var a = code[i];
                var b = code[i + 1];

                // 1. Store-target elimination: OP rTemp, ... ; MOV rTemp -> rLocal  =>  OP rLocal, ...
                //    Must only fold when a.D is a stack temp (NOT a local variable) and b.D is a local.
                byte movKind = ProducerMovKind(a.Op);
                if (movKind != 0 && b.Op == movKind && b.A == a.D
                    && !IsLocalReg(movKind, a.D, localI, localL, localF, localD, localO)
                    && IsLocalReg(movKind, b.D, localI, localL, localF, localD, localO))
                {
                    a.D = b.D;
                    code[i] = a;
                    code[i + 1] = new RegInsn { Op = R_NOP };
                    changed = true;
                    i++;
                    continue;
                }

                // 2. Redundant MOV chain: MOV rA -> rTemp ; MOV rTemp -> rLocal  =>  MOV rA -> rLocal
                if (a.Op >= R_MOV_I && a.Op <= R_MOV_O && b.Op == a.Op && b.A == a.D
                    && !IsLocalReg(a.Op, a.D, localI, localL, localF, localD, localO)
                    && IsLocalReg(a.Op, b.D, localI, localL, localF, localD, localO))
                {
                    a.D = b.D;
                    code[i] = a;
                    code[i + 1] = new RegInsn { Op = R_NOP };
                    changed = true;
                    i++;
                    continue;
                }

                // 3. Fuse R_IINC + R_GOTO -> R_IINC_GOTO
                if (a.Op == R_IINC && b.Op == R_GOTO && a.Imm >= short.MinValue && a.Imm <= short.MaxValue)
                {
                    code[i] = new RegInsn { Op = R_IINC_GOTO, D = a.D, A = (short)a.Imm, Imm = b.Imm };
                    code[i + 1] = new RegInsn { Op = R_NOP };
                    changed = true;
                    i++;
                    continue;
                }

                // 4. Fuse R_IINC + R_IFICMPC -> R_IINC_IF_BASE (i += c; if (i <op> limit) goto L)
                if (a.Op == R_IINC && b.Op >= R_IFICMPC_BASE && b.Op <= R_IFICMPC_BASE + 5
                    && b.A == a.D && a.Imm >= short.MinValue && a.Imm <= short.MaxValue)
                {
                    int cmp = b.Op - R_IFICMPC_BASE;
                    code[i] = new RegInsn
                    {
                        Op = (byte)(R_IINC_IF_BASE + cmp),
                        D = a.D,
                        B = (short)a.Imm,
                        Imm = b.Imm,
                        Imm2 = b.Imm2
                    };
                    code[i + 1] = new RegInsn { Op = R_NOP };
                    changed = true;
                    i++;
                    continue;
                }

                // 5. Fuse R_IINC + R_IFICMP -> R_IINC_IF_REG_BASE (i += c; if (i <op> n) goto L)
                if (a.Op == R_IINC && b.Op >= R_IFICMP_BASE && b.Op <= R_IFICMP_BASE + 5
                    && b.A == a.D && a.Imm >= short.MinValue && a.Imm <= short.MaxValue)
                {
                    int cmp = b.Op - R_IFICMP_BASE;
                    code[i] = new RegInsn
                    {
                        Op = (byte)(R_IINC_IF_REG_BASE + cmp),
                        D = a.D,
                        A = b.B,
                        B = (short)a.Imm,
                        Imm = b.Imm
                    };
                    code[i + 1] = new RegInsn { Op = R_NOP };
                    changed = true;
                    i++;
                    continue;
                }
            }

            if (!changed) return code;

            // Compact out R_NOP instructions and remap branch/switch targets.
            var remap = new int[len + 1];
            int outLen = 0;
            for (int i = 0; i < len; i++)
            {
                remap[i] = outLen;
                if (code[i].Op != R_NOP) outLen++;
            }
            remap[len] = outLen;

            var compacted = new RegInsn[outLen];
            int w = 0;
            for (int i = 0; i < len; i++)
            {
                if (code[i].Op == R_NOP) continue;
                var insn = code[i];
                if (IsBranchOp(insn.Op))
                    insn.Imm = remap[insn.Imm];
                compacted[w++] = insn;
            }
            for (int k = 0; k < switches.Count; k++)
            {
                var sw = switches[k];
                sw.DefaultTarget = remap[sw.DefaultTarget];
                for (int j = 0; j < sw.Targets.Length; j++)
                    sw.Targets[j] = remap[sw.Targets[j]];
            }
            return compacted;
        }

        private static byte MovOp(JType t)
        {
            switch (t)
            {
                case JType.Int: return R_MOV_I;
                case JType.Long: return R_MOV_L;
                case JType.Float: return R_MOV_F;
                case JType.Double: return R_MOV_D;
                default: return R_MOV_O;
            }
        }

        private static int PopReg(RegAllocator alloc, List<JType> stack, out JType t)
        {
            int idx = stack.Count - 1;
            t = stack[idx];
            if (t == JType.Null) t = JType.Obj;
            stack.RemoveAt(idx);
            return alloc.StackReg(idx, t);
        }

        private static int PushReg(RegAllocator alloc, List<JType> stack, JType t)
        {
            if (t == JType.Null) t = JType.Obj;
            int r = alloc.StackReg(stack.Count, t);
            stack.Add(t);
            return r;
        }

        private static bool TryGraphicsRegFastPath(JGraphics jg, RegInvokeInfo info, int dstReg, int[] ir, object[] or)
        {
            var g = jg.G;
            if (g == null) return false;
            var mr = info.Mr;
            int gop = mr.GfxOp;
            if (gop == 0)
            {
                gop = HostSig.Resolve(HostSig.Graphics, mr.Name, mr.Desc);
                mr.GfxOp = gop > 0 ? gop : -1;
            }
            if (gop < 0) return false;
            var ar = info.ArgRegs;
            long t0 = DateTime.UtcNow.Ticks;
            switch (gop)
            {
                case (int)HostOp.G_SetColor_I:
                    g.SetColor(ir[ar[0]]); break;
                case (int)HostOp.G_SetColor_III:
                    g.SetColor(ir[ar[0]], ir[ar[1]], ir[ar[2]]); break;
                case (int)HostOp.G_GetColor:
                    ir[dstReg] = g.Color; break;
                case (int)HostOp.G_FillRect:
                    g.FillRect(ir[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]]); break;
                case (int)HostOp.G_DrawRect:
                    g.DrawRect(ir[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]]); break;
                case (int)HostOp.G_DrawLine:
                    g.DrawLine(ir[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]]); break;
                case (int)HostOp.G_FillTriangle:
                    g.FillTriangle(ir[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]], ir[ar[4]], ir[ar[5]]); break;
                case (int)HostOp.G_Translate:
                    g.Translate(ir[ar[0]], ir[ar[1]]); break;
                case (int)HostOp.G_GetTranslateX:
                    ir[dstReg] = g.TranslateX; break;
                case (int)HostOp.G_GetTranslateY:
                    ir[dstReg] = g.TranslateY; break;
                case (int)HostOp.G_SetClip:
                    g.SetClip(ir[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]]); break;
                case (int)HostOp.G_ClipRect:
                    g.ClipRect(ir[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]]); break;
                case (int)HostOp.G_GetClipX:
                    ir[dstReg] = g.ClipX; break;
                case (int)HostOp.G_GetClipY:
                    ir[dstReg] = g.ClipY; break;
                case (int)HostOp.G_GetClipWidth:
                    ir[dstReg] = g.ClipWidth; break;
                case (int)HostOp.G_GetClipHeight:
                    ir[dstReg] = g.ClipHeight; break;
                case (int)HostOp.G_DrawImage:
                    g.DrawImage((MicroEmu.Lcdui.Image)or[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]]); break;
                case (int)HostOp.G_DrawRegion:
                    g.DrawRegion((MicroEmu.Lcdui.Image)or[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]], ir[ar[4]], ir[ar[5]], ir[ar[6]], ir[ar[7]], ir[ar[8]]); break;
                case (int)HostOp.G_DrawRGB:
                    g.DrawRGB((int[])or[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]], ir[ar[4]], ir[ar[5]], ir[ar[6]], ir[ar[7]] != 0); break;
                case (int)HostOp.G_DrawString:
                    g.DrawString((string)or[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]]); break;
                case (int)HostOp.G_DrawSubstring:
                    g.DrawSubstring((string)or[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]], ir[ar[4]], ir[ar[5]]); break;
                case (int)HostOp.G_DrawChar:
                    g.DrawChar((char)ir[ar[0]], ir[ar[1]], ir[ar[2]], ir[ar[3]]); break;
                case (int)HostOp.G_GetFont:
                    or[dstReg] = g.GetFont(); break;
                case (int)HostOp.G_SetFont:
                    g.SetFont((MicroEmu.Lcdui.Font)or[ar[0]]); break;
                default:
                    mr.GfxOp = -1;
                    return false;
            }
            Javax._dbgGfxTicks += DateTime.UtcNow.Ticks - t0;
            Javax._dbgGfxCalls++;
            return true;
        }

        private static object RunRegisterIr(RegMethod rm, Vm vm, Slot[] slots)
        {
            int[] ir = rm.IntCount != 0 ? RentI(rm.IntCount) : null;
            long[] lr = rm.LongCount != 0 ? RentL(rm.LongCount) : null;
            float[] fr = rm.FloatCount != 0 ? RentF(rm.FloatCount) : null;
            double[] dr = rm.DoubleCount != 0 ? RentD(rm.DoubleCount) : null;
            object[] or = rm.ObjCount != 0 ? RentO(rm.ObjCount) : null;
            try
            {
                var pLoc = rm.ParamLocalIdx;
                var pReg = rm.ParamRegIdx;
                var pTyp = rm.ParamTypes;
                for (int i = 0; i < pLoc.Length; i++)
                {
                    int li = pLoc[i];
                    int ri = pReg[i];
                    switch (pTyp[i])
                    {
                        case JType.Int: ir[ri] = Slots.Int(slots[li]); break;
                        case JType.Long: lr[ri] = Slots.Long(slots[li]); break;
                        case JType.Float: fr[ri] = Slots.Float(slots[li]); break;
                        case JType.Double: dr[ri] = Slots.Double(slots[li]); break;
                        default: or[ri] = Slots.Obj(slots[li]); break;
                    }
                }

                var code = rm.Code;
                int ip = 0;
                int stopTick = 0;
                while (true)
                {
                    ref RegInsn insn = ref code[ip];
                    switch (insn.Op)
                    {
                        case R_CHKSTOP:
                            if (vm.Stopped) throw new VmStoppedException();
                            ip++; continue;
                        case R_MOV_I: ir[insn.D] = ir[insn.A]; ip++; continue;
                        case R_MOV_L: lr[insn.D] = lr[insn.A]; ip++; continue;
                        case R_MOV_F: fr[insn.D] = fr[insn.A]; ip++; continue;
                        case R_MOV_D: dr[insn.D] = dr[insn.A]; ip++; continue;
                        case R_MOV_O: or[insn.D] = or[insn.A]; ip++; continue;
                        case R_CONST_I: ir[insn.D] = insn.Imm; ip++; continue;
                        case R_CONST_L: lr[insn.D] = rm.LongConsts[insn.Imm]; ip++; continue;
                        case R_CONST_F: fr[insn.D] = rm.FloatConsts[insn.Imm]; ip++; continue;
                        case R_CONST_D: dr[insn.D] = rm.DoubleConsts[insn.Imm]; ip++; continue;
                        case R_CONST_O: or[insn.D] = insn.Obj; ip++; continue;

                        case R_IADD: ir[insn.D] = unchecked(ir[insn.A] + ir[insn.B]); ip++; continue;
                        case R_ISUB: ir[insn.D] = unchecked(ir[insn.A] - ir[insn.B]); ip++; continue;
                        case R_IMUL: ir[insn.D] = unchecked(ir[insn.A] * ir[insn.B]); ip++; continue;
                        case R_IDIV: { int a = ir[insn.A], b = ir[insn.B]; ir[insn.D] = (a == int.MinValue && b == -1) ? int.MinValue : a / b; ip++; continue; }
                        case R_IREM: { int a = ir[insn.A], b = ir[insn.B]; ir[insn.D] = (a == int.MinValue && b == -1) ? 0 : a % b; ip++; continue; }
                        case R_IAND: ir[insn.D] = ir[insn.A] & ir[insn.B]; ip++; continue;
                        case R_IOR: ir[insn.D] = ir[insn.A] | ir[insn.B]; ip++; continue;
                        case R_IXOR: ir[insn.D] = ir[insn.A] ^ ir[insn.B]; ip++; continue;
                        case R_ISHL: ir[insn.D] = ir[insn.A] << (ir[insn.B] & 31); ip++; continue;
                        case R_ISHR: ir[insn.D] = ir[insn.A] >> (ir[insn.B] & 31); ip++; continue;
                        case R_IUSHR: ir[insn.D] = (int)((uint)ir[insn.A] >> (ir[insn.B] & 31)); ip++; continue;

                        case R_IADDC: ir[insn.D] = unchecked(ir[insn.A] + insn.Imm); ip++; continue;
                        case R_ISUBC: ir[insn.D] = unchecked(ir[insn.A] - insn.Imm); ip++; continue;
                        case R_IMULC: ir[insn.D] = unchecked(ir[insn.A] * insn.Imm); ip++; continue;
                        case R_IANDC: ir[insn.D] = ir[insn.A] & insn.Imm; ip++; continue;
                        case R_ISHLC: ir[insn.D] = ir[insn.A] << (insn.Imm & 31); ip++; continue;
                        case R_ISHRC: ir[insn.D] = ir[insn.A] >> (insn.Imm & 31); ip++; continue;
                        case R_IUSHRC: ir[insn.D] = (int)((uint)ir[insn.A] >> (insn.Imm & 31)); ip++; continue;
                        case R_IINC: ir[insn.D] = unchecked(ir[insn.D] + insn.Imm); ip++; continue;
                        case R_IINC_GOTO:
                            ir[insn.D] = unchecked(ir[insn.D] + insn.A);
                            if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException();
                            ip = insn.Imm; continue;

                        case R_LADD: lr[insn.D] = unchecked(lr[insn.A] + lr[insn.B]); ip++; continue;
                        case R_LSUB: lr[insn.D] = unchecked(lr[insn.A] - lr[insn.B]); ip++; continue;
                        case R_LMUL: lr[insn.D] = unchecked(lr[insn.A] * lr[insn.B]); ip++; continue;
                        case R_LDIV: { long a = lr[insn.A], b = lr[insn.B]; lr[insn.D] = (a == long.MinValue && b == -1L) ? long.MinValue : a / b; ip++; continue; }
                        case R_LREM: { long a = lr[insn.A], b = lr[insn.B]; lr[insn.D] = (a == long.MinValue && b == -1L) ? 0L : a % b; ip++; continue; }
                        case R_LAND: lr[insn.D] = lr[insn.A] & lr[insn.B]; ip++; continue;
                        case R_LOR: lr[insn.D] = lr[insn.A] | lr[insn.B]; ip++; continue;
                        case R_LXOR: lr[insn.D] = lr[insn.A] ^ lr[insn.B]; ip++; continue;
                        case R_LSHL: lr[insn.D] = lr[insn.A] << (ir[insn.B] & 63); ip++; continue;
                        case R_LSHR: lr[insn.D] = lr[insn.A] >> (ir[insn.B] & 63); ip++; continue;
                        case R_LUSHR: lr[insn.D] = (long)((ulong)lr[insn.A] >> (ir[insn.B] & 63)); ip++; continue;

                        case R_FADD: fr[insn.D] = fr[insn.A] + fr[insn.B]; ip++; continue;
                        case R_FSUB: fr[insn.D] = fr[insn.A] - fr[insn.B]; ip++; continue;
                        case R_FMUL: fr[insn.D] = fr[insn.A] * fr[insn.B]; ip++; continue;
                        case R_FDIV: fr[insn.D] = fr[insn.A] / fr[insn.B]; ip++; continue;
                        case R_FREM: fr[insn.D] = fr[insn.A] % fr[insn.B]; ip++; continue;

                        case R_DADD: dr[insn.D] = dr[insn.A] + dr[insn.B]; ip++; continue;
                        case R_DSUB: dr[insn.D] = dr[insn.A] - dr[insn.B]; ip++; continue;
                        case R_DMUL: dr[insn.D] = dr[insn.A] * dr[insn.B]; ip++; continue;
                        case R_DDIV: dr[insn.D] = dr[insn.A] / dr[insn.B]; ip++; continue;
                        case R_DREM: dr[insn.D] = dr[insn.A] % dr[insn.B]; ip++; continue;

                        case R_INEG: ir[insn.D] = unchecked(-ir[insn.A]); ip++; continue;
                        case R_LNEG: lr[insn.D] = unchecked(-lr[insn.A]); ip++; continue;
                        case R_FNEG: fr[insn.D] = -fr[insn.A]; ip++; continue;
                        case R_DNEG: dr[insn.D] = -dr[insn.A]; ip++; continue;

                        case R_I2L: lr[insn.D] = ir[insn.A]; ip++; continue;
                        case R_I2F: fr[insn.D] = ir[insn.A]; ip++; continue;
                        case R_I2D: dr[insn.D] = ir[insn.A]; ip++; continue;
                        case R_L2I: ir[insn.D] = unchecked((int)lr[insn.A]); ip++; continue;
                        case R_L2F: fr[insn.D] = lr[insn.A]; ip++; continue;
                        case R_L2D: dr[insn.D] = lr[insn.A]; ip++; continue;
                        case R_F2I: ir[insn.D] = Exec.JavaF2I(fr[insn.A]); ip++; continue;
                        case R_F2L: lr[insn.D] = Exec.JavaF2L(fr[insn.A]); ip++; continue;
                        case R_F2D: dr[insn.D] = fr[insn.A]; ip++; continue;
                        case R_D2I: ir[insn.D] = Exec.JavaD2I(dr[insn.A]); ip++; continue;
                        case R_D2L: lr[insn.D] = Exec.JavaD2L(dr[insn.A]); ip++; continue;
                        case R_D2F: fr[insn.D] = (float)dr[insn.A]; ip++; continue;
                        case R_I2B: ir[insn.D] = unchecked((sbyte)ir[insn.A]); ip++; continue;
                        case R_I2C: ir[insn.D] = unchecked((char)ir[insn.A]); ip++; continue;
                        case R_I2S: ir[insn.D] = unchecked((short)ir[insn.A]); ip++; continue;

                        case R_LCMP: ir[insn.D] = Exec.CompareLongFromJit(lr[insn.A], lr[insn.B]); ip++; continue;
                        case R_FCMPL: ir[insn.D] = Exec.CompareFloatFromJit(fr[insn.A], fr[insn.B], -1); ip++; continue;
                        case R_FCMPG: ir[insn.D] = Exec.CompareFloatFromJit(fr[insn.A], fr[insn.B], 1); ip++; continue;
                        case R_DCMPL: ir[insn.D] = Exec.CompareDoubleFromJit(dr[insn.A], dr[insn.B], -1); ip++; continue;
                        case R_DCMPG: ir[insn.D] = Exec.CompareDoubleFromJit(dr[insn.A], dr[insn.B], 1); ip++; continue;

                        case R_IALOAD: ir[insn.D] = ((int[])or[insn.A])[ir[insn.B]]; ip++; continue;
                        case R_LALOAD: lr[insn.D] = ((long[])or[insn.A])[ir[insn.B]]; ip++; continue;
                        case R_FALOAD: fr[insn.D] = ((float[])or[insn.A])[ir[insn.B]]; ip++; continue;
                        case R_DALOAD: dr[insn.D] = ((double[])or[insn.A])[ir[insn.B]]; ip++; continue;
                        case R_AALOAD: or[insn.D] = ((object[])or[insn.A])[ir[insn.B]]; ip++; continue;
                        case R_BALOAD: ir[insn.D] = (sbyte)((byte[])or[insn.A])[ir[insn.B]]; ip++; continue;
                        case R_CALOAD: ir[insn.D] = ((char[])or[insn.A])[ir[insn.B]]; ip++; continue;
                        case R_SALOAD: ir[insn.D] = ((short[])or[insn.A])[ir[insn.B]]; ip++; continue;

                        case R_IASTORE: ((int[])or[insn.A])[ir[insn.B]] = ir[insn.D]; ip++; continue;
                        case R_LASTORE: ((long[])or[insn.A])[ir[insn.B]] = lr[insn.D]; ip++; continue;
                        case R_FASTORE: ((float[])or[insn.A])[ir[insn.B]] = fr[insn.D]; ip++; continue;
                        case R_DASTORE: ((double[])or[insn.A])[ir[insn.B]] = dr[insn.D]; ip++; continue;
                        case R_AASTORE: ((object[])or[insn.A])[ir[insn.B]] = or[insn.D]; ip++; continue;
                        case R_BASTORE: ((byte[])or[insn.A])[ir[insn.B]] = unchecked((byte)ir[insn.D]); ip++; continue;
                        case R_CASTORE: ((char[])or[insn.A])[ir[insn.B]] = unchecked((char)ir[insn.D]); ip++; continue;
                        case R_SASTORE: ((short[])or[insn.A])[ir[insn.B]] = unchecked((short)ir[insn.D]); ip++; continue;

                        case R_ARRAYLEN: ir[insn.D] = ((Array)or[insn.A]).Length; ip++; continue;
                        case R_NEWARRAY: or[insn.D] = Exec.NewPrimArrayFromJit(insn.Imm, ir[insn.A]); ip++; continue;
                        case R_ANEWARRAY: or[insn.D] = Exec.NewObjectArrayFromJit(ir[insn.A]); ip++; continue;
                        case R_CHECKCAST: or[insn.D] = Exec.CheckCastFromJit(vm, or[insn.A], (string)insn.Obj); ip++; continue;
                        case R_INSTANCEOF: ir[insn.D] = Exec.InstanceOfFromJit(vm, or[insn.A], (string)insn.Obj); ip++; continue;

                        case R_GOTO:
                            if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException();
                            ip = insn.Imm; continue;

                        case R_IINC_IF_BASE:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v == insn.Imm2) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_BASE + 1:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v != insn.Imm2) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_BASE + 2:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v < insn.Imm2) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_BASE + 3:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v >= insn.Imm2) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_BASE + 4:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v > insn.Imm2) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_BASE + 5:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v <= insn.Imm2) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }

                        case R_IINC_IF_REG_BASE:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v == ir[insn.A]) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_REG_BASE + 1:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v != ir[insn.A]) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_REG_BASE + 2:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v < ir[insn.A]) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_REG_BASE + 3:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v >= ir[insn.A]) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_REG_BASE + 4:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v > ir[insn.A]) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IINC_IF_REG_BASE + 5:
                        { int v = unchecked(ir[insn.D] + insn.B); ir[insn.D] = v; if (v <= ir[insn.A]) { if (insn.Imm <= ip && (++stopTick & 1023) == 0 && vm.Stopped) throw new VmStoppedException(); ip = insn.Imm; } else ip++; continue; }
                        case R_IFZ_BASE:     ip = (ir[insn.A] == 0) ? insn.Imm : ip + 1; continue;
                        case R_IFZ_BASE + 1: ip = (ir[insn.A] != 0) ? insn.Imm : ip + 1; continue;
                        case R_IFZ_BASE + 2: ip = (ir[insn.A] < 0) ? insn.Imm : ip + 1; continue;
                        case R_IFZ_BASE + 3: ip = (ir[insn.A] >= 0) ? insn.Imm : ip + 1; continue;
                        case R_IFZ_BASE + 4: ip = (ir[insn.A] > 0) ? insn.Imm : ip + 1; continue;
                        case R_IFZ_BASE + 5: ip = (ir[insn.A] <= 0) ? insn.Imm : ip + 1; continue;

                        case R_IFICMP_BASE:     ip = (ir[insn.A] == ir[insn.B]) ? insn.Imm : ip + 1; continue;
                        case R_IFICMP_BASE + 1: ip = (ir[insn.A] != ir[insn.B]) ? insn.Imm : ip + 1; continue;
                        case R_IFICMP_BASE + 2: ip = (ir[insn.A] < ir[insn.B]) ? insn.Imm : ip + 1; continue;
                        case R_IFICMP_BASE + 3: ip = (ir[insn.A] >= ir[insn.B]) ? insn.Imm : ip + 1; continue;
                        case R_IFICMP_BASE + 4: ip = (ir[insn.A] > ir[insn.B]) ? insn.Imm : ip + 1; continue;
                        case R_IFICMP_BASE + 5: ip = (ir[insn.A] <= ir[insn.B]) ? insn.Imm : ip + 1; continue;

                        case R_IFICMPC_BASE:     ip = (ir[insn.A] == insn.Imm2) ? insn.Imm : ip + 1; continue;
                        case R_IFICMPC_BASE + 1: ip = (ir[insn.A] != insn.Imm2) ? insn.Imm : ip + 1; continue;
                        case R_IFICMPC_BASE + 2: ip = (ir[insn.A] < insn.Imm2) ? insn.Imm : ip + 1; continue;
                        case R_IFICMPC_BASE + 3: ip = (ir[insn.A] >= insn.Imm2) ? insn.Imm : ip + 1; continue;
                        case R_IFICMPC_BASE + 4: ip = (ir[insn.A] > insn.Imm2) ? insn.Imm : ip + 1; continue;
                        case R_IFICMPC_BASE + 5: ip = (ir[insn.A] <= insn.Imm2) ? insn.Imm : ip + 1; continue;

                        case R_IFACMPEQ: ip = ReferenceEquals(or[insn.A], or[insn.B]) ? insn.Imm : ip + 1; continue;
                        case R_IFACMPNE: ip = !ReferenceEquals(or[insn.A], or[insn.B]) ? insn.Imm : ip + 1; continue;
                        case R_IFNULL: ip = (or[insn.A] == null) ? insn.Imm : ip + 1; continue;
                        case R_IFNONNULL: ip = (or[insn.A] != null) ? insn.Imm : ip + 1; continue;

                        case R_TABLESWITCH:
                        {
                            var sw = (RegSwitchInfo)insn.Obj;
                            int idx = ir[insn.A] - sw.Low;
                            ip = ((uint)idx < (uint)sw.Targets.Length) ? sw.Targets[idx] : sw.DefaultTarget;
                            continue;
                        }
                        case R_LOOKUPSWITCH:
                        {
                            var sw = (RegSwitchInfo)insn.Obj;
                            int key = ir[insn.A];
                            int tgt = sw.DefaultTarget;
                            var keys = sw.Keys;
                            if (keys.Length > 8)
                            {
                                int lo = 0, hi = keys.Length - 1;
                                while (lo <= hi)
                                {
                                    int mid = (lo + hi) >> 1;
                                    int mk = keys[mid];
                                    if (mk == key) { tgt = sw.Targets[mid]; break; }
                                    if (mk < key) lo = mid + 1; else hi = mid - 1;
                                }
                            }
                            else
                            {
                                for (int k = 0; k < keys.Length; k++)
                                    if (keys[k] == key) { tgt = sw.Targets[k]; break; }
                            }
                            ip = tgt;
                            continue;
                        }

                        case R_RET_I: return Vm.Box(ir[insn.A]);
                        case R_RET_L: return lr[insn.A];
                        case R_RET_F: return fr[insn.A];
                        case R_RET_D: return dr[insn.A];
                        case R_RET_O: return or[insn.A];
                        case R_RET_V: return null;

                        case R_GETSTATIC:
                        {
                            var fld = (Exec.FieldRef)insn.Obj;
                            object v;
                            int sidx;
                            if (fld.StaticResolved && (sidx = fld.StaticSlotIndex) >= 0)
                                v = Volatile.Read(ref fld.StaticDecl.StaticSlots[sidx]);
                            else
                                v = Exec.GetStaticFromJit(vm, fld);
                            switch ((JType)insn.Flags)
                            {
                                case JType.Int: ir[insn.D] = Vm.AsInt(v); break;
                                case JType.Long: lr[insn.D] = Vm.AsLong(v); break;
                                case JType.Float: fr[insn.D] = Vm.AsFloat(v); break;
                                case JType.Double: dr[insn.D] = Vm.AsDouble(v); break;
                                default: or[insn.D] = v; break;
                            }
                            ip++; continue;
                        }
                        case R_PUTSTATIC:
                        {
                            var fld = (Exec.FieldRef)insn.Obj;
                            object v;
                            switch ((JType)insn.Flags)
                            {
                                case JType.Int: v = Vm.Box(ir[insn.A]); break;
                                case JType.Long: v = lr[insn.A]; break;
                                case JType.Float: v = fr[insn.A]; break;
                                case JType.Double: v = dr[insn.A]; break;
                                default: v = or[insn.A]; break;
                            }
                            int sidx;
                            if (fld.StaticResolved && (sidx = fld.StaticSlotIndex) >= 0)
                                Volatile.Write(ref fld.StaticDecl.StaticSlots[sidx], v);
                            else
                                Exec.PutStaticFromJit(vm, fld, v);
                            ip++; continue;
                        }
                        case R_GETFIELD:
                        {
                            var fld = (Exec.FieldRef)insn.Obj;
                            object recvObj = or[insn.A];
                            object v;
                            int sidx;
                            if (fld.DeclResolved && (sidx = fld.SlotIndex) >= 0)
                            {
                                var jo = recvObj as JObject;
                                if (jo != null && jo.FieldSlots != null && (uint)sidx < (uint)jo.FieldSlots.Length)
                                    v = Volatile.Read(ref jo.FieldSlots[sidx]);
                                else
                                    v = Vm.GetFieldFast(recvObj, fld.ScopedKey, fld.FallbackKey);
                            }
                            else
                            {
                                v = Exec.GetFieldFromJit(vm, fld, recvObj);
                            }
                            switch ((JType)insn.Flags)
                            {
                                case JType.Int: ir[insn.D] = Vm.AsInt(v); break;
                                case JType.Long: lr[insn.D] = Vm.AsLong(v); break;
                                case JType.Float: fr[insn.D] = Vm.AsFloat(v); break;
                                case JType.Double: dr[insn.D] = Vm.AsDouble(v); break;
                                default: or[insn.D] = v; break;
                            }
                            ip++; continue;
                        }
                        case R_PUTFIELD:
                        {
                            var fld = (Exec.FieldRef)insn.Obj;
                            object recvObj = or[insn.A];
                            object v;
                            switch ((JType)insn.Flags)
                            {
                                case JType.Int: v = Vm.Box(ir[insn.B]); break;
                                case JType.Long: v = lr[insn.B]; break;
                                case JType.Float: v = fr[insn.B]; break;
                                case JType.Double: v = dr[insn.B]; break;
                                default: v = or[insn.B]; break;
                            }
                            int sidx;
                            if (fld.DeclResolved && (sidx = fld.SlotIndex) >= 0)
                            {
                                var jo = recvObj as JObject;
                                if (jo != null && jo.FieldSlots != null && (uint)sidx < (uint)jo.FieldSlots.Length)
                                    Volatile.Write(ref jo.FieldSlots[sidx], v);
                                else
                                    Vm.PutFieldFast(recvObj, fld.ScopedKey, fld.FallbackKey, v);
                            }
                            else
                            {
                                Exec.PutFieldFromJit(vm, fld, recvObj, v);
                            }
                            ip++; continue;
                        }
                        case R_INVOKE:
                        {
                            var info = (RegInvokeInfo)insn.Obj;
                            if (info.ByteOp == 182 && info.Mr.Owner == "javax/microedition/lcdui/Graphics")
                            {
                                var jg = or[info.RecvReg] as JGraphics;
                                if (jg != null && TryGraphicsRegFastPath(jg, info, insn.D, ir, or))
                                {
                                    ip++; continue;
                                }
                            }
                            int nArgs = info.ArgRegs.Length;
                            object[] args = nArgs == 0 ? Exec.EmptyArgs : Exec.RentArgs(nArgs);
                            try
                            {
                                for (int a = 0; a < nArgs; a++)
                                {
                                    int r = info.ArgRegs[a];
                                    switch (info.ArgTypes[a])
                                    {
                                        case JType.Int: args[a] = Vm.Box(ir[r]); break;
                                        case JType.Long: args[a] = lr[r]; break;
                                        case JType.Float: args[a] = fr[r]; break;
                                        case JType.Double: args[a] = dr[r]; break;
                                        default: args[a] = or[r]; break;
                                    }
                                }
                                object res = info.ByteOp == 184
                                    ? Exec.InvokeStaticFromJit(vm, info.Mr, args)
                                    : Exec.InvokeVirtualFromJit(vm, info.ByteOp, info.Mr, or[info.RecvReg], args);
                                if (insn.D >= 0)
                                {
                                    switch (info.RetType)
                                    {
                                        case JType.Int: ir[insn.D] = Vm.AsInt(res); break;
                                        case JType.Long: lr[insn.D] = Vm.AsLong(res); break;
                                        case JType.Float: fr[insn.D] = Vm.AsFloat(res); break;
                                        case JType.Double: dr[insn.D] = Vm.AsDouble(res); break;
                                        default: or[insn.D] = res; break;
                                    }
                                }
                            }
                            finally
                            {
                                if (nArgs > 0) Exec.ReturnArgs(args);
                            }
                            ip++; continue;
                        }
                        case R_IMAC: ir[insn.D] = unchecked(ir[insn.A] * ir[insn.B] + ir[insn.Imm]); ip++; continue;
                        case R_IMACK: ir[insn.D] = unchecked(ir[insn.A] * ir[insn.B] + insn.Imm); ip++; continue;
                        case R_IMULKADD: ir[insn.D] = unchecked(ir[insn.A] * insn.Imm + ir[insn.B]); ip++; continue;
                        case R_IMULKADDK: ir[insn.D] = unchecked(ir[insn.A] * insn.Imm + insn.Imm2); ip++; continue;
                        default:
                            ip++; continue;
                    }
                }
            }
            catch (Exception t)
            {
                throw Exec.WrapJitException(t, rm.Method);
            }
            finally
            {
                if (ir != null) ReturnI(ir);
                if (lr != null) ReturnL(lr);
                if (fr != null) ReturnF(fr);
                if (dr != null) ReturnD(dr);
                if (or != null) ReturnO(or, rm.ObjCount);
            }
        }

        // =====================================================================
        // Tier 1: optimizing pass over the RegisterIR stream (hot methods only).
        // Input is the baseline RegMethod (already peephole-optimized by tier 0).
        // The pass works on a private copy, so tier-0 code and its switch tables
        // stay untouched and can keep running on other threads.
        //   - jump threading (branch -> goto chains), goto-to-next removal
        //   - block-local constant propagation, folding and strength reduction
        //     (CONST+op -> op-with-constant forms, constant branches folded)
        //   - block-local copy propagation for int registers
        //   - global liveness, dead pure-definition elimination, unreachable code removal
        //   - compaction with branch and switch target remapping
        // =====================================================================

        // Register classes: 0=int 1=long 2=float 3=double 4=object.
        private static readonly int[] ConvSrcCls = { 0, 0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 3 };
        private static readonly int[] ConvDstCls = { 1, 2, 3, 0, 2, 3, 0, 1, 3, 0, 1, 2 };
        private static readonly int[] ElemCls = { 0, 1, 2, 3, 4, 0, 0, 0 };

        private static int RegClassOf(JType t)
        {
            switch (t)
            {
                case JType.Int: return 0;
                case JType.Long: return 1;
                case JType.Float: return 2;
                case JType.Double: return 3;
                default: return 4;
            }
        }

        // Describes the operands of one RegInsn: aC/bC = class of the register read by A/B (-1 = not a register),
        // dC = class of D, dRole = 0 none, 1 write, 2 read (store value), 3 read and write.
        // Returns false for an opcode this pass does not know, which makes tier 1 give up on the method.
        private static bool DescribeOperands(RegInsn ins, out int aC, out int bC, out int dC, out int dRole)
        {
            int op = ins.Op;
            aC = -1; bC = -1; dC = -1; dRole = 0;
            if (op == R_NOP || op == R_CHKSTOP || op == R_GOTO || op == R_RET_V) return true;
            if (op >= R_MOV_I && op <= R_MOV_O) { aC = op - R_MOV_I; dC = aC; dRole = 1; return true; }
            if (op >= R_CONST_I && op <= R_CONST_O) { dC = op - R_CONST_I; dRole = 1; return true; }
            if (op >= R_IADD && op <= R_IUSHR) { aC = 0; bC = 0; dC = 0; dRole = 1; return true; }
            if (op >= R_IADDC && op <= R_IUSHRC) { aC = 0; dC = 0; dRole = 1; return true; }
            if (op == R_IINC || op == R_IINC_GOTO) { dC = 0; dRole = 3; return true; }
            if (op >= R_LADD && op <= R_LUSHR)
            {
                aC = 1; bC = op >= R_LSHL ? 0 : 1; dC = 1; dRole = 1; return true;
            }
            if (op >= R_FADD && op <= R_FREM) { aC = 2; bC = 2; dC = 2; dRole = 1; return true; }
            if (op >= R_DADD && op <= R_DREM) { aC = 3; bC = 3; dC = 3; dRole = 1; return true; }
            if (op >= R_INEG && op <= R_DNEG) { aC = op - R_INEG; dC = aC; dRole = 1; return true; }
            if (op >= R_I2L && op <= R_D2F)
            {
                aC = ConvSrcCls[op - R_I2L]; dC = ConvDstCls[op - R_I2L]; dRole = 1; return true;
            }
            if (op == R_I2B || op == R_I2C || op == R_I2S) { aC = 0; dC = 0; dRole = 1; return true; }
            if (op >= R_LCMP && op <= R_DCMPG)
            {
                if (op == R_LCMP) { aC = 1; bC = 1; }
                else if (op == R_FCMPL || op == R_FCMPG) { aC = 2; bC = 2; }
                else { aC = 3; bC = 3; }
                dC = 0; dRole = 1; return true;
            }
            if (op >= R_IALOAD && op <= R_SALOAD) { aC = 4; bC = 0; dC = ElemCls[op - R_IALOAD]; dRole = 1; return true; }
            if (op >= R_IASTORE && op <= R_SASTORE) { aC = 4; bC = 0; dC = ElemCls[op - R_IASTORE]; dRole = 2; return true; }
            if (op == R_ARRAYLEN) { aC = 4; dC = 0; dRole = 1; return true; }
            if (op == R_NEWARRAY || op == R_ANEWARRAY) { aC = 0; dC = 4; dRole = 1; return true; }
            if (op == R_CHECKCAST) { aC = 4; dC = 4; dRole = 1; return true; }
            if (op == R_INSTANCEOF) { aC = 4; dC = 0; dRole = 1; return true; }
            if (op >= R_IFZ_BASE && op < R_IFZ_BASE + 6) { aC = 0; return true; }
            if (op >= R_IFICMP_BASE && op < R_IFICMP_BASE + 6) { aC = 0; bC = 0; return true; }
            if (op >= R_IFICMPC_BASE && op < R_IFICMPC_BASE + 6) { aC = 0; return true; }
            if (op == R_IFACMPEQ || op == R_IFACMPNE) { aC = 4; bC = 4; return true; }
            if (op == R_IFNULL || op == R_IFNONNULL) { aC = 4; return true; }
            if (op == R_TABLESWITCH || op == R_LOOKUPSWITCH) { aC = 0; return true; }
            if (op >= R_RET_I && op <= R_RET_O) { aC = op - R_RET_I; return true; }
            if (op == R_GETSTATIC) { dC = RegClassOf((JType)ins.Flags); dRole = 1; return true; }
            if (op == R_PUTSTATIC) { aC = RegClassOf((JType)ins.Flags); return true; }
            if (op == R_GETFIELD) { aC = 4; dC = RegClassOf((JType)ins.Flags); dRole = 1; return true; }
            if (op == R_PUTFIELD) { aC = 4; bC = RegClassOf((JType)ins.Flags); return true; }
            if (op == R_INVOKE) return true; // operands come from RegInvokeInfo, see InsnAccess
            if (op >= R_IINC_IF_BASE && op < R_IINC_IF_BASE + 6) { dC = 0; dRole = 3; return true; }
            if (op >= R_IINC_IF_REG_BASE && op < R_IINC_IF_REG_BASE + 6) { aC = 0; dC = 0; dRole = 3; return true; }
            return false;
        }

        // Side-effect free and cannot throw: may be deleted when its result is dead.
        private static bool IsPureOp(byte op)
        {
            if (op >= R_MOV_I && op <= R_CONST_O) return true;
            if (op >= R_IADD && op <= R_IUSHR) return op != R_IDIV && op != R_IREM;
            if (op >= R_IADDC && op <= R_IUSHRC) return true;
            if (op == R_IINC) return true;
            if (op >= R_LADD && op <= R_LUSHR) return op != R_LDIV && op != R_LREM;
            if (op >= R_FADD && op <= R_DNEG) return true;
            if (op >= R_I2L && op <= R_I2S) return true;
            if (op >= R_LCMP && op <= R_DCMPG) return true;
            return false;
        }

        private static bool IsCondBranchOp(byte op)
        {
            return IsBranchOp(op) && op != R_GOTO && op != R_IINC_GOTO;
        }

        // Dense register numbering: class c register i has id off[c] + i.
        private static void InsnAccess(RegInsn ins, int[] off, List<int> reads, out int write)
        {
            write = -1;
            reads.Clear();
            if (ins.Op == R_INVOKE)
            {
                var info = (RegInvokeInfo)ins.Obj;
                if (info.ByteOp != 184 && info.RecvReg >= 0) reads.Add(off[4] + info.RecvReg);
                for (int a = 0; a < info.ArgRegs.Length; a++)
                    reads.Add(off[RegClassOf(info.ArgTypes[a])] + info.ArgRegs[a]);
                if (ins.D >= 0) write = off[RegClassOf(info.RetType)] + ins.D;
                return;
            }
            int aC, bC, dC, dRole;
            DescribeOperands(ins, out aC, out bC, out dC, out dRole);
            if (aC >= 0 && ins.A >= 0) reads.Add(off[aC] + ins.A);
            if (bC >= 0 && ins.B >= 0) reads.Add(off[bC] + ins.B);
            if (dC >= 0 && ins.D >= 0)
            {
                if (dRole == 2 || dRole == 3) reads.Add(off[dC] + ins.D);
                if (dRole == 1 || dRole == 3) write = off[dC] + ins.D;
            }
        }

        private sealed class RegBlocks
        {
            public int Count;
            public int[] Start;
            public int[] End;
            public int[] BlockOf;
            public int[][] Succ;
        }

        private static int ResolveJumpTarget(RegInsn[] code, int t)
        {
            int hops = 0;
            while ((uint)t < (uint)code.Length && code[t].Op == R_GOTO && hops < 8)
            {
                t = code[t].Imm;
                hops++;
            }
            return t;
        }

        private static RegBlocks BuildRegBlocks(RegInsn[] code)
        {
            int n = code.Length;
            var leader = new bool[n + 1];
            leader[0] = true;
            for (int i = 0; i < n; i++)
            {
                byte op = code[i].Op;
                if (IsBranchOp(op))
                {
                    int t = code[i].Imm;
                    if ((uint)t < (uint)n) leader[t] = true;
                    leader[i + 1] = true;
                }
                else if (op == R_TABLESWITCH || op == R_LOOKUPSWITCH)
                {
                    var sw = (RegSwitchInfo)code[i].Obj;
                    leader[sw.DefaultTarget] = true;
                    for (int j = 0; j < sw.Targets.Length; j++) leader[sw.Targets[j]] = true;
                    leader[i + 1] = true;
                }
                else if (op >= R_RET_I && op <= R_RET_V)
                {
                    leader[i + 1] = true;
                }
            }

            var blockOf = new int[n];
            var starts = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (leader[i]) starts.Add(i);
                blockOf[i] = starts.Count - 1;
            }
            int nb = starts.Count;
            var rb = new RegBlocks { Count = nb, Start = starts.ToArray(), End = new int[nb], BlockOf = blockOf, Succ = new int[nb][] };
            for (int b = 0; b < nb; b++)
                rb.End[b] = b + 1 < nb ? starts[b + 1] : n;

            for (int b = 0; b < nb; b++)
            {
                int last = rb.End[b] - 1;
                byte op = code[last].Op;
                var succ = new List<int>(2);
                if (op == R_GOTO || op == R_IINC_GOTO)
                {
                    succ.Add(blockOf[code[last].Imm]);
                }
                else if (IsCondBranchOp(op))
                {
                    succ.Add(blockOf[code[last].Imm]);
                    if (b + 1 < nb) succ.Add(b + 1);
                }
                else if (op == R_TABLESWITCH || op == R_LOOKUPSWITCH)
                {
                    var sw = (RegSwitchInfo)code[last].Obj;
                    AddUniqueBlock(succ, blockOf[sw.DefaultTarget]);
                    for (int j = 0; j < sw.Targets.Length; j++) AddUniqueBlock(succ, blockOf[sw.Targets[j]]);
                }
                else if (op >= R_RET_I && op <= R_RET_V)
                {
                    // no successors
                }
                else if (b + 1 < nb)
                {
                    succ.Add(b + 1);
                }
                rb.Succ[b] = succ.ToArray();
            }
            return rb;
        }

        private static void AddUniqueBlock(List<int> list, int b)
        {
            if (!list.Contains(b)) list.Add(b);
        }

        private static void CloneSwitchTables(RegInsn[] code)
        {
            for (int i = 0; i < code.Length; i++)
            {
                if (code[i].Op != R_TABLESWITCH && code[i].Op != R_LOOKUPSWITCH) continue;
                var sw = (RegSwitchInfo)code[i].Obj;
                code[i].Obj = new RegSwitchInfo
                {
                    Low = sw.Low,
                    DefaultTarget = sw.DefaultTarget,
                    Keys = sw.Keys,
                    Targets = (int[])sw.Targets.Clone()
                };
            }
        }

        private static void ThreadJumps(RegInsn[] code)
        {
            for (int i = 0; i < code.Length; i++)
            {
                byte op = code[i].Op;
                if (IsBranchOp(op))
                {
                    code[i].Imm = ResolveJumpTarget(code, code[i].Imm);
                }
                else if (op == R_TABLESWITCH || op == R_LOOKUPSWITCH)
                {
                    var sw = (RegSwitchInfo)code[i].Obj;
                    sw.DefaultTarget = ResolveJumpTarget(code, sw.DefaultTarget);
                    for (int j = 0; j < sw.Targets.Length; j++) sw.Targets[j] = ResolveJumpTarget(code, sw.Targets[j]);
                }
            }
        }

        private static bool IntCompare(int cmp, int a, int b)
        {
            switch (cmp)
            {
                case 0: return a == b;
                case 1: return a != b;
                case 2: return a < b;
                case 3: return a >= b;
                case 4: return a > b;
                default: return a <= b;
            }
        }

        // Mirror of a comparison with its operands swapped: a < b  <=>  b > a.
        private static int SwapCompare(int cmp)
        {
            switch (cmp)
            {
                case 2: return 4;
                case 3: return 5;
                case 4: return 2;
                case 5: return 3;
                default: return cmp;
            }
        }

        private static RegInsn ConstIntInsn(short d, int v)
        {
            return new RegInsn { Op = R_CONST_I, D = d, Imm = v };
        }

        private static RegInsn BranchFoldInsn(RegInsn ins, bool taken)
        {
            return taken ? new RegInsn { Op = R_GOTO, Imm = ins.Imm } : new RegInsn { Op = R_NOP };
        }

        // Folds one int instruction given which int operands are known constants.
        // Returns the replacement (or the same instruction when nothing applies).
        private static RegInsn FoldIntInsn(RegInsn ins, bool kA, int vA, bool kB, int vB)
        {
            int op = ins.Op;
            switch (op)
            {
                case R_MOV_I:
                    if (kA) return ConstIntInsn(ins.D, vA);
                    break;
                case R_IADD:
                    if (kA && kB) return ConstIntInsn(ins.D, unchecked(vA + vB));
                    if (kB) return new RegInsn { Op = R_IADDC, D = ins.D, A = ins.A, Imm = vB };
                    if (kA) return new RegInsn { Op = R_IADDC, D = ins.D, A = ins.B, Imm = vA };
                    break;
                case R_ISUB:
                    if (kA && kB) return ConstIntInsn(ins.D, unchecked(vA - vB));
                    if (kB) return new RegInsn { Op = R_ISUBC, D = ins.D, A = ins.A, Imm = vB };
                    break;
                case R_IMUL:
                    if (kA && kB) return ConstIntInsn(ins.D, unchecked(vA * vB));
                    if (kB) return new RegInsn { Op = R_IMULC, D = ins.D, A = ins.A, Imm = vB };
                    if (kA) return new RegInsn { Op = R_IMULC, D = ins.D, A = ins.B, Imm = vA };
                    break;
                case R_IDIV:
                    if (kA && kB && vB != 0)
                        return ConstIntInsn(ins.D, (vA == int.MinValue && vB == -1) ? int.MinValue : vA / vB);
                    break;
                case R_IREM:
                    if (kA && kB && vB != 0)
                        return ConstIntInsn(ins.D, (vA == int.MinValue && vB == -1) ? 0 : vA % vB);
                    break;
                case R_IAND:
                    if (kA && kB) return ConstIntInsn(ins.D, vA & vB);
                    if (kB) return new RegInsn { Op = R_IANDC, D = ins.D, A = ins.A, Imm = vB };
                    if (kA) return new RegInsn { Op = R_IANDC, D = ins.D, A = ins.B, Imm = vA };
                    break;
                case R_IOR:
                    if (kA && kB) return ConstIntInsn(ins.D, vA | vB);
                    break;
                case R_IXOR:
                    if (kA && kB) return ConstIntInsn(ins.D, vA ^ vB);
                    break;
                case R_ISHL:
                    if (kA && kB) return ConstIntInsn(ins.D, vA << (vB & 31));
                    if (kB) return new RegInsn { Op = R_ISHLC, D = ins.D, A = ins.A, Imm = vB };
                    break;
                case R_ISHR:
                    if (kA && kB) return ConstIntInsn(ins.D, vA >> (vB & 31));
                    if (kB) return new RegInsn { Op = R_ISHRC, D = ins.D, A = ins.A, Imm = vB };
                    break;
                case R_IUSHR:
                    if (kA && kB) return ConstIntInsn(ins.D, (int)((uint)vA >> (vB & 31)));
                    if (kB) return new RegInsn { Op = R_IUSHRC, D = ins.D, A = ins.A, Imm = vB };
                    break;
                case R_IADDC:
                    if (kA) return ConstIntInsn(ins.D, unchecked(vA + ins.Imm));
                    break;
                case R_ISUBC:
                    if (kA) return ConstIntInsn(ins.D, unchecked(vA - ins.Imm));
                    break;
                case R_IMULC:
                    if (kA) return ConstIntInsn(ins.D, unchecked(vA * ins.Imm));
                    break;
                case R_IANDC:
                    if (kA) return ConstIntInsn(ins.D, vA & ins.Imm);
                    break;
                case R_ISHLC:
                    if (kA) return ConstIntInsn(ins.D, vA << (ins.Imm & 31));
                    break;
                case R_ISHRC:
                    if (kA) return ConstIntInsn(ins.D, vA >> (ins.Imm & 31));
                    break;
                case R_IUSHRC:
                    if (kA) return ConstIntInsn(ins.D, (int)((uint)vA >> (ins.Imm & 31)));
                    break;
                case R_IINC:
                    if (kA) return ConstIntInsn(ins.D, unchecked(vA + ins.Imm)); // kA holds the known value of D
                    break;
                case R_INEG:
                    if (kA) return ConstIntInsn(ins.D, unchecked(-vA));
                    break;
                case R_I2B:
                    if (kA) return ConstIntInsn(ins.D, unchecked((sbyte)vA));
                    break;
                case R_I2C:
                    if (kA) return ConstIntInsn(ins.D, unchecked((char)vA));
                    break;
                case R_I2S:
                    if (kA) return ConstIntInsn(ins.D, unchecked((short)vA));
                    break;
                case R_TABLESWITCH:
                {
                    if (!kA) break;
                    var sw = (RegSwitchInfo)ins.Obj;
                    int idx = vA - sw.Low;
                    int tgt = ((uint)idx < (uint)sw.Targets.Length) ? sw.Targets[idx] : sw.DefaultTarget;
                    return new RegInsn { Op = R_GOTO, Imm = tgt };
                }
                case R_LOOKUPSWITCH:
                {
                    if (!kA) break;
                    var sw = (RegSwitchInfo)ins.Obj;
                    int tgt = sw.DefaultTarget;
                    for (int k = 0; k < sw.Keys.Length; k++)
                        if (sw.Keys[k] == vA) { tgt = sw.Targets[k]; break; }
                    return new RegInsn { Op = R_GOTO, Imm = tgt };
                }
                default:
                    break;
            }

            if (op >= R_IFZ_BASE && op < R_IFZ_BASE + 6)
            {
                if (kA) return BranchFoldInsn(ins, IntCompare(op - R_IFZ_BASE, vA, 0));
                return ins;
            }
            if (op >= R_IFICMP_BASE && op < R_IFICMP_BASE + 6)
            {
                int cmp = op - R_IFICMP_BASE;
                if (kA && kB) return BranchFoldInsn(ins, IntCompare(cmp, vA, vB));
                if (kB) return new RegInsn { Op = (byte)(R_IFICMPC_BASE + cmp), A = ins.A, Imm = ins.Imm, Imm2 = vB };
                if (kA) return new RegInsn { Op = (byte)(R_IFICMPC_BASE + SwapCompare(cmp)), A = ins.B, Imm = ins.Imm, Imm2 = vA };
                return ins;
            }
            if (op >= R_IFICMPC_BASE && op < R_IFICMPC_BASE + 6)
            {
                if (kA) return BranchFoldInsn(ins, IntCompare(op - R_IFICMPC_BASE, vA, ins.Imm2));
                return ins;
            }
            return ins;
        }

        private static void KillIntReg(int d, bool[] kI, int[] cp, int nI)
        {
            kI[d] = false;
            cp[d] = -1;
            for (int x = 0; x < nI; x++)
                if (cp[x] == d) cp[x] = -1;
        }

        // Block-local constant and copy propagation over int registers.
        // Rewrites the code array in place. Returns false when an opcode is unknown.
        private static bool PropagateIntConstCopy(RegInsn[] code, RegBlocks rb, int nI)
        {
            var kI = new bool[nI];
            var vI = new int[nI];
            var cp = new int[nI];
            for (int b = 0; b < rb.Count; b++)
            {
                Array.Clear(kI, 0, nI);
                for (int x = 0; x < nI; x++) cp[x] = -1;
                for (int i = rb.Start[b]; i < rb.End[b]; i++)
                {
                    RegInsn ins = code[i];
                    int aC, bC, dC, dRole;
                    if (!DescribeOperands(ins, out aC, out bC, out dC, out dRole)) return false;

                    // Copy propagation: read through the copy source while it is still valid.
                    if (aC == 0 && ins.A >= 0 && cp[ins.A] >= 0) ins.A = (short)cp[ins.A];
                    if (bC == 0 && ins.B >= 0 && cp[ins.B] >= 0) ins.B = (short)cp[ins.B];
                    if (dRole == 2 && dC == 0 && ins.D >= 0 && cp[ins.D] >= 0) ins.D = (short)cp[ins.D];

                    // Constant folding and strength reduction. IINC reads its own destination.
                    bool kA, kB;
                    int vA, vB;
                    if (ins.Op == R_IINC)
                    {
                        kA = ins.D >= 0 && kI[ins.D];
                        vA = kA ? vI[ins.D] : 0;
                        kB = false; vB = 0;
                    }
                    else
                    {
                        kA = aC == 0 && ins.A >= 0 && kI[ins.A];
                        vA = kA ? vI[ins.A] : 0;
                        kB = bC == 0 && ins.B >= 0 && kI[ins.B];
                        vB = kB ? vI[ins.B] : 0;
                    }
                    RegInsn folded = FoldIntInsn(ins, kA, vA, kB, vB);
                    if (folded.Op == R_MOV_I && folded.A == folded.D) folded = new RegInsn { Op = R_NOP };
                    ins = folded;
                    code[i] = ins;

                    // State update for the final instruction.
                    if (ins.Op == R_INVOKE)
                    {
                        var info = (RegInvokeInfo)ins.Obj;
                        if (ins.D >= 0 && RegClassOf(info.RetType) == 0) KillIntReg(ins.D, kI, cp, nI);
                        continue;
                    }
                    if (!DescribeOperands(ins, out aC, out bC, out dC, out dRole)) return false;
                    if (dC != 0 || (dRole != 1 && dRole != 3) || ins.D < 0) continue;
                    int d = ins.D;
                    if (ins.Op == R_CONST_I)
                    {
                        KillIntReg(d, kI, cp, nI);
                        kI[d] = true;
                        vI[d] = ins.Imm;
                    }
                    else if (ins.Op == R_MOV_I)
                    {
                        KillIntReg(d, kI, cp, nI);
                        cp[d] = ins.A;
                    }
                    else
                    {
                        KillIntReg(d, kI, cp, nI);
                    }
                }
            }
            return true;
        }

        private static bool IsIntCondHead(byte op)
        {
            return (op >= R_IFZ_BASE && op < R_IFZ_BASE + 6)
                || (op >= R_IFICMP_BASE && op < R_IFICMP_BASE + 6)
                || (op >= R_IFICMPC_BASE && op < R_IFICMPC_BASE + 6);
        }

        // Negation of a comparison: eq<->ne, lt<->ge, gt<->le.
        private static int NegateCompare(int c)
        {
            switch (c)
            {
                case 0: return 1;
                case 1: return 0;
                case 2: return 3;
                case 3: return 2;
                case 4: return 5;
                default: return 4;
            }
        }

        // Loop rotation. A backward goto (or iinc+goto) to a loop head whose only instruction is an int
        // compare-and-branch to the loop exit is replaced by a copy of that test with the sense inverted,
        // branching back into the body. The head itself stays, so the first test still runs before the body.
        // An iinc+goto is fused with the test into one IINC_IF op when the test compares the incremented
        // register, which removes one dispatch per iteration. Only applied when the loop exit directly
        // follows the back edge, so no extra jump is needed.
        private static void RotateLoops(RegInsn[] code)
        {
            int n = code.Length;
            for (int i = 0; i < n - 1; i++)
            {
                byte op = code[i].Op;
                if (op != R_GOTO && op != R_IINC_GOTO) continue;
                int t = code[i].Imm;
                if ((uint)t >= (uint)i) continue; // backward edges only
                RegInsn h = code[t];
                if (!IsIntCondHead(h.Op) || h.Imm != i + 1) continue;

                int cmp; byte bas;
                if (h.Op >= R_IFZ_BASE && h.Op < R_IFZ_BASE + 6) { bas = R_IFZ_BASE; cmp = h.Op - bas; }
                else if (h.Op >= R_IFICMP_BASE && h.Op < R_IFICMP_BASE + 6) { bas = R_IFICMP_BASE; cmp = h.Op - bas; }
                else { bas = R_IFICMPC_BASE; cmp = h.Op - bas; }
                int neg = NegateCompare(cmp);

                if (op == R_GOTO)
                {
                    code[i] = new RegInsn { Op = (byte)(bas + neg), A = h.A, B = h.B, Imm = t + 1, Imm2 = h.Imm2 };
                    continue;
                }

                // IINC_GOTO: D += inc; goto head. Fuse with the head test when it compares D.
                short d = code[i].D;
                int inc = code[i].A;
                if (inc < short.MinValue || inc > short.MaxValue) continue;
                if (bas == R_IFZ_BASE && h.A == d)
                {
                    code[i] = new RegInsn { Op = (byte)(R_IINC_IF_BASE + neg), D = d, B = (short)inc, Imm = t + 1, Imm2 = 0 };
                }
                else if (bas == R_IFICMPC_BASE && h.A == d)
                {
                    code[i] = new RegInsn { Op = (byte)(R_IINC_IF_BASE + neg), D = d, B = (short)inc, Imm = t + 1, Imm2 = h.Imm2 };
                }
                else if (bas == R_IFICMP_BASE && h.A == d)
                {
                    code[i] = new RegInsn { Op = (byte)(R_IINC_IF_REG_BASE + neg), D = d, A = h.B, B = (short)inc, Imm = t + 1 };
                }
                else if (bas == R_IFICMP_BASE && h.B == d)
                {
                    code[i] = new RegInsn { Op = (byte)(R_IINC_IF_REG_BASE + SwapCompare(neg)), D = d, A = h.A, B = (short)inc, Imm = t + 1 };
                }
            }
        }

        // Superinstructions: fused pairs produced by FuseSuperinstructions. Run last in the tier-1 pipeline,
        // so the liveness analysis never has to model their extra operand.
        //   R_IMAC      D = A*B + Imm(reg)
        //   R_IMACK     D = A*B + Imm
        //   R_IMULKADD  D = A*Imm + B(reg)
        //   R_IMULKADDK D = A*Imm + Imm2
        // Fuses (producer, consumer) when the producer writes a register read only by the consumer, and no
        // branch targets the consumer. Returns nothing; rewrites code in place.
        private static void FuseSuperinstructions(RegInsn[] code, int[] off, int total)
        {
            int n = code.Length;
            var isTarget = new bool[n + 1];
            for (int i = 0; i < n; i++)
            {
                byte op = code[i].Op;
                if (IsBranchOp(op) && (uint)code[i].Imm < (uint)n) isTarget[code[i].Imm] = true;
                else if (op == R_TABLESWITCH || op == R_LOOKUPSWITCH)
                {
                    var sw = (RegSwitchInfo)code[i].Obj;
                    isTarget[sw.DefaultTarget] = true;
                    for (int j = 0; j < sw.Targets.Length; j++) isTarget[sw.Targets[j]] = true;
                }
            }

            var readCount = new int[total];
            var reads = new List<int>(8);
            for (int i = 0; i < n; i++)
            {
                int w;
                InsnAccess(code[i], off, reads, out w);
                foreach (int r in reads) readCount[r]++;
            }

            for (int i = 0; i + 1 < n; i++)
            {
                if (isTarget[i + 1]) continue;
                RegInsn p = code[i];
                RegInsn c = code[i + 1];
                if (p.Op == R_NOP || c.Op == R_NOP) continue;
                int t = off[0] + p.D; // producer result (int register)
                if (p.D < 0 || readCount[t] != 1) continue;

                if (p.Op == R_IMUL && c.Op == R_IADD && (c.A == p.D || c.B == p.D) && c.D >= 0)
                {
                    short other = c.A == p.D ? c.B : c.A;
                    if (c.A == p.D && c.B == p.D) continue;
                    code[i] = new RegInsn { Op = R_NOP };
                    code[i + 1] = new RegInsn { Op = R_IMAC, D = c.D, A = p.A, B = p.B, Imm = other };
                    i++;
                }
                else if (p.Op == R_IMUL && c.Op == R_IADDC && c.A == p.D && c.D >= 0)
                {
                    code[i] = new RegInsn { Op = R_NOP };
                    code[i + 1] = new RegInsn { Op = R_IMACK, D = c.D, A = p.A, B = p.B, Imm = c.Imm };
                    i++;
                }
                else if (p.Op == R_IMULC && c.Op == R_IADD && (c.A == p.D || c.B == p.D) && c.D >= 0)
                {
                    short other = c.A == p.D ? c.B : c.A;
                    if (c.A == p.D && c.B == p.D) continue;
                    code[i] = new RegInsn { Op = R_NOP };
                    code[i + 1] = new RegInsn { Op = R_IMULKADD, D = c.D, A = p.A, B = other, Imm = p.Imm };
                    i++;
                }
                else if (p.Op == R_IMULC && c.Op == R_IADDC && c.A == p.D && c.D >= 0)
                {
                    code[i] = new RegInsn { Op = R_NOP };
                    code[i + 1] = new RegInsn { Op = R_IMULKADDK, D = c.D, A = p.A, Imm = p.Imm, Imm2 = c.Imm };
                    i++;
                }
                else if (p.Op == R_IADDC && c.Op == R_IADDC && c.A == p.D && c.D >= 0)
                {
                    // Constant reassociation: (a + k1) + k2 = a + (k1 + k2).
                    code[i] = new RegInsn { Op = R_NOP };
                    code[i + 1] = new RegInsn { Op = R_IADDC, D = c.D, A = p.A, Imm = unchecked(p.Imm + c.Imm) };
                    i++;
                }
            }
        }

        // Global liveness over the RegisterIR stream: pure instructions whose result is dead become NOPs,
        // and blocks unreachable from the entry are cleared. Returns false when an opcode is unknown.
        private static bool EliminateDeadCode(RegInsn[] code, int[] off, int totalRegs)
        {
            int n = code.Length;
            RegBlocks rb = BuildRegBlocks(code);
            int nb = rb.Count;
            int words = (totalRegs + 63) >> 6;
            var reads = new List<int>(8);
            var insReads = new int[n][];
            var insWrite = new int[n];
            for (int i = 0; i < n; i++)
            {
                int w;
                InsnAccess(code[i], off, reads, out w);
                insReads[i] = reads.ToArray();
                insWrite[i] = w;
            }

            var liveIn = new ulong[nb][];
            var liveOut = new ulong[nb][];
            for (int b = 0; b < nb; b++)
            {
                liveIn[b] = new ulong[words];
                liveOut[b] = new ulong[words];
            }
            bool changed = true;
            var live = new ulong[words];
            while (changed)
            {
                changed = false;
                for (int b = nb - 1; b >= 0; b--)
                {
                    var outSet = liveOut[b];
                    for (int w = 0; w < words; w++) outSet[w] = 0;
                    foreach (int s in rb.Succ[b])
                        for (int w = 0; w < words; w++) outSet[w] |= liveIn[s][w];

                    Array.Copy(outSet, live, words);
                    for (int i = rb.End[b] - 1; i >= rb.Start[b]; i--)
                    {
                        int d = insWrite[i];
                        if (d >= 0) live[d >> 6] &= ~(1UL << (d & 63));
                        foreach (int u in insReads[i]) live[u >> 6] |= 1UL << (u & 63);
                    }
                    var inSet = liveIn[b];
                    for (int w = 0; w < words; w++)
                    {
                        if (inSet[w] != live[w]) { inSet[w] = live[w]; changed = true; }
                    }
                }
            }

            // Reachability from the entry block.
            var reachable = new bool[nb];
            var stack = new Stack<int>();
            if (nb > 0) { reachable[0] = true; stack.Push(0); }
            while (stack.Count > 0)
            {
                int b = stack.Pop();
                foreach (int s in rb.Succ[b])
                    if (!reachable[s]) { reachable[s] = true; stack.Push(s); }
            }

            for (int b = 0; b < nb; b++)
            {
                if (!reachable[b])
                {
                    for (int i = rb.Start[b]; i < rb.End[b]; i++) code[i] = new RegInsn { Op = R_NOP };
                    continue;
                }
                var l = new ulong[words];
                Array.Copy(liveOut[b], l, words);
                for (int i = rb.End[b] - 1; i >= rb.Start[b]; i--)
                {
                    int d = insWrite[i];
                    if (d >= 0 && (l[d >> 6] & (1UL << (d & 63))) == 0 && IsPureOp(code[i].Op))
                    {
                        // Result is dead and the instruction has no other effect: delete it, and do not
                        // count its operands as live (they may become dead as well).
                        code[i] = new RegInsn { Op = R_NOP };
                        continue;
                    }
                    if (d >= 0) l[d >> 6] &= ~(1UL << (d & 63));
                    foreach (int u in insReads[i]) l[u >> 6] |= 1UL << (u & 63);
                }
            }
            return true;
        }

        // Removes NOPs and gotos to the next instruction, then remaps branch and switch targets.
        private static RegInsn[] CompactTier1(RegInsn[] code)
        {
            int n = code.Length;
            for (int i = 0; i < n; i++)
                if (code[i].Op == R_GOTO && code[i].Imm == i + 1) code[i] = new RegInsn { Op = R_NOP };

            var remap = new int[n + 1];
            int outLen = 0;
            for (int i = 0; i < n; i++)
            {
                remap[i] = outLen;
                if (code[i].Op != R_NOP) outLen++;
            }
            remap[n] = outLen;

            var outCode = new RegInsn[outLen];
            int w = 0;
            for (int i = 0; i < n; i++)
            {
                if (code[i].Op == R_NOP) continue;
                RegInsn insn = code[i];
                if (IsBranchOp(insn.Op))
                {
                    insn.Imm = remap[insn.Imm];
                }
                else if (insn.Op == R_TABLESWITCH || insn.Op == R_LOOKUPSWITCH)
                {
                    var sw = (RegSwitchInfo)insn.Obj;
                    var targets = new int[sw.Targets.Length];
                    for (int j = 0; j < targets.Length; j++) targets[j] = remap[sw.Targets[j]];
                    insn.Obj = new RegSwitchInfo
                    {
                        Low = sw.Low,
                        DefaultTarget = remap[sw.DefaultTarget],
                        Keys = sw.Keys,
                        Targets = targets
                    };
                }
                outCode[w++] = insn;
            }
            return outCode;
        }

        // Builds the tier-1 version of a RegisterIR method, or null when the method cannot be optimized.
        internal static RegMethod OptimizeTier1(RegMethod src)
        {
            if (src == null || src.Code == null || src.Code.Length == 0) return null;
            try
            {
                var code = (RegInsn[])src.Code.Clone();
                int[] cnt = { src.IntCount, src.LongCount, src.FloatCount, src.DoubleCount, src.ObjCount };
                var off = new int[5];
                for (int c = 1; c < 5; c++) off[c] = off[c - 1] + cnt[c - 1];
                int total = off[4] + cnt[4];

                CloneSwitchTables(code);
                for (int round = 0; round < 2; round++)
                {
                    ThreadJumps(code);
                    RegBlocks rb = BuildRegBlocks(code);
                    if (!PropagateIntConstCopy(code, rb, cnt[0])) return null;
                    RotateLoops(code);
                    if (!EliminateDeadCode(code, off, total)) return null;
                }
                ThreadJumps(code);
                FuseSuperinstructions(code, off, total);
                code = CompactTier1(code);
                if (code.Length == 0) return null;

                return new RegMethod
                {
                    Method = src.Method,
                    Code = code,
                    IntCount = src.IntCount,
                    LongCount = src.LongCount,
                    FloatCount = src.FloatCount,
                    DoubleCount = src.DoubleCount,
                    ObjCount = src.ObjCount,
                    ParamLocalIdx = src.ParamLocalIdx,
                    ParamRegIdx = src.ParamRegIdx,
                    ParamTypes = src.ParamTypes,
                    LongConsts = src.LongConsts,
                    FloatConsts = src.FloatConsts,
                    DoubleConsts = src.DoubleConsts
                };
            }
            catch (Exception)
            {
                return null;
            }
        }

        // =====================================================================
        // Backend 2: ExpressionTree Native JIT (desktop CoreCLR)
        // =====================================================================

        private sealed class StackPool
        {
            public readonly Dictionary<long, ParameterExpression> Vars = new Dictionary<long, ParameterExpression>();
            public readonly List<ParameterExpression> AllVars = new List<ParameterExpression>();

            public ParameterExpression Get(int depth, JType t)
            {
                if (t == JType.Null) t = JType.Obj;
                long key = ((long)depth << 8) | (byte)t;
                ParameterExpression v;
                if (!Vars.TryGetValue(key, out v))
                {
                    v = Expression.Variable(ClrType(t), "s" + depth + "_" + t);
                    Vars[key] = v;
                    AllVars.Add(v);
                }
                return v;
            }
        }

        private static Func<Vm, Slot[], object> BuildExpression(
            JMethod m,
            Exec.DecodedInsn[] insns,
            JType[][] stackIn,
            JType[] localTypes,
            bool[] reachable,
            bool[] isTarget,
            bool[] isBackTarget)
        {
            var vmParam = Expression.Parameter(typeof(Vm), "vm");
            var slotsParam = Expression.Parameter(typeof(Slot[]), "slots");
            var returnLabel = Expression.Label(typeof(object), "ret");

            var allVars = new List<ParameterExpression>();
            var locals = new ParameterExpression[localTypes.Length];
            var stmts = new List<Expression>(insns.Length * 2);

            for (int i = 0; i < localTypes.Length; i++)
            {
                var lt = localTypes[i];
                if (lt == JType.None) continue;
                if (lt == JType.Null) lt = JType.Obj;
                var v = Expression.Variable(ClrType(lt), "l" + i);
                locals[i] = v;
                allVars.Add(v);
            }

            int li = 0;
            if (!m.IsStatic && locals[li] != null)
            {
                stmts.Add(Expression.Assign(locals[li], Expression.Call(M_SlotObj, Expression.ArrayIndex(slotsParam, Expression.Constant(li)))));
                li++;
            }
            if (m.Params != null)
            {
                for (int p = 0; p < m.Params.Length; p++)
                {
                    var pt = TypeFromDesc(m.Params[p]);
                    if (locals[li] != null)
                        stmts.Add(Expression.Assign(locals[li], UnboxSlot(Expression.ArrayIndex(slotsParam, Expression.Constant(li)), pt)));
                    li++;
                    if (IsCat2(pt)) li++;
                }
            }

            var labels = new LabelTarget[insns.Length];
            for (int i = 0; i < insns.Length; i++)
                if (reachable[i] && isTarget[i]) labels[i] = Expression.Label("L" + i);

            var spPool = new StackPool();
            var stack = new List<JType>(Math.Max(8, m.MaxStack + 4));

            for (int i = 0; i < insns.Length; i++)
            {
                if (!reachable[i]) continue;
                if (labels[i] != null) stmts.Add(Expression.Label(labels[i]));
                if (isBackTarget[i]) stmts.Add(Expression.Call(M_ThrowIfStopped, vmParam));

                stack.Clear();
                var curIn = stackIn[i];
                for (int k = 0; k < curIn.Length; k++) stack.Add(curIn[k]);

                var insn = insns[i];
                int op = insn.Op;

                switch (op)
                {
                    case Exec.OP_ICONST_STORE:
                        stmts.Add(Expression.Assign(locals[insn.Arg1], Expression.Constant(insn.Arg2)));
                        break;
                    case Exec.OP_LOAD_STORE:
                        stmts.Add(Expression.Assign(locals[insn.Arg1], CoerceTo(locals[insn.Arg2], localTypes[insn.Arg1])));
                        break;
                    case Exec.OP_LOAD_ICONST_IADD: Push(stmts, spPool, stack, JType.Int, Expression.Add(locals[insn.Arg1], Expression.Constant(insn.Arg2))); break;
                    case Exec.OP_LOAD_ICONST_ISUB: Push(stmts, spPool, stack, JType.Int, Expression.Subtract(locals[insn.Arg1], Expression.Constant(insn.Arg2))); break;
                    case Exec.OP_LOAD_ICONST_IMUL: Push(stmts, spPool, stack, JType.Int, Expression.Multiply(locals[insn.Arg1], Expression.Constant(insn.Arg2))); break;
                    case Exec.OP_LOAD_ICONST_ISHL: Push(stmts, spPool, stack, JType.Int, Expression.LeftShift(locals[insn.Arg1], Expression.Constant(insn.Arg2 & 31))); break;
                    case Exec.OP_LOAD_ICONST_ISHR: Push(stmts, spPool, stack, JType.Int, Expression.RightShift(locals[insn.Arg1], Expression.Constant(insn.Arg2 & 31))); break;
                    case Exec.OP_LOAD_ICONST_IUSHR: Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.RightShift(Expression.Convert(locals[insn.Arg1], typeof(uint)), Expression.Constant(insn.Arg2 & 31)), typeof(int))); break;
                    case Exec.OP_LOAD_ICONST_IAND: Push(stmts, spPool, stack, JType.Int, Expression.And(locals[insn.Arg1], Expression.Constant(insn.Arg2))); break;
                    case Exec.OP_LOAD_LOAD_IADD: Push(stmts, spPool, stack, JType.Int, Expression.Add(locals[insn.Arg1], locals[insn.Arg2])); break;
                    case Exec.OP_LOAD_LOAD_ISUB: Push(stmts, spPool, stack, JType.Int, Expression.Subtract(locals[insn.Arg1], locals[insn.Arg2])); break;
                    case Exec.OP_LOAD_LOAD_IMUL: Push(stmts, spPool, stack, JType.Int, Expression.Multiply(locals[insn.Arg1], locals[insn.Arg2])); break;
                    case Exec.OP_LOAD_LOAD_IALOAD: Push(stmts, spPool, stack, JType.Int, Expression.ArrayIndex(Expression.Convert(locals[insn.Arg1], typeof(int[])), locals[insn.Arg2])); break;
                    case Exec.OP_LOAD_LOAD_BALOAD: Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.Convert(Expression.ArrayIndex(Expression.Convert(locals[insn.Arg1], typeof(byte[])), locals[insn.Arg2]), typeof(sbyte)), typeof(int))); break;
                    case Exec.OP_LOAD_LOAD_SALOAD: Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.ArrayIndex(Expression.Convert(locals[insn.Arg1], typeof(short[])), locals[insn.Arg2]), typeof(int))); break;
                    case Exec.OP_LOAD_LOAD_AALOAD: Push(stmts, spPool, stack, JType.Obj, Expression.ArrayIndex(Expression.Convert(locals[insn.Arg1], typeof(object[])), locals[insn.Arg2])); break;
                    case Exec.OP_ALOAD0_GETFIELD:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        var ft = TypeFromDesc(fr.Desc);
                        Push(stmts, spPool, stack, ft, UnboxObj(Expression.Call(M_GetField, vmParam, Expression.Constant(fr), locals[0]), ft));
                        break;
                    }
                    case Exec.OP_IINC_GOTO:
                        stmts.Add(Expression.Assign(locals[insn.Arg1], Expression.Add(locals[insn.Arg1], Expression.Constant(insn.Arg2))));
                        stmts.Add(Expression.Goto(labels[insn.Target]));
                        break;
                    case Exec.OP_LOAD_IFZ_BASE:
                    case Exec.OP_LOAD_IFZ_BASE + 1:
                    case Exec.OP_LOAD_IFZ_BASE + 2:
                    case Exec.OP_LOAD_IFZ_BASE + 3:
                    case Exec.OP_LOAD_IFZ_BASE + 4:
                    case Exec.OP_LOAD_IFZ_BASE + 5:
                        stmts.Add(Expression.IfThen(CmpExpr(op - Exec.OP_LOAD_IFZ_BASE, locals[insn.Arg1], Expression.Constant(0)), Expression.Goto(labels[insn.Target])));
                        break;
                    case Exec.OP_LOAD_ICONST_IF_BASE:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 1:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 2:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 3:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 4:
                    case Exec.OP_LOAD_ICONST_IF_BASE + 5:
                        stmts.Add(Expression.IfThen(CmpExpr(op - Exec.OP_LOAD_ICONST_IF_BASE, locals[insn.Arg1], Expression.Constant(insn.Arg2)), Expression.Goto(labels[insn.Target])));
                        break;
                    case Exec.OP_LOAD_LOAD_IF_BASE:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 1:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 2:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 3:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 4:
                    case Exec.OP_LOAD_LOAD_IF_BASE + 5:
                        stmts.Add(Expression.IfThen(CmpExpr(op - Exec.OP_LOAD_LOAD_IF_BASE, locals[insn.Arg1], locals[insn.Arg2]), Expression.Goto(labels[insn.Target])));
                        break;
                    case Exec.OP_ICONST: Push(stmts, spPool, stack, JType.Int, Expression.Constant(insn.Arg1)); break;
                    case Exec.OP_LOAD: Push(stmts, spPool, stack, localTypes[insn.Arg1], locals[insn.Arg1]); break;
                    case Exec.OP_STORE: stmts.Add(Expression.Assign(locals[insn.Arg1], CoerceTo(PopExpr(spPool, stack), localTypes[insn.Arg1]))); break;
                    case Exec.OP_LDC:
                    {
                        object v = insn.Obj;
                        if (v is int) Push(stmts, spPool, stack, JType.Int, Expression.Constant((int)v));
                        else if (v is long) Push(stmts, spPool, stack, JType.Long, Expression.Constant((long)v));
                        else if (v is float) Push(stmts, spPool, stack, JType.Float, Expression.Constant((float)v));
                        else if (v is double) Push(stmts, spPool, stack, JType.Double, Expression.Constant((double)v));
                        else Push(stmts, spPool, stack, v == null ? JType.Null : JType.Obj, Expression.Constant(v, typeof(object)));
                        break;
                    }
                    case 0: break;
                    case 1: Push(stmts, spPool, stack, JType.Null, Expression.Constant(null, typeof(object))); break;
                    case 9: case 10: Push(stmts, spPool, stack, JType.Long, Expression.Constant((long)(op - 9))); break;
                    case 11: case 12: case 13: Push(stmts, spPool, stack, JType.Float, Expression.Constant((float)(op - 11))); break;
                    case 14: case 15: Push(stmts, spPool, stack, JType.Double, Expression.Constant((double)(op - 14))); break;
                    case 46: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.ArrayIndex(Expression.Convert(arr, typeof(int[])), idx)); break; }
                    case 47: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.ArrayIndex(Expression.Convert(arr, typeof(long[])), idx)); break; }
                    case 48: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Float, Expression.ArrayIndex(Expression.Convert(arr, typeof(float[])), idx)); break; }
                    case 49: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Double, Expression.ArrayIndex(Expression.Convert(arr, typeof(double[])), idx)); break; }
                    case 50: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Obj, Expression.ArrayIndex(Expression.Convert(arr, typeof(object[])), idx)); break; }
                    case 51: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.Convert(Expression.ArrayIndex(Expression.Convert(arr, typeof(byte[])), idx), typeof(sbyte)), typeof(int))); break; }
                    case 52: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.ArrayIndex(Expression.Convert(arr, typeof(char[])), idx), typeof(int))); break; }
                    case 53: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.ArrayIndex(Expression.Convert(arr, typeof(short[])), idx), typeof(int))); break; }
                    case 79: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(int[])), idx), v)); break; }
                    case 80: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(long[])), idx), v)); break; }
                    case 81: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(float[])), idx), v)); break; }
                    case 82: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(double[])), idx), v)); break; }
                    case 83: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(object[])), idx), v)); break; }
                    case 84: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(byte[])), idx), Expression.Convert(v, typeof(byte)))); break; }
                    case 85: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(char[])), idx), Expression.Convert(v, typeof(char)))); break; }
                    case 86: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(short[])), idx), Expression.Convert(v, typeof(short)))); break; }
                    case 87: Pop(stack); break;
                    case 88: { var v1 = Pop(stack); if (!IsCat2(v1)) Pop(stack); break; }
                    case 89: { var topT = stack[stack.Count - 1]; Push(stmts, spPool, stack, topT, spPool.Get(stack.Count - 1, topT)); break; }
                    case 90:
                    {
                        JType t1, t2; var e1 = PopTyped(spPool, stack, out t1); var e2 = PopTyped(spPool, stack, out t2);
                        var tmp1 = Expression.Variable(ClrType(t1), "tmp1"); allVars.Add(tmp1);
                        var tmp2 = Expression.Variable(ClrType(t2), "tmp2"); allVars.Add(tmp2);
                        stmts.Add(Expression.Assign(tmp1, e1)); stmts.Add(Expression.Assign(tmp2, e2));
                        Push(stmts, spPool, stack, t1, tmp1); Push(stmts, spPool, stack, t2, tmp2); Push(stmts, spPool, stack, t1, tmp1);
                        break;
                    }
                    case 91:
                    {
                        JType t1, t2; var e1 = PopTyped(spPool, stack, out t1); var e2 = PopTyped(spPool, stack, out t2);
                        var tmp1 = Expression.Variable(ClrType(t1), "tmp1"); allVars.Add(tmp1);
                        var tmp2 = Expression.Variable(ClrType(t2), "tmp2"); allVars.Add(tmp2);
                        stmts.Add(Expression.Assign(tmp1, e1)); stmts.Add(Expression.Assign(tmp2, e2));
                        if (IsCat2(t2)) { Push(stmts, spPool, stack, t1, tmp1); Push(stmts, spPool, stack, t2, tmp2); Push(stmts, spPool, stack, t1, tmp1); }
                        else { JType t3; var e3 = PopTyped(spPool, stack, out t3); var tmp3 = Expression.Variable(ClrType(t3), "tmp3"); allVars.Add(tmp3); stmts.Add(Expression.Assign(tmp3, e3)); Push(stmts, spPool, stack, t1, tmp1); Push(stmts, spPool, stack, t3, tmp3); Push(stmts, spPool, stack, t2, tmp2); Push(stmts, spPool, stack, t1, tmp1); }
                        break;
                    }
                    case 92:
                    {
                        JType t1; var e1 = PopTyped(spPool, stack, out t1); var tmp1 = Expression.Variable(ClrType(t1), "tmp1"); allVars.Add(tmp1);
                        stmts.Add(Expression.Assign(tmp1, e1));
                        if (IsCat2(t1)) { Push(stmts, spPool, stack, t1, tmp1); Push(stmts, spPool, stack, t1, tmp1); }
                        else { JType t2; var e2 = PopTyped(spPool, stack, out t2); var tmp2 = Expression.Variable(ClrType(t2), "tmp2"); allVars.Add(tmp2); stmts.Add(Expression.Assign(tmp2, e2)); Push(stmts, spPool, stack, t2, tmp2); Push(stmts, spPool, stack, t1, tmp1); Push(stmts, spPool, stack, t2, tmp2); Push(stmts, spPool, stack, t1, tmp1); }
                        break;
                    }
                    case 95:
                    {
                        JType t1, t2; var e1 = PopTyped(spPool, stack, out t1); var e2 = PopTyped(spPool, stack, out t2);
                        var tmp1 = Expression.Variable(ClrType(t1), "tmp1"); allVars.Add(tmp1);
                        var tmp2 = Expression.Variable(ClrType(t2), "tmp2"); allVars.Add(tmp2);
                        stmts.Add(Expression.Assign(tmp1, e1)); stmts.Add(Expression.Assign(tmp2, e2));
                        Push(stmts, spPool, stack, t1, tmp1); Push(stmts, spPool, stack, t2, tmp2);
                        break;
                    }
                    case 96: case 97: case 98: case 99: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 96), Expression.Add(a, b)); break; }
                    case 100: case 101: case 102: case 103: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 100), Expression.Subtract(a, b)); break; }
                    case 104: case 105: case 106: case 107: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 104), Expression.Multiply(a, b)); break; }
                    case 108: case 109: case 110: case 111: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 108), Expression.Divide(a, b)); break; }
                    case 112: case 113: case 114: case 115: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 112), Expression.Modulo(a, b)); break; }
                    case 116: case 117: case 118: case 119: { var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 116), Expression.Negate(a)); break; }
                    case 120: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.LeftShift(a, Expression.And(sh, Expression.Constant(31)))); break; }
                    case 121: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.LeftShift(a, Expression.And(sh, Expression.Constant(63)))); break; }
                    case 122: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.RightShift(a, Expression.And(sh, Expression.Constant(31)))); break; }
                    case 123: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.RightShift(a, Expression.And(sh, Expression.Constant(63)))); break; }
                    case 124: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.RightShift(Expression.Convert(a, typeof(uint)), Expression.And(sh, Expression.Constant(31))), typeof(int))); break; }
                    case 125: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.Convert(Expression.RightShift(Expression.Convert(a, typeof(ulong)), Expression.And(sh, Expression.Constant(63))), typeof(long))); break; }
                    case 126: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.And(a, b)); break; }
                    case 127: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.And(a, b)); break; }
                    case 128: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Or(a, b)); break; }
                    case 129: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.Or(a, b)); break; }
                    case 130: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.ExclusiveOr(a, b)); break; }
                    case 131: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.ExclusiveOr(a, b)); break; }
                    case 132: stmts.Add(Expression.Assign(locals[insn.Arg1], Expression.Add(locals[insn.Arg1], Expression.Constant(insn.Arg2)))); break;
                    case 133: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.Convert(v, typeof(long))); break; }
                    case 134: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Float, Expression.Convert(v, typeof(float))); break; }
                    case 135: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Double, Expression.Convert(v, typeof(double))); break; }
                    case 136: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(v, typeof(int))); break; }
                    case 137: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Float, Expression.Convert(v, typeof(float))); break; }
                    case 138: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Double, Expression.Convert(v, typeof(double))); break; }
                    case 139: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_F2I, v)); break; }
                    case 140: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.Call(M_F2L, v)); break; }
                    case 141: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Double, Expression.Convert(v, typeof(double))); break; }
                    case 142: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_D2I, v)); break; }
                    case 143: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.Call(M_D2L, v)); break; }
                    case 144: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Float, Expression.Convert(v, typeof(float))); break; }
                    case 145: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.Convert(v, typeof(sbyte)), typeof(int))); break; }
                    case 146: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.Convert(v, typeof(char)), typeof(int))); break; }
                    case 147: { var v = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.Convert(v, typeof(short)), typeof(int))); break; }
                    case 148: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpLong, a, b)); break; }
                    case 149: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpFloat, a, b, Expression.Constant(-1))); break; }
                    case 150: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpFloat, a, b, Expression.Constant(1))); break; }
                    case 151: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpDouble, a, b, Expression.Constant(-1))); break; }
                    case 152: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpDouble, a, b, Expression.Constant(1))); break; }
                    case 153: case 154: case 155: case 156: case 157: case 158:
                    {
                        var v = PopExpr(spPool, stack);
                        stmts.Add(Expression.IfThen(CmpExpr(op - 153, v, Expression.Constant(0)), Expression.Goto(labels[insn.Target])));
                        break;
                    }
                    case 159: case 160: case 161: case 162: case 163: case 164:
                    {
                        var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack);
                        stmts.Add(Expression.IfThen(CmpExpr(op - 159, a, b), Expression.Goto(labels[insn.Target])));
                        break;
                    }
                    case 165: case 166:
                    {
                        var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack);
                        Expression eq = Expression.ReferenceEqual(a, b);
                        stmts.Add(Expression.IfThen(op == 165 ? eq : Expression.Not(eq), Expression.Goto(labels[insn.Target])));
                        break;
                    }
                    case 167: case 200: stmts.Add(Expression.Goto(labels[insn.Target])); break;
                    case 170:
                    {
                        var sw = (Exec.SwitchData)insn.Obj;
                        var key = PopExpr(spPool, stack);
                        var cases = new List<SwitchCase>();
                        for (int k = 0; k < sw.Targets.Length; k++)
                            cases.Add(Expression.SwitchCase(Expression.Goto(labels[sw.Targets[k]]), Expression.Constant(sw.Low + k)));
                        if (cases.Count > 0) stmts.Add(Expression.Switch(key, Expression.Goto(labels[sw.DefaultTarget]), cases.ToArray()));
                        else stmts.Add(Expression.Goto(labels[sw.DefaultTarget]));
                        break;
                    }
                    case 171:
                    {
                        var sw = (Exec.SwitchData)insn.Obj;
                        var key = PopExpr(spPool, stack);
                        var cases = new List<SwitchCase>();
                        for (int k = 0; k < sw.Keys.Length; k++)
                            cases.Add(Expression.SwitchCase(Expression.Goto(labels[sw.Targets[k]]), Expression.Constant(sw.Keys[k])));
                        if (cases.Count > 0) stmts.Add(Expression.Switch(key, Expression.Goto(labels[sw.DefaultTarget]), cases.ToArray()));
                        else stmts.Add(Expression.Goto(labels[sw.DefaultTarget]));
                        break;
                    }
                    case 198: case 199:
                    {
                        var v = PopExpr(spPool, stack);
                        Expression isNull = Expression.ReferenceEqual(v, Expression.Constant(null, typeof(object)));
                        stmts.Add(Expression.IfThen(op == 198 ? isNull : Expression.Not(isNull), Expression.Goto(labels[insn.Target])));
                        break;
                    }
                    case 172: case 173: case 174: case 175: case 176:
                    {
                        JType rt; var rv = PopTyped(spPool, stack, out rt);
                        stmts.Add(Expression.Return(returnLabel, BoxObj(rv, rt), typeof(object)));
                        break;
                    }
                    case 177: stmts.Add(Expression.Return(returnLabel, Expression.Constant(null, typeof(object)), typeof(object))); break;
                    case 178:
                    {
                        var fr = (Exec.FieldRef)insn.Obj; var ft = TypeFromDesc(fr.Desc);
                        Push(stmts, spPool, stack, ft, UnboxObj(Expression.Call(M_GetStatic, vmParam, Expression.Constant(fr)), ft));
                        break;
                    }
                    case 179:
                    {
                        var fr = (Exec.FieldRef)insn.Obj; JType vt; var v = PopTyped(spPool, stack, out vt);
                        stmts.Add(Expression.Call(M_PutStatic, vmParam, Expression.Constant(fr), BoxObj(v, vt)));
                        break;
                    }
                    case 180:
                    {
                        var fr = (Exec.FieldRef)insn.Obj; var ft = TypeFromDesc(fr.Desc); var recv = PopExpr(spPool, stack);
                        Push(stmts, spPool, stack, ft, UnboxObj(Expression.Call(M_GetField, vmParam, Expression.Constant(fr), recv), ft));
                        break;
                    }
                    case 181:
                    {
                        var fr = (Exec.FieldRef)insn.Obj; JType vt; var v = PopTyped(spPool, stack, out vt); var recv = PopExpr(spPool, stack);
                        stmts.Add(Expression.Call(M_PutField, vmParam, Expression.Constant(fr), recv, BoxObj(v, vt)));
                        break;
                    }
                    case 182: case 183: case 184: case 185:
                    {
                        var mr = (Exec.MemberRef)insn.Obj;
                        int nArgs = mr.Params.Length;
                        var argExprs = new Expression[nArgs];
                        for (int a = nArgs - 1; a >= 0; a--) { JType at; var ae = PopTyped(spPool, stack, out at); argExprs[a] = BoxObj(ae, at); }
                        Expression recvExpr = op == 184 ? null : PopExpr(spPool, stack);
                        if (nArgs == 0)
                        {
                            Expression emptyArgs = Expression.Field(null, F_EmptyArgs);
                            Expression callExpr = op == 184
                                ? Expression.Call(M_InvokeStatic, vmParam, Expression.Constant(mr), emptyArgs)
                                : Expression.Call(M_InvokeVirtual, vmParam, Expression.Constant(op), Expression.Constant(mr), recvExpr, emptyArgs);
                            if (mr.ReturnsVoid) stmts.Add(callExpr);
                            else { var rt = TypeFromDesc(mr.Desc.Substring(mr.Desc.IndexOf(')') + 1)); Push(stmts, spPool, stack, rt, UnboxObj(callExpr, rt)); }
                        }
                        else
                        {
                            var argsVar = Expression.Variable(typeof(object[]), "callArgs"); allVars.Add(argsVar);
                            var callBlock = new List<Expression>(2) { Expression.Assign(argsVar, Expression.Call(M_RentArgs, Expression.Constant(nArgs))) };
                            var tryStmts = new List<Expression>(nArgs + 1);
                            for (int a = 0; a < nArgs; a++) tryStmts.Add(Expression.Assign(Expression.ArrayAccess(argsVar, Expression.Constant(a)), argExprs[a]));
                            Expression callExpr = op == 184
                                ? Expression.Call(M_InvokeStatic, vmParam, Expression.Constant(mr), argsVar)
                                : Expression.Call(M_InvokeVirtual, vmParam, Expression.Constant(op), Expression.Constant(mr), recvExpr, argsVar);
                            if (mr.ReturnsVoid) { tryStmts.Add(callExpr); callBlock.Add(Expression.TryFinally(Expression.Block(tryStmts), Expression.Call(M_ReturnArgs, argsVar))); stmts.Add(Expression.Block(callBlock)); }
                            else
                            {
                                var resVar = Expression.Variable(typeof(object), "callRes"); allVars.Add(resVar);
                                tryStmts.Add(Expression.Assign(resVar, callExpr));
                                callBlock.Add(Expression.TryFinally(Expression.Block(tryStmts), Expression.Call(M_ReturnArgs, argsVar)));
                                stmts.Add(Expression.Block(callBlock));
                                var rt = TypeFromDesc(mr.Desc.Substring(mr.Desc.IndexOf(')') + 1));
                                Push(stmts, spPool, stack, rt, UnboxObj(resVar, rt));
                            }
                        }
                        break;
                    }
                    case 188: { var n = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Obj, Expression.Call(M_NewPrimArray, Expression.Constant(insn.Arg1), n)); break; }
                    case 189: { var n = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Obj, Expression.Call(M_NewObjArray, n)); break; }
                    case 190: { var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Property(Expression.Convert(a, typeof(Array)), "Length")); break; }
                    case 192: { var cr = (Exec.ClassRef)insn.Obj; var o = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Obj, Expression.Call(M_CheckCast, vmParam, o, Expression.Constant(cr.Name))); break; }
                    case 193: { var cr = (Exec.ClassRef)insn.Obj; var o = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_InstanceOf, vmParam, o, Expression.Constant(cr.Name))); break; }
                    default: return null;
                }
            }

            stmts.Add(Expression.Label(returnLabel, Expression.Constant(null, typeof(object))));
            allVars.AddRange(spPool.AllVars);
            var body = Expression.Block(typeof(object), allVars, stmts);
            var exVar = Expression.Parameter(typeof(Exception), "ex");
            var safeBody = Expression.TryCatch(body, Expression.Catch(exVar, Expression.Throw(Expression.Call(M_WrapJitException, exVar, Expression.Constant(m)), typeof(object))));
            return Expression.Lambda<Func<Vm, Slot[], object>>(safeBody, m.Owner.Name + "." + m.Name, new[] { vmParam, slotsParam }).Compile();
        }

        private static JType ArithType(int kind)
        {
            switch (kind) { case 0: return JType.Int; case 1: return JType.Long; case 2: return JType.Float; default: return JType.Double; }
        }

        private static void Push(List<Expression> stmts, StackPool pool, List<JType> stack, JType t, Expression val)
        {
            if (t == JType.Null) t = JType.Obj;
            stmts.Add(Expression.Assign(pool.Get(stack.Count, t), CoerceTo(val, t)));
            stack.Add(t);
        }

        private static Expression PopExpr(StackPool pool, List<JType> stack) { JType t; return PopTyped(pool, stack, out t); }

        private static Expression PopTyped(StackPool pool, List<JType> stack, out JType t)
        {
            int idx = stack.Count - 1;
            t = stack[idx];
            if (t == JType.Null) t = JType.Obj;
            stack.RemoveAt(idx);
            return pool.Get(idx, t);
        }

        private static Expression CoerceTo(Expression val, JType target)
        {
            var tgt = ClrType(target);
            return val.Type == tgt ? val : Expression.Convert(val, tgt);
        }

        private static Expression UnboxSlot(Expression slotExpr, JType t)
        {
            switch (t)
            {
                case JType.Int: return Expression.Call(M_SlotInt, slotExpr);
                case JType.Long: return Expression.Call(M_SlotLong, slotExpr);
                case JType.Float: return Expression.Call(M_SlotFloat, slotExpr);
                case JType.Double: return Expression.Call(M_SlotDouble, slotExpr);
                default: return Expression.Call(M_SlotObj, slotExpr);
            }
        }

        private static Expression UnboxObj(Expression objExpr, JType t)
        {
            switch (t)
            {
                case JType.Int: return Expression.Call(M_AsInt, objExpr);
                case JType.Long: return Expression.Call(M_AsLong, objExpr);
                case JType.Float: return Expression.Call(M_AsFloat, objExpr);
                case JType.Double: return Expression.Call(M_AsDouble, objExpr);
                default: return objExpr;
            }
        }

        private static Expression BoxObj(Expression expr, JType t)
        {
            switch (t)
            {
                case JType.Int: return Expression.Call(M_BoxInt, expr);
                case JType.Long:
                case JType.Float:
                case JType.Double: return Expression.Convert(expr, typeof(object));
                default: return expr;
            }
        }

        private static Expression CmpExpr(int kind, Expression a, Expression b)
        {
            switch (kind)
            {
                case 0: return Expression.Equal(a, b);
                case 1: return Expression.NotEqual(a, b);
                case 2: return Expression.LessThan(a, b);
                case 3: return Expression.GreaterThanOrEqual(a, b);
                case 4: return Expression.GreaterThan(a, b);
                default: return Expression.LessThanOrEqual(a, b);
            }
        }
    }
}
