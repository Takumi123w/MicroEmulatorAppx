// Tiered Expression-Tree JIT compiler for hot Java bytecode methods.
// 100% UWP-safe (no System.Reflection.Emit, no unsafe code, C# 7.3 compatible).
// Lowers type-consistent bytecode + Exec superinstructions into strongly-typed
// CLR expression trees (eliminating Slot boxing, switch dispatch, and operand
// stack array traffic). Falls back cleanly to Exec.Run for ineligible methods
// or runtimes where Expression.Compile() is unsupported.
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;

namespace MicroEmu.Interp
{
    public static class Jit
    {
#if NETFX_CORE || WINDOWS_UWP
        // On UWP (Windows 10 Mobile / AppContainer), System.Linq.Expressions.Compile()
        // falls back to System.Linq.Expressions.Interpreter (a boxing object[] AST loop),
        // which is slower than Exec.cs's zero-boxing superinstruction engine.
        public static volatile bool Enabled = false;
#else
        public static volatile bool Enabled = true;
#endif
        public static int Threshold = 64;

        private static int _compiledCount;
        private static int _failedCount;
        private static int _nativeProbeState; // 0 = unknown, 1 = native emit supported, -1 = interpreted fallback

        public static int CompiledCount { get { return Volatile.Read(ref _compiledCount); } }
        public static int FailedCount { get { return Volatile.Read(ref _failedCount); } }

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

        public static void ResetStats()
        {
            Volatile.Write(ref _compiledCount, 0);
            Volatile.Write(ref _failedCount, 0);
        }

        private enum JType : byte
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

        // Cached reflection MethodInfos for Expression.Call lowering.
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
        private static readonly MethodInfo M_ThrowIfStopped = typeof(Exec).GetMethod("ThrowIfStopped", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_WrapJitException = typeof(Exec).GetMethod("WrapJitException", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_GetStatic = typeof(Exec).GetMethod("GetStaticFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_PutStatic = typeof(Exec).GetMethod("PutStaticFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_GetField = typeof(Exec).GetMethod("GetFieldFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_PutField = typeof(Exec).GetMethod("PutFieldFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_InvokeStatic = typeof(Exec).GetMethod("InvokeStaticFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_InvokeVirtual = typeof(Exec).GetMethod("InvokeVirtualFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_RentArgs = typeof(Exec).GetMethod("RentArgs", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_ReturnArgs = typeof(Exec).GetMethod("ReturnArgs", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo F_EmptyArgs = typeof(Exec).GetField("EmptyArgs", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_CheckCast = typeof(Exec).GetMethod("CheckCastFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_InstanceOf = typeof(Exec).GetMethod("InstanceOfFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_NewPrimArray = typeof(Exec).GetMethod("NewPrimArrayFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_NewObjArray = typeof(Exec).GetMethod("NewObjectArrayFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_F2I = typeof(Exec).GetMethod("JavaF2I", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_F2L = typeof(Exec).GetMethod("JavaF2L", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_D2I = typeof(Exec).GetMethod("JavaD2I", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_D2L = typeof(Exec).GetMethod("JavaD2L", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_CmpLong = typeof(Exec).GetMethod("CompareLongFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_CmpFloat = typeof(Exec).GetMethod("CompareFloatFromJit", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo M_CmpDouble = typeof(Exec).GetMethod("CompareDoubleFromJit", BindingFlags.NonPublic | BindingFlags.Static);

        internal static Func<Vm, Slot[], object> TryCompile(JMethod m)
        {
            if (!IsNativeBackendAvailable())
            {
                Enabled = false;
                Volatile.Write(ref m.JitState, -1);
                return null;
            }

            // Claim compilation atomically so two threads don't compile the same method concurrently.
            if (Interlocked.CompareExchange(ref m.JitState, 1, 0) != 0)
                return Volatile.Read(ref m.JitCompiled);

            try
            {
                if (!IsEligible(m))
                {
                    Volatile.Write(ref m.JitState, -1);
                    return null;
                }

                var dm = (Exec.DecodedMethod)Volatile.Read(ref m.DecodedCode) ?? Exec.GetOrDecode(m);
                var insns = dm.Insns;
                if (insns == null || insns.Length == 0 || insns.Length > 2000)
                {
                    Volatile.Write(ref m.JitState, -1);
                    return null;
                }

                // Step 1: Identify branch targets and backward branch targets (for cooperative stop checks).
                var isTarget = new bool[insns.Length];
                var isBackTarget = new bool[insns.Length];
                bool hasLoop;
                int callCount;
                if (!ScanTargets(insns, isTarget, isBackTarget, out hasLoop, out callCount))
                {
                    Volatile.Write(ref m.JitState, -1);
                    return null;
                }
                // Only JIT methods that benefit on ARM32 CoreCLR: loops, or meaningful pure-compute leaves.
                // Skip thin call wrappers where Expression.Compile() overhead and call bridging lose to Exec.CallDirect.
                if (!hasLoop && (callCount > 0 || insns.Length < 8))
                {
                    Volatile.Write(ref m.JitState, -1);
                    return null;
                }
                if (callCount > 0 && callCount * 3 > insns.Length)
                {
                    Volatile.Write(ref m.JitState, -1);
                    return null;
                }

                // Step 2: Abstract stack/local type inference across the CFG.
                JType[][] stackIn;
                JType[] localTypes;
                bool[] reachable;
                if (!InferTypes(m, insns, out stackIn, out localTypes, out reachable))
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _failedCount);
                    return null;
                }

                // Step 3: Build strongly-typed CLR Expression Tree.
                var fn = BuildExpression(m, insns, stackIn, localTypes, reachable, isTarget, isBackTarget);
                if (fn == null)
                {
                    Volatile.Write(ref m.JitState, -1);
                    Interlocked.Increment(ref _failedCount);
                    return null;
                }

                Volatile.Write(ref m.JitCompiled, fn);
                Interlocked.Increment(ref _compiledCount);
                return fn;
            }
            catch (PlatformNotSupportedException)
            {
                Enabled = false;
                Volatile.Write(ref m.JitState, -1);
                return null;
            }
            catch (NotSupportedException)
            {
                Volatile.Write(ref m.JitState, -1);
                Interlocked.Increment(ref _failedCount);
                return null;
            }
            catch (Exception)
            {
                Volatile.Write(ref m.JitState, -1);
                Interlocked.Increment(ref _failedCount);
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

        private static bool ScanTargets(Exec.DecodedInsn[] insns, bool[] isTarget, bool[] isBackTarget, out bool hasLoop, out int callCount)
        {
            hasLoop = false;
            callCount = 0;
            for (int i = 0; i < insns.Length; i++)
            {
                int op = insns[i].Op;
                // Bail out on unsupported rare opcodes up front.
                switch (op)
                {
                    case 93:  // dup2_x1
                    case 94:  // dup2_x2
                    case 168: // jsr
                    case 169: // ret
                    case 186: // invokedynamic
                    case 187: // new (may allocate Uninit placeholder for library classes)
                    case 191: // athrow
                    case 194: // monitorenter
                    case 195: // monitorexit
                    case 197: // multianewarray
                    case 201: // jsr_w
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
                        // Skip <init> invokespecial (could be targeting Uninit placeholder)
                        if (op == 183 && mr.Name == "<init>") return false;
                        // Keep Graphics-heavy methods in Exec.Run so they hit zero-boxing TryInvokeGraphicsFast.
                        if (op == 182 && mr.Owner == "javax/microedition/lcdui/Graphics") return false;
                    }
                }
            }
            return true;
        }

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

            // Seed parameter local types from method descriptor.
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
                        var fr = (Exec.FieldRef)insn.Obj;
                        stack.Add(TypeFromDesc(fr.Desc));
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
                    case Exec.OP_ICONST:
                        stack.Add(JType.Int);
                        break;
                    case Exec.OP_LOAD:
                    {
                        var lt = GetLocal(localTypes, insn.Arg1);
                        if (lt == JType.None || lt == JType.Conflict) return false;
                        stack.Add(lt);
                        break;
                    }
                    case Exec.OP_STORE:
                    {
                        if (stack.Count < 1) return false;
                        var vt = Pop(stack);
                        if (!AssignLocal(localTypes, insn.Arg1, vt)) return false;
                        break;
                    }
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
                    case 0: break; // nop
                    case 1: stack.Add(JType.Null); break;
                    case 9: case 10: stack.Add(JType.Long); break;
                    case 11: case 12: case 13: stack.Add(JType.Float); break;
                    case 14: case 15: stack.Add(JType.Double); break;
                    case 46: case 51: case 52: case 53: // iaload, baload, caload, saload
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Int); break;
                    case 47: if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Long); break;
                    case 48: if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Float); break;
                    case 49: if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Double); break;
                    case 50: if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Obj); break;
                    case 79: case 80: case 81: case 82: case 83: case 84: case 85: case 86:
                        if (stack.Count < 3) return false; Pop(stack); Pop(stack); Pop(stack); break;
                    case 87: // pop
                        if (stack.Count < 1) return false; Pop(stack); break;
                    case 88: // pop2
                    {
                        if (stack.Count < 1) return false;
                        var v1 = Pop(stack);
                        if (!IsCat2(v1)) { if (stack.Count < 1) return false; Pop(stack); }
                        break;
                    }
                    case 89: // dup
                        if (stack.Count < 1) return false; stack.Add(stack[stack.Count - 1]); break;
                    case 90: // dup_x1
                    {
                        if (stack.Count < 2) return false;
                        var v1 = Pop(stack); var v2 = Pop(stack);
                        stack.Add(v1); stack.Add(v2); stack.Add(v1);
                        break;
                    }
                    case 91: // dup_x2
                    {
                        if (stack.Count < 2) return false;
                        var v1 = Pop(stack); var v2 = Pop(stack);
                        if (IsCat2(v2)) { stack.Add(v1); stack.Add(v2); stack.Add(v1); }
                        else { if (stack.Count < 1) return false; var v3 = Pop(stack); stack.Add(v1); stack.Add(v3); stack.Add(v2); stack.Add(v1); }
                        break;
                    }
                    case 92: // dup2
                    {
                        if (stack.Count < 1) return false;
                        var v1 = Pop(stack);
                        if (IsCat2(v1)) { stack.Add(v1); stack.Add(v1); }
                        else { if (stack.Count < 1) return false; var v2 = Pop(stack); stack.Add(v2); stack.Add(v1); stack.Add(v2); stack.Add(v1); }
                        break;
                    }
                    case 95: // swap
                    {
                        if (stack.Count < 2) return false;
                        var v1 = Pop(stack); var v2 = Pop(stack);
                        stack.Add(v1); stack.Add(v2);
                        break;
                    }
                    case 96: case 100: case 104: case 108: case 112: // iadd..irem
                    case 120: case 122: case 124: // ishl..iushr
                    case 126: case 128: case 130: // iand..ixor
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Int); break;
                    case 97: case 101: case 105: case 109: case 113: // ladd..lrem
                    case 121: case 123: case 125: // lshl..lushr
                    case 127: case 129: case 131: // land..lxor
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Long); break;
                    case 98: case 102: case 106: case 110: case 114: // fadd..frem
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); stack.Add(JType.Float); break;
                    case 99: case 103: case 107: case 111: case 115: // dadd..drem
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
                    case 178: // getstatic
                        stack.Add(TypeFromDesc(((Exec.FieldRef)insn.Obj).Desc)); break;
                    case 179: // putstatic
                        if (stack.Count < 1) return false; Pop(stack); break;
                    case 180: // getfield
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(TypeFromDesc(((Exec.FieldRef)insn.Obj).Desc)); break;
                    case 181: // putfield
                        if (stack.Count < 2) return false; Pop(stack); Pop(stack); break;
                    case 182: case 183: case 184: case 185:
                    {
                        var mr = (Exec.MemberRef)insn.Obj;
                        int nArgs = mr.Params.Length;
                        if (stack.Count < nArgs) return false;
                        for (int a = 0; a < nArgs; a++) Pop(stack);
                        if (op != 184) { if (stack.Count < 1) return false; Pop(stack); }
                        if (!mr.ReturnsVoid)
                        {
                            string ret = mr.Desc.Substring(mr.Desc.IndexOf(')') + 1);
                            stack.Add(TypeFromDesc(ret));
                        }
                        break;
                    }
                    case 188: case 189: // newarray, anewarray
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Obj); break;
                    case 190: // arraylength
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Int); break;
                    case 192: // checkcast
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Obj); break;
                    case 193: // instanceof
                        if (stack.Count < 1) return false; Pop(stack); stack.Add(JType.Int); break;
                    default:
                        return false;
                }

                if (fallsThrough)
                {
                    if (i + 1 >= n) return false;
                    if (!MergeSucc(i + 1, stack, stackIn, reachable, worklist)) return false;
                }
                if (branchTarget >= 0)
                {
                    if (!MergeSucc(branchTarget, stack, stackIn, reachable, worklist)) return false;
                }
                if (switchData != null)
                {
                    if (!MergeSucc(switchData.DefaultTarget, stack, stackIn, reachable, worklist)) return false;
                    for (int k = 0; k < switchData.Targets.Length; k++)
                    {
                        if (!MergeSucc(switchData.Targets[k], stack, stackIn, reachable, worklist)) return false;
                    }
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

        private static bool ExpectLocalInt(JType[] localTypes, int idx)
        {
            var t = GetLocal(localTypes, idx);
            return t == JType.Int;
        }

        private static bool ExpectLocalObj(JType[] localTypes, int idx)
        {
            var t = GetLocal(localTypes, idx);
            return t == JType.Obj || t == JType.Null;
        }

        // ---------- Expression Tree Code Generator ----------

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

            // Allocate strongly-typed CLR variables for every used Java local.
            for (int i = 0; i < localTypes.Length; i++)
            {
                var lt = localTypes[i];
                if (lt == JType.None) continue;
                if (lt == JType.Null) lt = JType.Obj;
                var v = Expression.Variable(ClrType(lt), "l" + i);
                locals[i] = v;
                allVars.Add(v);
            }

            // Load initial parameters from Slot[] into typed locals.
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
                    {
                        var slotExpr = Expression.ArrayIndex(slotsParam, Expression.Constant(li));
                        stmts.Add(Expression.Assign(locals[li], UnboxSlot(slotExpr, pt)));
                    }
                    li++;
                    if (IsCat2(pt)) li++;
                }
            }

            var labels = new LabelTarget[insns.Length];
            for (int i = 0; i < insns.Length; i++)
            {
                if (reachable[i] && isTarget[i]) labels[i] = Expression.Label("L" + i);
            }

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
                    // ---- Superinstructions ----
                    case Exec.OP_ICONST_STORE:
                        stmts.Add(Expression.Assign(locals[insn.Arg1], Expression.Constant(insn.Arg2)));
                        break;
                    case Exec.OP_LOAD_STORE:
                        stmts.Add(Expression.Assign(locals[insn.Arg1], CoerceTo(locals[insn.Arg2], localTypes[insn.Arg1])));
                        break;
                    case Exec.OP_LOAD_ICONST_IADD:
                        Push(stmts, spPool, stack, JType.Int, Expression.Add(locals[insn.Arg1], Expression.Constant(insn.Arg2)));
                        break;
                    case Exec.OP_LOAD_ICONST_ISUB:
                        Push(stmts, spPool, stack, JType.Int, Expression.Subtract(locals[insn.Arg1], Expression.Constant(insn.Arg2)));
                        break;
                    case Exec.OP_LOAD_ICONST_IMUL:
                        Push(stmts, spPool, stack, JType.Int, Expression.Multiply(locals[insn.Arg1], Expression.Constant(insn.Arg2)));
                        break;
                    case Exec.OP_LOAD_ICONST_ISHL:
                        Push(stmts, spPool, stack, JType.Int, Expression.LeftShift(locals[insn.Arg1], Expression.Constant(insn.Arg2 & 31)));
                        break;
                    case Exec.OP_LOAD_ICONST_ISHR:
                        Push(stmts, spPool, stack, JType.Int, Expression.RightShift(locals[insn.Arg1], Expression.Constant(insn.Arg2 & 31)));
                        break;
                    case Exec.OP_LOAD_ICONST_IUSHR:
                        Push(stmts, spPool, stack, JType.Int,
                            Expression.Convert(Expression.RightShift(Expression.Convert(locals[insn.Arg1], typeof(uint)), Expression.Constant(insn.Arg2 & 31)), typeof(int)));
                        break;
                    case Exec.OP_LOAD_ICONST_IAND:
                        Push(stmts, spPool, stack, JType.Int, Expression.And(locals[insn.Arg1], Expression.Constant(insn.Arg2)));
                        break;
                    case Exec.OP_LOAD_LOAD_IADD:
                        Push(stmts, spPool, stack, JType.Int, Expression.Add(locals[insn.Arg1], locals[insn.Arg2]));
                        break;
                    case Exec.OP_LOAD_LOAD_ISUB:
                        Push(stmts, spPool, stack, JType.Int, Expression.Subtract(locals[insn.Arg1], locals[insn.Arg2]));
                        break;
                    case Exec.OP_LOAD_LOAD_IMUL:
                        Push(stmts, spPool, stack, JType.Int, Expression.Multiply(locals[insn.Arg1], locals[insn.Arg2]));
                        break;
                    case Exec.OP_LOAD_LOAD_IALOAD:
                        Push(stmts, spPool, stack, JType.Int,
                            Expression.ArrayIndex(Expression.Convert(locals[insn.Arg1], typeof(int[])), locals[insn.Arg2]));
                        break;
                    case Exec.OP_LOAD_LOAD_BALOAD:
                        Push(stmts, spPool, stack, JType.Int,
                            Expression.Convert(Expression.Convert(
                                Expression.ArrayIndex(Expression.Convert(locals[insn.Arg1], typeof(byte[])), locals[insn.Arg2]),
                                typeof(sbyte)), typeof(int)));
                        break;
                    case Exec.OP_LOAD_LOAD_SALOAD:
                        Push(stmts, spPool, stack, JType.Int,
                            Expression.Convert(Expression.ArrayIndex(Expression.Convert(locals[insn.Arg1], typeof(short[])), locals[insn.Arg2]), typeof(int)));
                        break;
                    case Exec.OP_LOAD_LOAD_AALOAD:
                        Push(stmts, spPool, stack, JType.Obj,
                            Expression.ArrayIndex(Expression.Convert(locals[insn.Arg1], typeof(object[])), locals[insn.Arg2]));
                        break;
                    case Exec.OP_ALOAD0_GETFIELD:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        var ft = TypeFromDesc(fr.Desc);
                        var raw = Expression.Call(M_GetField, vmParam, Expression.Constant(fr), locals[0]);
                        Push(stmts, spPool, stack, ft, UnboxObj(raw, ft));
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

                    // ---- Normalized ops ----
                    case Exec.OP_ICONST:
                        Push(stmts, spPool, stack, JType.Int, Expression.Constant(insn.Arg1));
                        break;
                    case Exec.OP_LOAD:
                    {
                        var lt = localTypes[insn.Arg1];
                        Push(stmts, spPool, stack, lt, locals[insn.Arg1]);
                        break;
                    }
                    case Exec.OP_STORE:
                    {
                        var val = PopExpr(spPool, stack);
                        stmts.Add(Expression.Assign(locals[insn.Arg1], CoerceTo(val, localTypes[insn.Arg1])));
                        break;
                    }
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

                    // ---- Standard ops ----
                    case 0: break;
                    case 1: Push(stmts, spPool, stack, JType.Null, Expression.Constant(null, typeof(object))); break;
                    case 9: case 10: Push(stmts, spPool, stack, JType.Long, Expression.Constant((long)(op - 9))); break;
                    case 11: case 12: case 13: Push(stmts, spPool, stack, JType.Float, Expression.Constant((float)(op - 11))); break;
                    case 14: case 15: Push(stmts, spPool, stack, JType.Double, Expression.Constant((double)(op - 14))); break;

                    // Array loads
                    case 46: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.ArrayIndex(Expression.Convert(arr, typeof(int[])), idx)); break; }
                    case 47: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.ArrayIndex(Expression.Convert(arr, typeof(long[])), idx)); break; }
                    case 48: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Float, Expression.ArrayIndex(Expression.Convert(arr, typeof(float[])), idx)); break; }
                    case 49: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Double, Expression.ArrayIndex(Expression.Convert(arr, typeof(double[])), idx)); break; }
                    case 50: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Obj, Expression.ArrayIndex(Expression.Convert(arr, typeof(object[])), idx)); break; }
                    case 51: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.Convert(Expression.ArrayIndex(Expression.Convert(arr, typeof(byte[])), idx), typeof(sbyte)), typeof(int))); break; }
                    case 52: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.ArrayIndex(Expression.Convert(arr, typeof(char[])), idx), typeof(int))); break; }
                    case 53: { var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.ArrayIndex(Expression.Convert(arr, typeof(short[])), idx), typeof(int))); break; }

                    // Array stores
                    case 79: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(int[])), idx), v)); break; }
                    case 80: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(long[])), idx), v)); break; }
                    case 81: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(float[])), idx), v)); break; }
                    case 82: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(double[])), idx), v)); break; }
                    case 83: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(object[])), idx), v)); break; }
                    case 84: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(byte[])), idx), Expression.Convert(v, typeof(byte)))); break; }
                    case 85: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(char[])), idx), Expression.Convert(v, typeof(char)))); break; }
                    case 86: { var v = PopExpr(spPool, stack); var idx = PopExpr(spPool, stack); var arr = PopExpr(spPool, stack); stmts.Add(Expression.Assign(Expression.ArrayAccess(Expression.Convert(arr, typeof(short[])), idx), Expression.Convert(v, typeof(short)))); break; }

                    // Stack manipulation
                    case 87: Pop(stack); break;
                    case 88: { var v1 = Pop(stack); if (!IsCat2(v1)) Pop(stack); break; }
                    case 89:
                    {
                        var topT = stack[stack.Count - 1];
                        var topE = spPool.Get(stack.Count - 1, topT);
                        Push(stmts, spPool, stack, topT, topE);
                        break;
                    }
                    case 90:
                    {
                        JType t1, t2;
                        var e1 = PopTyped(spPool, stack, out t1);
                        var e2 = PopTyped(spPool, stack, out t2);
                        var tmp1 = Expression.Variable(ClrType(t1), "tmp1"); allVars.Add(tmp1);
                        var tmp2 = Expression.Variable(ClrType(t2), "tmp2"); allVars.Add(tmp2);
                        stmts.Add(Expression.Assign(tmp1, e1));
                        stmts.Add(Expression.Assign(tmp2, e2));
                        Push(stmts, spPool, stack, t1, tmp1);
                        Push(stmts, spPool, stack, t2, tmp2);
                        Push(stmts, spPool, stack, t1, tmp1);
                        break;
                    }
                    case 91:
                    {
                        JType t1, t2;
                        var e1 = PopTyped(spPool, stack, out t1);
                        var e2 = PopTyped(spPool, stack, out t2);
                        var tmp1 = Expression.Variable(ClrType(t1), "tmp1"); allVars.Add(tmp1);
                        var tmp2 = Expression.Variable(ClrType(t2), "tmp2"); allVars.Add(tmp2);
                        stmts.Add(Expression.Assign(tmp1, e1));
                        stmts.Add(Expression.Assign(tmp2, e2));
                        if (IsCat2(t2))
                        {
                            Push(stmts, spPool, stack, t1, tmp1);
                            Push(stmts, spPool, stack, t2, tmp2);
                            Push(stmts, spPool, stack, t1, tmp1);
                        }
                        else
                        {
                            JType t3;
                            var e3 = PopTyped(spPool, stack, out t3);
                            var tmp3 = Expression.Variable(ClrType(t3), "tmp3"); allVars.Add(tmp3);
                            stmts.Add(Expression.Assign(tmp3, e3));
                            Push(stmts, spPool, stack, t1, tmp1);
                            Push(stmts, spPool, stack, t3, tmp3);
                            Push(stmts, spPool, stack, t2, tmp2);
                            Push(stmts, spPool, stack, t1, tmp1);
                        }
                        break;
                    }
                    case 92:
                    {
                        JType t1;
                        var e1 = PopTyped(spPool, stack, out t1);
                        var tmp1 = Expression.Variable(ClrType(t1), "tmp1"); allVars.Add(tmp1);
                        stmts.Add(Expression.Assign(tmp1, e1));
                        if (IsCat2(t1))
                        {
                            Push(stmts, spPool, stack, t1, tmp1);
                            Push(stmts, spPool, stack, t1, tmp1);
                        }
                        else
                        {
                            JType t2;
                            var e2 = PopTyped(spPool, stack, out t2);
                            var tmp2 = Expression.Variable(ClrType(t2), "tmp2"); allVars.Add(tmp2);
                            stmts.Add(Expression.Assign(tmp2, e2));
                            Push(stmts, spPool, stack, t2, tmp2);
                            Push(stmts, spPool, stack, t1, tmp1);
                            Push(stmts, spPool, stack, t2, tmp2);
                            Push(stmts, spPool, stack, t1, tmp1);
                        }
                        break;
                    }
                    case 95:
                    {
                        JType t1, t2;
                        var e1 = PopTyped(spPool, stack, out t1);
                        var e2 = PopTyped(spPool, stack, out t2);
                        var tmp1 = Expression.Variable(ClrType(t1), "tmp1"); allVars.Add(tmp1);
                        var tmp2 = Expression.Variable(ClrType(t2), "tmp2"); allVars.Add(tmp2);
                        stmts.Add(Expression.Assign(tmp1, e1));
                        stmts.Add(Expression.Assign(tmp2, e2));
                        Push(stmts, spPool, stack, t1, tmp1);
                        Push(stmts, spPool, stack, t2, tmp2);
                        break;
                    }

                    // Binary arithmetic
                    case 96: case 97: case 98: case 99: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 96), Expression.Add(a, b)); break; }
                    case 100: case 101: case 102: case 103: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 100), Expression.Subtract(a, b)); break; }
                    case 104: case 105: case 106: case 107: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 104), Expression.Multiply(a, b)); break; }
                    case 108: case 109: case 110: case 111: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 108), Expression.Divide(a, b)); break; }
                    case 112: case 113: case 114: case 115: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 112), Expression.Modulo(a, b)); break; }

                    // Negation
                    case 116: case 117: case 118: case 119: { var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, ArithType(op - 116), Expression.Negate(a)); break; }

                    // Shifts
                    case 120: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.LeftShift(a, Expression.And(sh, Expression.Constant(31)))); break; }
                    case 121: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.LeftShift(a, Expression.And(sh, Expression.Constant(63)))); break; }
                    case 122: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.RightShift(a, Expression.And(sh, Expression.Constant(31)))); break; }
                    case 123: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.RightShift(a, Expression.And(sh, Expression.Constant(63)))); break; }
                    case 124: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Convert(Expression.RightShift(Expression.Convert(a, typeof(uint)), Expression.And(sh, Expression.Constant(31))), typeof(int))); break; }
                    case 125: { var sh = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.Convert(Expression.RightShift(Expression.Convert(a, typeof(ulong)), Expression.And(sh, Expression.Constant(63))), typeof(long))); break; }

                    // Bitwise
                    case 126: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.And(a, b)); break; }
                    case 127: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.And(a, b)); break; }
                    case 128: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Or(a, b)); break; }
                    case 129: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.Or(a, b)); break; }
                    case 130: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.ExclusiveOr(a, b)); break; }
                    case 131: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Long, Expression.ExclusiveOr(a, b)); break; }

                    // iinc
                    case 132:
                        stmts.Add(Expression.Assign(locals[insn.Arg1], Expression.Add(locals[insn.Arg1], Expression.Constant(insn.Arg2))));
                        break;

                    // Conversions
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

                    // Comparisons
                    case 148: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpLong, a, b)); break; }
                    case 149: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpFloat, a, b, Expression.Constant(-1))); break; }
                    case 150: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpFloat, a, b, Expression.Constant(1))); break; }
                    case 151: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpDouble, a, b, Expression.Constant(-1))); break; }
                    case 152: { var b = PopExpr(spPool, stack); var a = PopExpr(spPool, stack); Push(stmts, spPool, stack, JType.Int, Expression.Call(M_CmpDouble, a, b, Expression.Constant(1))); break; }

                    // Branches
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
                    case 167: case 200:
                        stmts.Add(Expression.Goto(labels[insn.Target]));
                        break;
                    case 170: // tableswitch
                    {
                        var sw = (Exec.SwitchData)insn.Obj;
                        var key = PopExpr(spPool, stack);
                        var cases = new List<SwitchCase>();
                        for (int k = 0; k < sw.Targets.Length; k++)
                            cases.Add(Expression.SwitchCase(Expression.Goto(labels[sw.Targets[k]]), Expression.Constant(sw.Low + k)));
                        if (cases.Count > 0)
                            stmts.Add(Expression.Switch(key, Expression.Goto(labels[sw.DefaultTarget]), cases.ToArray()));
                        else
                            stmts.Add(Expression.Goto(labels[sw.DefaultTarget]));
                        break;
                    }
                    case 171: // lookupswitch
                    {
                        var sw = (Exec.SwitchData)insn.Obj;
                        var key = PopExpr(spPool, stack);
                        var cases = new List<SwitchCase>();
                        for (int k = 0; k < sw.Keys.Length; k++)
                            cases.Add(Expression.SwitchCase(Expression.Goto(labels[sw.Targets[k]]), Expression.Constant(sw.Keys[k])));
                        if (cases.Count > 0)
                            stmts.Add(Expression.Switch(key, Expression.Goto(labels[sw.DefaultTarget]), cases.ToArray()));
                        else
                            stmts.Add(Expression.Goto(labels[sw.DefaultTarget]));
                        break;
                    }
                    case 198: case 199: // ifnull, ifnonnull
                    {
                        var v = PopExpr(spPool, stack);
                        Expression isNull = Expression.ReferenceEqual(v, Expression.Constant(null, typeof(object)));
                        stmts.Add(Expression.IfThen(op == 198 ? isNull : Expression.Not(isNull), Expression.Goto(labels[insn.Target])));
                        break;
                    }

                    // Returns
                    case 172: case 173: case 174: case 175: case 176:
                    {
                        JType rt;
                        var rv = PopTyped(spPool, stack, out rt);
                        stmts.Add(Expression.Return(returnLabel, BoxObj(rv, rt), typeof(object)));
                        break;
                    }
                    case 177:
                        stmts.Add(Expression.Return(returnLabel, Expression.Constant(null, typeof(object)), typeof(object)));
                        break;

                    // Fields
                    case 178:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        var ft = TypeFromDesc(fr.Desc);
                        var raw = Expression.Call(M_GetStatic, vmParam, Expression.Constant(fr));
                        Push(stmts, spPool, stack, ft, UnboxObj(raw, ft));
                        break;
                    }
                    case 179:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        JType vt;
                        var v = PopTyped(spPool, stack, out vt);
                        stmts.Add(Expression.Call(M_PutStatic, vmParam, Expression.Constant(fr), BoxObj(v, vt)));
                        break;
                    }
                    case 180:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        var ft = TypeFromDesc(fr.Desc);
                        var recv = PopExpr(spPool, stack);
                        var raw = Expression.Call(M_GetField, vmParam, Expression.Constant(fr), recv);
                        Push(stmts, spPool, stack, ft, UnboxObj(raw, ft));
                        break;
                    }
                    case 181:
                    {
                        var fr = (Exec.FieldRef)insn.Obj;
                        JType vt;
                        var v = PopTyped(spPool, stack, out vt);
                        var recv = PopExpr(spPool, stack);
                        stmts.Add(Expression.Call(M_PutField, vmParam, Expression.Constant(fr), recv, BoxObj(v, vt)));
                        break;
                    }

                    // Invocations (pooled RentArgs/ReturnArgs to avoid per-call object[] GC pressure)
                    case 182: case 183: case 184: case 185:
                    {
                        var mr = (Exec.MemberRef)insn.Obj;
                        int nArgs = mr.Params.Length;
                        var argExprs = new Expression[nArgs];
                        for (int a = nArgs - 1; a >= 0; a--)
                        {
                            JType at;
                            var ae = PopTyped(spPool, stack, out at);
                            argExprs[a] = BoxObj(ae, at);
                        }
                        Expression recvExpr = op == 184 ? null : PopExpr(spPool, stack);
                        if (nArgs == 0)
                        {
                            Expression emptyArgs = Expression.Field(null, F_EmptyArgs);
                            Expression callExpr = op == 184
                                ? Expression.Call(M_InvokeStatic, vmParam, Expression.Constant(mr), emptyArgs)
                                : Expression.Call(M_InvokeVirtual, vmParam, Expression.Constant(op), Expression.Constant(mr), recvExpr, emptyArgs);
                            if (mr.ReturnsVoid)
                            {
                                stmts.Add(callExpr);
                            }
                            else
                            {
                                string ret = mr.Desc.Substring(mr.Desc.IndexOf(')') + 1);
                                var rt = TypeFromDesc(ret);
                                Push(stmts, spPool, stack, rt, UnboxObj(callExpr, rt));
                            }
                        }
                        else
                        {
                            var argsVar = Expression.Variable(typeof(object[]), "callArgs");
                            allVars.Add(argsVar);
                            var callBlock = new List<Expression>(nArgs + 2);
                            callBlock.Add(Expression.Assign(argsVar, Expression.Call(M_RentArgs, Expression.Constant(nArgs))));
                            var tryStmts = new List<Expression>(nArgs + 2);
                            for (int a = 0; a < nArgs; a++)
                                tryStmts.Add(Expression.Assign(Expression.ArrayAccess(argsVar, Expression.Constant(a)), argExprs[a]));
                            Expression callExpr = op == 184
                                ? Expression.Call(M_InvokeStatic, vmParam, Expression.Constant(mr), argsVar)
                                : Expression.Call(M_InvokeVirtual, vmParam, Expression.Constant(op), Expression.Constant(mr), recvExpr, argsVar);
                            if (mr.ReturnsVoid)
                            {
                                tryStmts.Add(callExpr);
                                callBlock.Add(Expression.TryFinally(Expression.Block(tryStmts), Expression.Call(M_ReturnArgs, argsVar)));
                                stmts.Add(Expression.Block(callBlock));
                            }
                            else
                            {
                                var resVar = Expression.Variable(typeof(object), "callRes");
                                allVars.Add(resVar);
                                tryStmts.Add(Expression.Assign(resVar, callExpr));
                                callBlock.Add(Expression.TryFinally(Expression.Block(tryStmts), Expression.Call(M_ReturnArgs, argsVar)));
                                stmts.Add(Expression.Block(callBlock));
                                string ret = mr.Desc.Substring(mr.Desc.IndexOf(')') + 1);
                                var rt = TypeFromDesc(ret);
                                Push(stmts, spPool, stack, rt, UnboxObj(resVar, rt));
                            }
                        }
                        break;
                    }

                    // Arrays & type checks
                    case 188:
                    {
                        var n = PopExpr(spPool, stack);
                        Push(stmts, spPool, stack, JType.Obj, Expression.Call(M_NewPrimArray, Expression.Constant(insn.Arg1), n));
                        break;
                    }
                    case 189:
                    {
                        var n = PopExpr(spPool, stack);
                        Push(stmts, spPool, stack, JType.Obj, Expression.Call(M_NewObjArray, n));
                        break;
                    }
                    case 190:
                    {
                        var a = PopExpr(spPool, stack);
                        Push(stmts, spPool, stack, JType.Int, Expression.Property(Expression.Convert(a, typeof(Array)), "Length"));
                        break;
                    }
                    case 192:
                    {
                        var cr = (Exec.ClassRef)insn.Obj;
                        var o = PopExpr(spPool, stack);
                        Push(stmts, spPool, stack, JType.Obj, Expression.Call(M_CheckCast, vmParam, o, Expression.Constant(cr.Name)));
                        break;
                    }
                    case 193:
                    {
                        var cr = (Exec.ClassRef)insn.Obj;
                        var o = PopExpr(spPool, stack);
                        Push(stmts, spPool, stack, JType.Int, Expression.Call(M_InstanceOf, vmParam, o, Expression.Constant(cr.Name)));
                        break;
                    }
                    default:
                        return null;
                }
            }

            stmts.Add(Expression.Label(returnLabel, Expression.Constant(null, typeof(object))));
            allVars.AddRange(spPool.AllVars);

            var body = Expression.Block(typeof(object), allVars, stmts);

            // Wrap in exception translator so CLR exceptions (NPE, AIOOBE, /0, etc.) match Exec.Run exactly.
            var exVar = Expression.Parameter(typeof(Exception), "ex");
            var safeBody = Expression.TryCatch(
                body,
                Expression.Catch(exVar, Expression.Throw(Expression.Call(M_WrapJitException, exVar, Expression.Constant(m)), typeof(object)))
            );

            var lambda = Expression.Lambda<Func<Vm, Slot[], object>>(safeBody, m.Owner.Name + "." + m.Name, new[] { vmParam, slotsParam });
            return lambda.Compile();
        }

        private static JType ArithType(int kind)
        {
            switch (kind)
            {
                case 0: return JType.Int;
                case 1: return JType.Long;
                case 2: return JType.Float;
                default: return JType.Double;
            }
        }

        private static void Push(List<Expression> stmts, StackPool pool, List<JType> stack, JType t, Expression val)
        {
            if (t == JType.Null) t = JType.Obj;
            var v = pool.Get(stack.Count, t);
            stmts.Add(Expression.Assign(v, CoerceTo(val, t)));
            stack.Add(t);
        }

        private static Expression PopExpr(StackPool pool, List<JType> stack)
        {
            JType t;
            return PopTyped(pool, stack, out t);
        }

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
            if (val.Type == tgt) return val;
            return Expression.Convert(val, tgt);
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
