// Pre-decoded threaded bytecode engine with superinstructions, monomorphic inline caching,
// and zero-allocation thread-local operand stacks/argument pools (100% UWP/.NET Native safe).
using System;
using System.Collections.Generic;
using System.Threading;

namespace MicroEmu.Interp
{
    public static class Exec
    {
        // Superinstruction opcodes (>= 256)
        internal const int OP_ICONST = 256;
        internal const int OP_LOAD = 257;
        internal const int OP_STORE = 258;
        internal const int OP_LDC = 259;
        internal const int OP_ICONST_STORE = 260;
        internal const int OP_LOAD_STORE = 261;
        internal const int OP_LOAD_ICONST_IADD = 262;
        internal const int OP_LOAD_LOAD_IADD = 263;
        internal const int OP_ALOAD0_GETFIELD = 264;
        internal const int OP_IINC_GOTO = 265;
        internal const int OP_LOAD_ICONST_ISUB = 266;
        internal const int OP_LOAD_ICONST_IMUL = 267;
        internal const int OP_LOAD_LOAD_ISUB = 268;
        internal const int OP_LOAD_LOAD_IMUL = 269;
        internal const int OP_LOAD_IFZ_BASE = 270;       // 270..275: eq, ne, lt, ge, gt, le
        internal const int OP_LOAD_ICONST_IF_BASE = 280; // 280..285: eq, ne, lt, ge, gt, le
        internal const int OP_LOAD_ICONST_ISHL = 286;
        internal const int OP_LOAD_ICONST_ISHR = 287;
        internal const int OP_LOAD_ICONST_IUSHR = 288;
        internal const int OP_LOAD_ICONST_IAND = 289;
        internal const int OP_LOAD_LOAD_IALOAD = 290;
        internal const int OP_LOAD_LOAD_BALOAD = 291;
        internal const int OP_LOAD_LOAD_SALOAD = 292;
        internal const int OP_LOAD_LOAD_AALOAD = 293;
        internal const int OP_LOAD_LOAD_IF_BASE = 294;   // 294..299: eq, ne, lt, ge, gt, le

        internal struct DecodedInsn
        {
            public int Op;
            public int BytePc;
            public int Arg1;
            public int Arg2;
            public int Target;
            public object Obj;
        }

        internal sealed class DecodedMethod
        {
            public DecodedInsn[] Insns;
            public int[] PcToInsn;
        }

        internal sealed class SwitchData
        {
            public int Low;
            public int High;
            public int DefaultTarget;
            public int[] Keys;
            public int[] Targets;
        }

        public sealed class FieldRef
        {
            public string Owner, Name, Desc;
            public string DeclOwner;
            public string ScopedKey;
            public string FallbackKey;
            public int SlotIndex = -1;
            public volatile bool DeclResolved;
            public JClass StaticDecl;
            public string StaticKey;
            public bool StaticIsTyped;
            public int StaticSlotIndex = -1;
            public volatile bool StaticResolved;
        }

        public sealed class MemberRef
        {
            public string Owner, Name, Desc;
            public string[] Params;
            public bool ReturnsVoid;
            public JMethod CachedStatic;
            public volatile bool StaticChecked;
            // Polymorphic inline cache: written under lock(mr), read lock-free via PolyCount
            // acquire + PolyCls/PolyMethod volatile ordering so dual-core threads never observe
            // a class paired with another class's method.
            public readonly JClass[] PolyCls = new JClass[4];
            public readonly JMethod[] PolyMethod = new JMethod[4];
            public int PolyCount;
            public int PolyNext;
            public JMethod CachedSpecial;
            public volatile bool SpecialChecked;
            public int GfxOp; // 0 = unresolved, -1 = not a fast Graphics op, >0 = HostOp
        }

        internal sealed class ClassRef
        {
            public string Name;
            private JClass _jclass;
            private volatile bool _resolved;

            public JClass Resolve(Vm vm)
            {
                if (!_resolved) { _jclass = vm.Classes.Get(Name); _resolved = true; }
                return _jclass;
            }
        }

        [ThreadStatic] private static Stack<Slot[]> _stackPool;
        [ThreadStatic] private static Stack<Slot[]> _localPool;
        [ThreadStatic] private static Stack<object[]>[] _argPools;
        public static readonly object[] EmptyArgs = new object[0];

        // Locals used to be allocated on every method invocation. In a game loop that
        // is thousands of short-lived arrays per second, so pool them like stacks.
        internal static Slot[] RentLocals(int n)
        {
            var pool = _localPool;
            if (pool != null && pool.Count > 0)
            {
                var arr = pool.Pop();
                if (arr.Length >= n) return arr;
            }
            return new Slot[Math.Max(4, n)];
        }

        internal static void ReturnLocals(Slot[] l)
        {
            if (l == null) return;
            Array.Clear(l, 0, l.Length);
            var pool = _localPool;
            if (pool == null) _localPool = pool = new Stack<Slot[]>(32);
            if (pool.Count < 64) pool.Push(l);
        }

        internal static Slot[] RentStack(int minSize)
        {
            var pool = _stackPool;
            if (pool != null && pool.Count > 0)
            {
                var arr = pool.Pop();
                if (arr.Length >= minSize) return arr;
            }
            return new Slot[Math.Max(64, minSize)];
        }

        internal static void ReturnStack(Slot[] s, int clearLen)
        {
            if (s == null) return;
            Array.Clear(s, 0, Math.Min(s.Length, clearLen));
            var pool = _stackPool;
            if (pool == null) _stackPool = pool = new Stack<Slot[]>(32);
            if (pool.Count < 64) pool.Push(s);
        }

        internal static object[] RentArgs(int n)
        {
            if (n == 0) return EmptyArgs;
            if (n > 8) return new object[n];
            var pools = _argPools;
            if (pools != null && pools[n] != null && pools[n].Count > 0)
                return pools[n].Pop();
            return new object[n];
        }

        internal static void ReturnArgs(object[] args)
        {
            if (args == null || args.Length == 0 || args.Length > 8) return;
            Array.Clear(args, 0, args.Length);
            var pools = _argPools;
            if (pools == null) _argPools = pools = new Stack<object[]>[9];
            var pool = pools[args.Length];
            if (pool == null) pools[args.Length] = pool = new Stack<object[]>(16);
            if (pool.Count < 32) pool.Push(args);
        }

        public static object Run(Vm vm, JMethod m, Slot[] slots)
        {
            var aot = Volatile.Read(ref m.AotCompiled);
            if (aot != null)
            {
                try
                {
                    return aot(vm, slots);
                }
                finally
                {
                    ReturnLocals(slots);
                }
            }

            if (Jit.Enabled)
            {
                var jit = Volatile.Read(ref m.JitCompiled);
                if (jit != null)
                {
                    try
                    {
                        return jit(vm, slots);
                    }
                    finally
                    {
                        ReturnLocals(slots);
                    }
                }
                if (Volatile.Read(ref m.JitState) == 0 && Interlocked.Increment(ref m.JitCallCount) >= Jit.Threshold)
                {
                    jit = Jit.TryCompile(m);
                    if (jit != null)
                    {
                        try
                        {
                            return jit(vm, slots);
                        }
                        finally
                        {
                            ReturnLocals(slots);
                        }
                    }
                }
            }

            var dm = (DecodedMethod)Volatile.Read(ref m.DecodedCode) ?? GetOrDecode(m);
            var insns = dm.Insns;
            int stackSize = m.MaxStack + 4;
            Slot[] s = RentStack(stackSize);
            Slot[] l = slots;
            int sp = 0;
            int ip = 0;

            object syncObj = null;
            if (m.IsSynchronized)
            {
                syncObj = m.IsStatic
                    ? (object)JClassObj.Of(m.Owner.Name, m.Owner.IsInterface)
                    : Slots.Obj(l[0]);
                if (syncObj != null)
                {
                    Monitors.Enter(syncObj);
                    Vm.MonitorDepth++;
                }
            }

            try
            {
                while (true)
                {
                    if (vm.Stopped) throw new VmStoppedException();
                    try
                    {
                        while (true)
                        {
                            var insn = insns[ip];
                            int op = insn.Op;
                            switch (op)
                            {
                                // ---- Superinstructions ----
                                case OP_ICONST_STORE:
                                    l[insn.Arg1] = Slots.MakeInt(insn.Arg2);
                                    ip++;
                                    continue;
                                case OP_LOAD_STORE:
                                    l[insn.Arg1] = l[insn.Arg2];
                                    ip++;
                                    continue;
                                case OP_LOAD_ICONST_IADD:
                                    s[sp++] = Slots.MakeInt(unchecked(Slots.Int(l[insn.Arg1]) + insn.Arg2));
                                    ip++;
                                    continue;
                                case OP_LOAD_LOAD_IADD:
                                    s[sp++] = Slots.MakeInt(unchecked(Slots.Int(l[insn.Arg1]) + Slots.Int(l[insn.Arg2])));
                                    ip++;
                                    continue;
                                case OP_LOAD_ICONST_ISUB:
                                    s[sp++] = Slots.MakeInt(unchecked(Slots.Int(l[insn.Arg1]) - insn.Arg2));
                                    ip++;
                                    continue;
                                case OP_LOAD_ICONST_IMUL:
                                    s[sp++] = Slots.MakeInt(unchecked(Slots.Int(l[insn.Arg1]) * insn.Arg2));
                                    ip++;
                                    continue;
                                case OP_LOAD_LOAD_ISUB:
                                    s[sp++] = Slots.MakeInt(unchecked(Slots.Int(l[insn.Arg1]) - Slots.Int(l[insn.Arg2])));
                                    ip++;
                                    continue;
                                case OP_LOAD_LOAD_IMUL:
                                    s[sp++] = Slots.MakeInt(unchecked(Slots.Int(l[insn.Arg1]) * Slots.Int(l[insn.Arg2])));
                                    ip++;
                                    continue;
                                case OP_ALOAD0_GETFIELD:
                                {
                                    var fr = (FieldRef)insn.Obj;
                                    if (!fr.DeclResolved)
                                    {
                                        fr.DeclOwner = vm.ResolveFieldOwner(fr.Owner, fr.Name, fr.Desc);
                                        fr.ScopedKey = fr.DeclOwner != null ? Vm.ScopedFieldKey(fr.DeclOwner, fr.Name, fr.Desc) : null;
                                        fr.FallbackKey = Vm.FieldKey(fr.Name, fr.Desc);
                                        fr.SlotIndex = vm.ResolveFieldSlot(fr.DeclOwner, fr.ScopedKey);
                                        fr.DeclResolved = true;
                                    }
                                    object selfObj = Slots.Obj(l[0]);
                                    int sidx = fr.SlotIndex;
                                    if (sidx >= 0)
                                    {
                                        var jo = selfObj as JObject;
                                        if (jo != null && jo.FieldSlots != null && (uint)sidx < (uint)jo.FieldSlots.Length)
                                        {
                                            s[sp++] = Slots.MakeObj(Volatile.Read(ref jo.FieldSlots[sidx]));
                                            ip++;
                                            continue;
                                        }
                                    }
                                    s[sp++] = Slots.MakeObj(Vm.GetFieldFast(selfObj, fr.ScopedKey, fr.FallbackKey));
                                    ip++;
                                    continue;
                                }
                                case OP_IINC_GOTO:
                                    l[insn.Arg1] = Slots.MakeInt(unchecked(Slots.Int(l[insn.Arg1]) + insn.Arg2));
                                    if (vm.Stopped) throw new VmStoppedException();
                                    ip = insn.Target;
                                    continue;
                                case OP_LOAD_IFZ_BASE:
                                case OP_LOAD_IFZ_BASE + 1:
                                case OP_LOAD_IFZ_BASE + 2:
                                case OP_LOAD_IFZ_BASE + 3:
                                case OP_LOAD_IFZ_BASE + 4:
                                case OP_LOAD_IFZ_BASE + 5:
                                {
                                    int v = Slots.Int(l[insn.Arg1]);
                                    if (CmpI(op - OP_LOAD_IFZ_BASE, v, 0))
                                    {
                                        if (vm.Stopped) throw new VmStoppedException();
                                        ip = insn.Target;
                                    }
                                    else ip++;
                                    continue;
                                }
                                case OP_LOAD_ICONST_IF_BASE:
                                case OP_LOAD_ICONST_IF_BASE + 1:
                                case OP_LOAD_ICONST_IF_BASE + 2:
                                case OP_LOAD_ICONST_IF_BASE + 3:
                                case OP_LOAD_ICONST_IF_BASE + 4:
                                case OP_LOAD_ICONST_IF_BASE + 5:
                                {
                                    int a = Slots.Int(l[insn.Arg1]);
                                    if (CmpI(op - OP_LOAD_ICONST_IF_BASE, a, insn.Arg2))
                                    {
                                        if (vm.Stopped) throw new VmStoppedException();
                                        ip = insn.Target;
                                    }
                                    else ip++;
                                    continue;
                                }
                                case OP_LOAD_ICONST_ISHL:
                                    s[sp++] = Slots.MakeInt(Slots.Int(l[insn.Arg1]) << (insn.Arg2 & 31));
                                    ip++;
                                    continue;
                                case OP_LOAD_ICONST_ISHR:
                                    s[sp++] = Slots.MakeInt(Slots.Int(l[insn.Arg1]) >> (insn.Arg2 & 31));
                                    ip++;
                                    continue;
                                case OP_LOAD_ICONST_IUSHR:
                                    s[sp++] = Slots.MakeInt((int)((uint)Slots.Int(l[insn.Arg1]) >> (insn.Arg2 & 31)));
                                    ip++;
                                    continue;
                                case OP_LOAD_ICONST_IAND:
                                    s[sp++] = Slots.MakeInt(Slots.Int(l[insn.Arg1]) & insn.Arg2);
                                    ip++;
                                    continue;
                                case OP_LOAD_LOAD_IALOAD:
                                {
                                    var arr = (int[])Slots.Obj(l[insn.Arg1]);
                                    s[sp++] = Slots.MakeInt(arr[Slots.Int(l[insn.Arg2])]);
                                    ip++;
                                    continue;
                                }
                                case OP_LOAD_LOAD_BALOAD:
                                {
                                    var arr = (byte[])Slots.Obj(l[insn.Arg1]);
                                    s[sp++] = Slots.MakeInt((int)(sbyte)arr[Slots.Int(l[insn.Arg2])]);
                                    ip++;
                                    continue;
                                }
                                case OP_LOAD_LOAD_SALOAD:
                                {
                                    var arr = (short[])Slots.Obj(l[insn.Arg1]);
                                    s[sp++] = Slots.MakeInt((int)arr[Slots.Int(l[insn.Arg2])]);
                                    ip++;
                                    continue;
                                }
                                case OP_LOAD_LOAD_AALOAD:
                                {
                                    var arr = (object[])Slots.Obj(l[insn.Arg1]);
                                    s[sp++] = Slots.MakeObj(arr[Slots.Int(l[insn.Arg2])]);
                                    ip++;
                                    continue;
                                }
                                case OP_LOAD_LOAD_IF_BASE:
                                case OP_LOAD_LOAD_IF_BASE + 1:
                                case OP_LOAD_LOAD_IF_BASE + 2:
                                case OP_LOAD_LOAD_IF_BASE + 3:
                                case OP_LOAD_LOAD_IF_BASE + 4:
                                case OP_LOAD_LOAD_IF_BASE + 5:
                                {
                                    int a = Slots.Int(l[insn.Arg1]);
                                    int b = Slots.Int(l[insn.Arg2]);
                                    if (CmpI(op - OP_LOAD_LOAD_IF_BASE, a, b))
                                    {
                                        if (vm.Stopped) throw new VmStoppedException();
                                        ip = insn.Target;
                                    }
                                    else ip++;
                                    continue;
                                }

                                // ---- Normalized hot opcodes ----
                                case OP_ICONST:
                                    s[sp++] = Slots.MakeInt(insn.Arg1);
                                    ip++;
                                    continue;
                                case OP_LOAD:
                                    s[sp++] = l[insn.Arg1];
                                    ip++;
                                    continue;
                                case OP_STORE:
                                    l[insn.Arg1] = s[--sp];
                                    ip++;
                                    continue;
                                case OP_LDC:
                                    s[sp++] = Slots.MakeObj(insn.Obj);
                                    ip++;
                                    continue;

                                // ---- Standard opcodes ----
                                case 0: ip++; continue;
                                case 1: s[sp++] = Slots.MakeObj(null); ip++; continue;
                                case 9: case 10: s[sp++] = Slots.MakeLong((long)(op - 9)); ip++; continue;
                                case 11: case 12: case 13: s[sp++] = Slots.MakeFloat((float)(op - 11)); ip++; continue;
                                case 14: case 15: s[sp++] = Slots.MakeDouble((double)(op - 14)); ip++; continue;

                                // array loads
                                case 46: { int i = Slots.Int(s[--sp]); var a = (int[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeInt(a[i]); ip++; continue; }
                                case 47: { int i = Slots.Int(s[--sp]); var a = (long[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeLong(a[i]); ip++; continue; }
                                case 48: { int i = Slots.Int(s[--sp]); var a = (float[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeFloat(a[i]); ip++; continue; }
                                case 49: { int i = Slots.Int(s[--sp]); var a = (double[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeDouble(a[i]); ip++; continue; }
                                case 50: { int i = Slots.Int(s[--sp]); var a = (object[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeObj(a[i]); ip++; continue; }
                                case 51: { int i = Slots.Int(s[--sp]); var a = (byte[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeInt((int)(sbyte)a[i]); ip++; continue; }
                                case 52: { int i = Slots.Int(s[--sp]); var a = (char[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeInt((int)a[i]); ip++; continue; }
                                case 53: { int i = Slots.Int(s[--sp]); var a = (short[])Slots.Obj(s[--sp]); s[sp++] = Slots.MakeInt((int)a[i]); ip++; continue; }

                                // array stores (zero-boxing for primitives)
                                case 79: { int v = Slots.Int(s[--sp]); int i = Slots.Int(s[--sp]); var a = (int[])Slots.Obj(s[--sp]); a[i] = v; ip++; continue; }
                                case 80: { long v = Slots.Long(s[--sp]); int i = Slots.Int(s[--sp]); var a = (long[])Slots.Obj(s[--sp]); a[i] = v; ip++; continue; }
                                case 81: { float v = Slots.Float(s[--sp]); int i = Slots.Int(s[--sp]); var a = (float[])Slots.Obj(s[--sp]); a[i] = v; ip++; continue; }
                                case 82: { double v = Slots.Double(s[--sp]); int i = Slots.Int(s[--sp]); var a = (double[])Slots.Obj(s[--sp]); a[i] = v; ip++; continue; }
                                case 83: { object v = Slots.Obj(s[--sp]); int i = Slots.Int(s[--sp]); var a = (object[])Slots.Obj(s[--sp]); a[i] = v; ip++; continue; }
                                case 84: { int v = Slots.Int(s[--sp]); int i = Slots.Int(s[--sp]); var a = (byte[])Slots.Obj(s[--sp]); a[i] = unchecked((byte)v); ip++; continue; }
                                case 85: { int v = Slots.Int(s[--sp]); int i = Slots.Int(s[--sp]); var a = (char[])Slots.Obj(s[--sp]); a[i] = unchecked((char)v); ip++; continue; }
                                case 86: { int v = Slots.Int(s[--sp]); int i = Slots.Int(s[--sp]); var a = (short[])Slots.Obj(s[--sp]); a[i] = unchecked((short)v); ip++; continue; }

                                // stack manipulation (zero-boxing direct Slot copies)
                                case 87: sp--; ip++; continue;
                                case 88: { Slot v = s[--sp]; if (!IsCat2Slot(v)) sp--; ip++; continue; }
                                case 89: { s[sp] = s[sp - 1]; sp++; ip++; continue; }
                                case 90: { Slot v1 = s[--sp], v2 = s[--sp]; s[sp++] = v1; s[sp++] = v2; s[sp++] = v1; ip++; continue; }
                                case 91:
                                {
                                    Slot v1 = s[--sp], v2 = s[--sp];
                                    if (IsCat2Slot(v2)) { s[sp++] = v1; s[sp++] = v2; s[sp++] = v1; }
                                    else { Slot v3 = s[--sp]; s[sp++] = v1; s[sp++] = v3; s[sp++] = v2; s[sp++] = v1; }
                                    ip++; continue;
                                }
                                case 92:
                                {
                                    Slot v1 = s[--sp];
                                    if (IsCat2Slot(v1)) { s[sp++] = v1; s[sp++] = v1; }
                                    else { Slot v2 = s[--sp]; s[sp++] = v2; s[sp++] = v1; s[sp++] = v2; s[sp++] = v1; }
                                    ip++; continue;
                                }
                                case 93:
                                {
                                    Slot v1 = s[--sp];
                                    if (IsCat2Slot(v1)) { Slot v2 = s[--sp]; s[sp++] = v1; s[sp++] = v2; s[sp++] = v1; }
                                    else { Slot v2 = s[--sp], v3 = s[--sp]; s[sp++] = v2; s[sp++] = v1; s[sp++] = v3; s[sp++] = v2; s[sp++] = v1; }
                                    ip++; continue;
                                }
                                case 94:
                                {
                                    Slot v1 = s[--sp];
                                    if (IsCat2Slot(v1))
                                    {
                                        Slot v2 = s[--sp];
                                        if (IsCat2Slot(v2)) { s[sp++] = v1; s[sp++] = v2; s[sp++] = v1; }
                                        else { Slot v3 = s[--sp]; s[sp++] = v1; s[sp++] = v3; s[sp++] = v2; s[sp++] = v1; }
                                    }
                                    else
                                    {
                                        Slot v2 = s[--sp], v3 = s[--sp];
                                        if (IsCat2Slot(v3)) { s[sp++] = v2; s[sp++] = v1; s[sp++] = v3; s[sp++] = v2; s[sp++] = v1; }
                                        else { Slot v4 = s[--sp]; s[sp++] = v2; s[sp++] = v1; s[sp++] = v4; s[sp++] = v3; s[sp++] = v2; s[sp++] = v1; }
                                    }
                                    ip++; continue;
                                }
                                case 95: { Slot v1 = s[--sp], v2 = s[--sp]; s[sp++] = v1; s[sp++] = v2; ip++; continue; }

                                // int arithmetic fast-paths
                                case 96: { int b = Slots.Int(s[--sp]); s[sp - 1] = Slots.MakeInt(unchecked(Slots.Int(s[sp - 1]) + b)); ip++; continue; }
                                case 100: { int b = Slots.Int(s[--sp]); s[sp - 1] = Slots.MakeInt(unchecked(Slots.Int(s[sp - 1]) - b)); ip++; continue; }
                                case 104: { int b = Slots.Int(s[--sp]); s[sp - 1] = Slots.MakeInt(unchecked(Slots.Int(s[sp - 1]) * b)); ip++; continue; }
                                case 108: { int b = Slots.Int(s[--sp]); int a = Slots.Int(s[sp - 1]); s[sp - 1] = Slots.MakeInt(a == int.MinValue && b == -1 ? int.MinValue : a / b); ip++; continue; }
                                case 112: { int b = Slots.Int(s[--sp]); int a = Slots.Int(s[sp - 1]); s[sp - 1] = Slots.MakeInt(a == int.MinValue && b == -1 ? 0 : a % b); ip++; continue; }
                                case 132:
                                    l[insn.Arg1] = Slots.MakeInt(unchecked(Slots.Int(l[insn.Arg1]) + insn.Arg2));
                                    ip++;
                                    continue;

                                // branches
                                case 153: case 154: case 155: case 156: case 157: case 158:
                                {
                                    int v = Slots.Int(s[--sp]);
                                    if (CmpI(op - 153, v, 0))
                                    {
                                        if (vm.Stopped) throw new VmStoppedException();
                                        ip = insn.Target;
                                    }
                                    else ip++;
                                    continue;
                                }
                                case 159: case 160: case 161: case 162: case 163: case 164:
                                {
                                    int b = Slots.Int(s[--sp]), a = Slots.Int(s[--sp]);
                                    if (CmpI(op - 159, a, b))
                                    {
                                        if (vm.Stopped) throw new VmStoppedException();
                                        ip = insn.Target;
                                    }
                                    else ip++;
                                    continue;
                                }
                                case 165: case 166:
                                {
                                    object b = Slots.Obj(s[--sp]), a = Slots.Obj(s[--sp]);
                                    if (ReferenceEquals(a, b) == (op == 165))
                                    {
                                        if (vm.Stopped) throw new VmStoppedException();
                                        ip = insn.Target;
                                    }
                                    else ip++;
                                    continue;
                                }
                                case 167:
                                case 200:
                                    if (vm.Stopped) throw new VmStoppedException();
                                    ip = insn.Target;
                                    continue;
                                case 168:
                                case 201:
                                    s[sp++] = Slots.MakeInt(insn.Arg1);
                                    ip = insn.Target;
                                    continue;
                                case 169:
                                {
                                    int retBytePc = Slots.Int(l[insn.Arg1]);
                                    ip = dm.PcToInsn[retBytePc];
                                    continue;
                                }
                                case 170:
                                {
                                    var sw = (SwitchData)insn.Obj;
                                    int key = Slots.Int(s[--sp]);
                                    ip = (key < sw.Low || key > sw.High) ? sw.DefaultTarget : sw.Targets[key - sw.Low];
                                    continue;
                                }
                                case 171:
                                {
                                    var sw = (SwitchData)insn.Obj;
                                    int key = Slots.Int(s[--sp]);
                                    int target = sw.DefaultTarget;
                                    int[] keys = sw.Keys;
                                    for (int i = 0; i < keys.Length; i++)
                                    {
                                        if (keys[i] == key) { target = sw.Targets[i]; break; }
                                    }
                                    ip = target;
                                    continue;
                                }

                                // returns
                                case 172: case 173: case 174: case 175: case 176:
                                    return Slots.Obj(s[--sp]);
                                case 177:
                                    return null;

                                // fields (with flat indexed static slot fast path and instance field slot fast path)
                                case 178:
                                {
                                    var fr = (FieldRef)insn.Obj;
                                    if (!fr.StaticResolved)
                                    {
                                        JClass sdecl;
                                        string skey;
                                        bool sisTyped, sfullyInit;
                                        int sslotIdx;
                                        if (vm.ResolveStaticField(fr.Owner, fr.Name, fr.Desc, out sdecl, out skey, out sisTyped, out sslotIdx, out sfullyInit) && sfullyInit)
                                        {
                                            fr.StaticDecl = sdecl;
                                            fr.StaticKey = skey;
                                            fr.StaticIsTyped = sisTyped;
                                            fr.StaticSlotIndex = sslotIdx;
                                            fr.StaticResolved = true;
                                        }
                                    }
                                    if (fr.StaticResolved)
                                    {
                                        int sidx = fr.StaticSlotIndex;
                                        if (sidx >= 0)
                                        {
                                            s[sp++] = Slots.MakeObj(Volatile.Read(ref fr.StaticDecl.StaticSlots[sidx]));
                                        }
                                        else
                                        {
                                            object sv;
                                            if (fr.StaticIsTyped) fr.StaticDecl.TypedStatics.TryGetValue(fr.StaticKey, out sv);
                                            else fr.StaticDecl.Statics.TryGetValue(fr.StaticKey, out sv);
                                            s[sp++] = Slots.MakeObj(sv);
                                        }
                                    }
                                    else
                                    {
                                        s[sp++] = Slots.MakeObj(vm.GetStatic(fr.Owner, fr.Name, fr.Desc));
                                    }
                                    ip++;
                                    continue;
                                }
                                case 179:
                                {
                                    var fr = (FieldRef)insn.Obj;
                                    object sv = Slots.Obj(s[--sp]);
                                    if (!fr.StaticResolved)
                                    {
                                        JClass sdecl;
                                        string skey;
                                        bool sisTyped, sfullyInit;
                                        int sslotIdx;
                                        if (vm.ResolveStaticField(fr.Owner, fr.Name, fr.Desc, out sdecl, out skey, out sisTyped, out sslotIdx, out sfullyInit) && sfullyInit)
                                        {
                                            fr.StaticDecl = sdecl;
                                            fr.StaticKey = skey;
                                            fr.StaticIsTyped = sisTyped;
                                            fr.StaticSlotIndex = sslotIdx;
                                            fr.StaticResolved = true;
                                        }
                                    }
                                    if (fr.StaticResolved)
                                    {
                                        int sidx = fr.StaticSlotIndex;
                                        if (sidx >= 0)
                                        {
                                            Volatile.Write(ref fr.StaticDecl.StaticSlots[sidx], sv);
                                        }
                                        else
                                        {
                                            if (fr.StaticIsTyped) fr.StaticDecl.TypedStatics[fr.StaticKey] = sv;
                                            fr.StaticDecl.Statics[fr.Name] = sv;
                                        }
                                    }
                                    else
                                    {
                                        vm.PutStatic(fr.Owner, fr.Name, fr.Desc, sv);
                                    }
                                    ip++;
                                    continue;
                                }
                                case 180:
                                {
                                    var fr = (FieldRef)insn.Obj;
                                    if (!fr.DeclResolved)
                                    {
                                        fr.DeclOwner = vm.ResolveFieldOwner(fr.Owner, fr.Name, fr.Desc);
                                        fr.ScopedKey = fr.DeclOwner != null ? Vm.ScopedFieldKey(fr.DeclOwner, fr.Name, fr.Desc) : null;
                                        fr.FallbackKey = Vm.FieldKey(fr.Name, fr.Desc);
                                        fr.SlotIndex = vm.ResolveFieldSlot(fr.DeclOwner, fr.ScopedKey);
                                        fr.DeclResolved = true;
                                    }
                                    object recvObj = Slots.Obj(s[sp - 1]);
                                    int sidx = fr.SlotIndex;
                                    if (sidx >= 0)
                                    {
                                        var jo = recvObj as JObject;
                                        if (jo != null && jo.FieldSlots != null && (uint)sidx < (uint)jo.FieldSlots.Length)
                                        {
                                            s[sp - 1] = Slots.MakeObj(Volatile.Read(ref jo.FieldSlots[sidx]));
                                            ip++;
                                            continue;
                                        }
                                    }
                                    s[sp - 1] = Slots.MakeObj(Vm.GetFieldFast(recvObj, fr.ScopedKey, fr.FallbackKey));
                                    ip++;
                                    continue;
                                }
                                case 181:
                                {
                                    var fr = (FieldRef)insn.Obj;
                                    if (!fr.DeclResolved)
                                    {
                                        fr.DeclOwner = vm.ResolveFieldOwner(fr.Owner, fr.Name, fr.Desc);
                                        fr.ScopedKey = fr.DeclOwner != null ? Vm.ScopedFieldKey(fr.DeclOwner, fr.Name, fr.Desc) : null;
                                        fr.FallbackKey = Vm.FieldKey(fr.Name, fr.Desc);
                                        fr.SlotIndex = vm.ResolveFieldSlot(fr.DeclOwner, fr.ScopedKey);
                                        fr.DeclResolved = true;
                                    }
                                    object v = Slots.Obj(s[--sp]);
                                    object o = Slots.Obj(s[--sp]);
                                    int sidx = fr.SlotIndex;
                                    if (sidx >= 0)
                                    {
                                        var jo = o as JObject;
                                        if (jo != null && jo.FieldSlots != null && (uint)sidx < (uint)jo.FieldSlots.Length)
                                        {
                                            Volatile.Write(ref jo.FieldSlots[sidx], v);
                                            ip++;
                                            continue;
                                        }
                                    }
                                    Vm.PutFieldFast(o, fr.ScopedKey, fr.FallbackKey, v);
                                    ip++;
                                    continue;
                                }

                                // method invocations (zero-boxing direct Slot[] fast path + polymorphic inline cache)
                                case 182: case 183: case 184: case 185:
                                {
                                    var mr = (MemberRef)insn.Obj;
                                    int nArgs = mr.Params.Length;
                                    int argBase = sp - nArgs;
                                    if (op == 184 && mr.StaticChecked && mr.CachedStatic != null)
                                    {
                                        sp = argBase;
                                        object res = CallDirect(vm, mr.CachedStatic, null, s, argBase, mr.Params);
                                        if (!mr.ReturnsVoid) s[sp++] = Slots.MakeObj(res);
                                        ip++;
                                        continue;
                                    }
                                    if (op == 183 && mr.SpecialChecked && mr.CachedSpecial != null && mr.Name != "<init>")
                                    {
                                        var srecv = s[argBase - 1];
                                        if (srecv.T == Slots.TObj && srecv.O is JObject)
                                        {
                                            sp = argBase - 1;
                                            object res = CallDirect(vm, mr.CachedSpecial, srecv.O, s, argBase, mr.Params);
                                            if (!mr.ReturnsVoid) s[sp++] = Slots.MakeObj(res);
                                            ip++;
                                            continue;
                                        }
                                    }
                                    else if ((op == 182 || op == 185) && argBase > 0)
                                    {
                                        if (op == 182 && mr.GfxOp >= 0 && TryInvokeGraphicsFast(mr, s, ref sp, argBase))
                                        {
                                            ip++;
                                            continue;
                                        }
                                        var srecv = s[argBase - 1];
                                        var joFast = srecv.T == Slots.TObj ? srecv.O as JObject : null;
                                        if (joFast != null)
                                        {
                                            int pcount = Volatile.Read(ref mr.PolyCount);
                                            JMethod cachedFast = null;
                                            for (int k = 0; k < pcount; k++)
                                            {
                                                if (ReferenceEquals(Volatile.Read(ref mr.PolyCls[k]), joFast.Cls))
                                                {
                                                    cachedFast = Volatile.Read(ref mr.PolyMethod[k]);
                                                    break;
                                                }
                                            }
                                            if (cachedFast != null)
                                            {
                                                sp = argBase - 1;
                                                object res = CallDirect(vm, cachedFast, joFast, s, argBase, mr.Params);
                                                if (!mr.ReturnsVoid) s[sp++] = Slots.MakeObj(res);
                                                ip++;
                                                continue;
                                            }
                                        }
                                    }
                                    object[] args = RentArgs(nArgs);
                                    try
                                    {
                                        for (int i = nArgs - 1; i >= 0; i--) args[i] = Slots.Obj(s[--sp]);
                                        object res = null;
                                        if (op == 184)
                                        {
                                            if (!mr.StaticChecked)
                                            {
                                                if (!(mr.Owner == "java/lang/Enum" && mr.Name == "valueOf"))
                                                {
                                                    var cls = vm.Classes.Get(mr.Owner);
                                                    if (cls != null)
                                                    {
                                                        vm.EnsureInit(cls);
                                                        mr.CachedStatic = vm.FindMethod(cls, mr.Name, mr.Desc);
                                                    }
                                                }
                                                mr.StaticChecked = true;
                                            }
                                            if (mr.CachedStatic != null)
                                                res = vm.InvokeMethodFast(mr.CachedStatic, null, args);
                                            else
                                                res = vm.InvokeStaticInternal(mr.Owner, mr.Name, mr.Desc, args);
                                        }
                                        else
                                        {
                                            object recv = Slots.Obj(s[--sp]);
                                            if (op == 183 && mr.Name == "<init>" && recv is Uninit)
                                            {
                                                var u = (Uninit)recv;
                                                object host = HostBridge.NewLibrary(vm, u.Cls, mr.Desc, args);
                                                Vm.ReplaceRef(s, sp, l, recv, host);
                                            }
                                            else if (op == 183)
                                            {
                                                if (!mr.SpecialChecked && recv is JObject)
                                                {
                                                    var cls = vm.Classes.Get(mr.Owner);
                                                    if (cls != null) mr.CachedSpecial = vm.FindMethod(cls, mr.Name, mr.Desc);
                                                    mr.SpecialChecked = true;
                                                }
                                                if (mr.CachedSpecial != null && recv is JObject)
                                                    res = vm.InvokeMethodFast(mr.CachedSpecial, recv, args);
                                                else
                                                    res = vm.InvokeVirtualInternal(op, recv, mr.Owner, mr.Name, mr.Desc, args);
                                            }
                                            else
                                            {
                                                var jo = recv as JObject;
                                                JMethod cached = null;
                                                if (jo != null)
                                                {
                                                    int pcount = Volatile.Read(ref mr.PolyCount);
                                                    for (int k = 0; k < pcount; k++)
                                                    {
                                                        if (ReferenceEquals(Volatile.Read(ref mr.PolyCls[k]), jo.Cls))
                                                        {
                                                            cached = Volatile.Read(ref mr.PolyMethod[k]);
                                                            break;
                                                        }
                                                    }
                                                }
                                                if (cached != null)
                                                {
                                                    res = vm.InvokeMethodFast(cached, jo, args);
                                                }
                                                else
                                                {
                                                    res = vm.InvokeVirtualInternal(op, recv, mr.Owner, mr.Name, mr.Desc, args);
                                                    if (jo != null && mr.Name != "getClass" && !Monitors.IsMonitorCall(mr.Name, mr.Desc))
                                                    {
                                                        var resolved = vm.FindMethod(jo.Cls, mr.Name, mr.Desc);
                                                        if (resolved != null)
                                                        {
                                                            lock (mr)
                                                            {
                                                                bool exists = false;
                                                                for (int k = 0; k < mr.PolyCount; k++)
                                                                {
                                                                    if (ReferenceEquals(mr.PolyCls[k], jo.Cls)) { exists = true; break; }
                                                                }
                                                                if (!exists)
                                                                {
                                                                    int slot;
                                                                    if (mr.PolyCount < 4)
                                                                    {
                                                                        slot = mr.PolyCount;
                                                                        Volatile.Write(ref mr.PolyMethod[slot], resolved);
                                                                        Volatile.Write(ref mr.PolyCls[slot], jo.Cls);
                                                                        Volatile.Write(ref mr.PolyCount, slot + 1);
                                                                    }
                                                                    else
                                                                    {
                                                                        slot = mr.PolyNext;
                                                                        mr.PolyNext = (slot + 1) & 3;
                                                                        Volatile.Write(ref mr.PolyCls[slot], null);
                                                                        Volatile.Write(ref mr.PolyMethod[slot], resolved);
                                                                        Volatile.Write(ref mr.PolyCls[slot], jo.Cls);
                                                                    }
                                                                }
                                                            }
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                        if (!mr.ReturnsVoid) s[sp++] = Slots.MakeObj(res);
                                    }
                                    finally
                                    {
                                        ReturnArgs(args);
                                    }
                                    ip++;
                                    continue;
                                }
                                case 186:
                                {
                                    sp = InvokeDynamic(vm, m, s, sp, insn.Arg1);
                                    ip++;
                                    continue;
                                }
                                case 187: // new
                                {
                                    var cr = (ClassRef)insn.Obj;
                                    JClass k = cr.Resolve(vm);
                                    if (k != null) { vm.EnsureInit(k); s[sp++] = Slots.MakeObj(vm.NewObject(k)); }
                                    else s[sp++] = Slots.MakeObj(new Uninit(cr.Name));
                                    ip++;
                                    continue;
                                }
                                case 188: // newarray
                                {
                                    int n = Slots.Int(s[--sp]);
                                    s[sp++] = Slots.MakeObj(NewPrimArray(insn.Arg1, n));
                                    ip++;
                                    continue;
                                }
                                case 189: // anewarray
                                {
                                    int n = Slots.Int(s[--sp]);
                                    if (n < 0) throw new JavaThrow(new JThrowable("java/lang/NegativeArraySizeException", n.ToString()));
                                    s[sp++] = Slots.MakeObj(new object[n]);
                                    ip++;
                                    continue;
                                }
                                case 190: // arraylength
                                {
                                    object a = Slots.Obj(s[--sp]);
                                    if (a == null) throw new NullReferenceException("arraylength");
                                    s[sp++] = Slots.MakeInt(((Array)a).Length);
                                    ip++;
                                    continue;
                                }
                                case 191: // athrow
                                {
                                    object e = Slots.Obj(s[--sp]);
                                    if (e == null) throw new NullReferenceException("athrow");
                                    throw new JavaThrow(e);
                                }
                                case 192: // checkcast
                                {
                                    string cn = ((ClassRef)insn.Obj).Name;
                                    object o = Slots.Obj(s[sp - 1]);
                                    if (o != null && !vm.IsInstance(o, cn))
                                    {
                                        Libraries.LogLine("[Cast] checkcast " + cn + " failed: actual=" + HostBridge.RuntimeClassName(o));
                                        throw new InvalidCastException(cn);
                                    }
                                    ip++;
                                    continue;
                                }
                                case 193: // instanceof
                                {
                                    string cn = ((ClassRef)insn.Obj).Name;
                                    object o = Slots.Obj(s[--sp]);
                                    s[sp++] = Slots.MakeInt((o != null && vm.IsInstance(o, cn)) ? 1 : 0);
                                    ip++;
                                    continue;
                                }
                                case 194:
                                    Monitors.Enter(Slots.Obj(s[--sp])); Vm.MonitorDepth++; ip++; continue;
                                case 195:
                                    Monitors.Exit(Slots.Obj(s[--sp])); if (Vm.MonitorDepth > 0) Vm.MonitorDepth--; ip++; continue;
                                case 197:
                                {
                                    string desc = ((ClassRef)insn.Obj).Name;
                                    int dims = insn.Arg1;
                                    var sizes = new int[dims];
                                    for (int i = dims - 1; i >= 0; i--) sizes[i] = Slots.Int(s[--sp]);
                                    s[sp++] = Slots.MakeObj(MultiArray(desc, sizes, 0));
                                    ip++;
                                    continue;
                                }
                                case 198: case 199:
                                {
                                    object v = Slots.Obj(s[--sp]);
                                    if ((v == null) == (op == 198))
                                    {
                                        if (vm.Stopped) throw new VmStoppedException();
                                        ip = insn.Target;
                                    }
                                    else ip++;
                                    continue;
                                }

                                default:
                                    if (op >= 96 && op <= 115)
                                    {
                                        object b = Slots.Obj(s[--sp]); object a = Slots.Obj(s[--sp]);
                                        s[sp++] = Arith((op - 96) / 4, (op - 96) % 4, a, b);
                                        ip++; continue;
                                    }
                                    if (op >= 116 && op <= 119)
                                    {
                                        object a = Slots.Obj(s[--sp]);
                                        s[sp++] = Neg(op - 116, a);
                                        ip++; continue;
                                    }
                                    if (op >= 120 && op <= 125)
                                    {
                                        int sh = Slots.Int(s[--sp]); object a = Slots.Obj(s[--sp]);
                                        s[sp++] = Shift((op - 120) / 2, (op - 120) % 2, a, sh);
                                        ip++; continue;
                                    }
                                    if (op >= 126 && op <= 131)
                                    {
                                        object b = Slots.Obj(s[--sp]); object a = Slots.Obj(s[--sp]);
                                        s[sp++] = BitOp((op - 126) / 2, (op - 126) % 2, a, b);
                                        ip++; continue;
                                    }
                                    if (op >= 133 && op <= 147)
                                    {
                                        s[sp - 1] = Conv(op, Slots.Obj(s[sp - 1]));
                                        ip++; continue;
                                    }
                                    if (op >= 148 && op <= 152)
                                    {
                                        object b = Slots.Obj(s[--sp]), a = Slots.Obj(s[--sp]);
                                        s[sp++] = Slots.MakeInt(CompareVal(op, a, b));
                                        ip++; continue;
                                    }
                                    throw new InvalidOperationException("unsupported opcode " + op + " at pc " + insn.BytePc);
                            }
                        }
                    }
                    catch (Exception t)
                    {
                        object ex = ExceptionValue(t);
                        if (ex == null) throw;
                        int ipc = ip >= 0 && ip < insns.Length ? insns[ip].BytePc : 0;
                        int h = vm.FindHandler(m, ipc, ex);
                        if (h < 0)
                        {
                            var jt = t as JavaThrow;
                            if (jt == null) jt = new JavaThrow(ex);
                            if (string.IsNullOrEmpty(jt.Detail))
                            {
                                jt.Detail = FormatFrameDetail(m, ipc, s, sp, l);
                                Vm.Log("[VM] Uncaught " + jt.Message + " at " + m.Owner.Name + "." + m.Name + " | " + jt.Detail);
                            }
                            jt.AddFrame(m.Owner.Name + "." + m.Name + m.Desc + " (pc=" + ipc + ")");
                            throw jt;
                        }
                        sp = 0;
                        s[sp++] = Slots.MakeObj(ex);
                        ip = dm.PcToInsn[h];
                    }
                }
            }
            finally
            {
                if (syncObj != null)
                {
                    if (Vm.MonitorDepth > 0) Vm.MonitorDepth--;
                    Monitors.Exit(syncObj);
                }
                ReturnStack(s, stackSize);
                ReturnLocals(l);
            }
        }

        // ---------- bytecode decoder & superinstruction fusion ----------

        internal static DecodedMethod GetOrDecode(JMethod m)
        {
            byte[] c = m.Code;
            object[] cp = m.Owner.Cp;
            int[] tags = m.Owner.Tags;
            int len = c.Length;

            // Pass 1: mark all branch & exception handler targets so superinstructions never fuse across them.
            var isTarget = new bool[len + 1];
            if (m.Handlers != null)
            {
                for (int i = 0; i < m.Handlers.Length; i++)
                {
                    int[] h = m.Handlers[i];
                    if (h[0] >= 0 && h[0] <= len) isTarget[h[0]] = true;
                    if (h[1] >= 0 && h[1] <= len) isTarget[h[1]] = true;
                    if (h[2] >= 0 && h[2] <= len) isTarget[h[2]] = true;
                }
            }
            for (int pc = 0; pc < len;)
            {
                int op = c[pc] & 0xff;
                int next = NextPc(c, pc, op);
                if ((op >= 153 && op <= 168) || op == 198 || op == 199)
                {
                    int t = pc + S16(c, pc + 1);
                    if (t >= 0 && t < len) isTarget[t] = true;
                    if (op == 168 && next <= len) isTarget[next] = true;
                }
                else if (op == 200 || op == 201)
                {
                    int t = pc + S32(c, pc + 1);
                    if (t >= 0 && t < len) isTarget[t] = true;
                    if (op == 201 && next <= len) isTarget[next] = true;
                }
                else if (op == 170)
                {
                    int bas = (pc + 4) & ~3;
                    int dflt = pc + S32(c, bas);
                    if (dflt >= 0 && dflt < len) isTarget[dflt] = true;
                    int low = S32(c, bas + 4), high = S32(c, bas + 8);
                    int cnt = high - low + 1;
                    for (int k = 0; k < cnt; k++)
                    {
                        int t = pc + S32(c, bas + 12 + 4 * k);
                        if (t >= 0 && t < len) isTarget[t] = true;
                    }
                }
                else if (op == 171)
                {
                    int bas = (pc + 4) & ~3;
                    int dflt = pc + S32(c, bas);
                    if (dflt >= 0 && dflt < len) isTarget[dflt] = true;
                    int npairs = S32(c, bas + 4);
                    for (int k = 0; k < npairs; k++)
                    {
                        int t = pc + S32(c, bas + 8 + 8 * k + 4);
                        if (t >= 0 && t < len) isTarget[t] = true;
                    }
                }
                pc = next;
            }

            // Pass 2: decode & fuse superinstructions
            var pcToInsn = new int[len + 1];
            for (int i = 0; i < pcToInsn.Length; i++) pcToInsn[i] = -1;
            var list = new List<DecodedInsn>(len);

            for (int pc = 0; pc < len;)
            {
                pcToInsn[pc] = list.Count;
                int op = c[pc] & 0xff;

                // Try superinstruction fusion when following instructions are not branch/handler targets.
                int constVal;
                int nextPc1;
                if (TryDecodeIcon(c, pc, out constVal, out nextPc1) && nextPc1 < len && !isTarget[nextPc1])
                {
                    int storeIdx, nextPc2;
                    if (TryDecodeStore(c, nextPc1, out storeIdx, out nextPc2))
                    {
                        list.Add(new DecodedInsn { Op = OP_ICONST_STORE, BytePc = pc, Arg1 = storeIdx, Arg2 = constVal });
                        pc = nextPc2;
                        continue;
                    }
                }

                int loadIdx;
                if (TryDecodeLoad(c, pc, out loadIdx, out nextPc1) && nextPc1 < len && !isTarget[nextPc1])
                {
                    int op2 = c[nextPc1] & 0xff;
                    int storeIdx, nextPc2;
                    if (TryDecodeStore(c, nextPc1, out storeIdx, out nextPc2))
                    {
                        list.Add(new DecodedInsn { Op = OP_LOAD_STORE, BytePc = pc, Arg1 = storeIdx, Arg2 = loadIdx });
                        pc = nextPc2;
                        continue;
                    }
                    if (loadIdx == 0 && op2 == 180)
                    {
                        var fr = GetFieldRef(m, cp, U2(c, nextPc1 + 1));
                        list.Add(new DecodedInsn { Op = OP_ALOAD0_GETFIELD, BytePc = pc, Obj = fr });
                        pc = nextPc1 + 3;
                        continue;
                    }
                    if (op2 >= 153 && op2 <= 158)
                    {
                        list.Add(new DecodedInsn
                        {
                            Op = OP_LOAD_IFZ_BASE + (op2 - 153),
                            BytePc = pc,
                            Arg1 = loadIdx,
                            Target = nextPc1 + S16(c, nextPc1 + 1)
                        });
                        pc = nextPc1 + 3;
                        continue;
                    }
                    int c2;
                    if (TryDecodeIcon(c, nextPc1, out c2, out nextPc2) && nextPc2 < len && !isTarget[nextPc2])
                    {
                        int op3 = c[nextPc2] & 0xff;
                        int binOp = op3 == 96 ? OP_LOAD_ICONST_IADD :
                                    op3 == 100 ? OP_LOAD_ICONST_ISUB :
                                    op3 == 104 ? OP_LOAD_ICONST_IMUL :
                                    op3 == 120 ? OP_LOAD_ICONST_ISHL :
                                    op3 == 122 ? OP_LOAD_ICONST_ISHR :
                                    op3 == 124 ? OP_LOAD_ICONST_IUSHR :
                                    op3 == 126 ? OP_LOAD_ICONST_IAND : 0;
                        if (binOp != 0)
                        {
                            list.Add(new DecodedInsn { Op = binOp, BytePc = pc, Arg1 = loadIdx, Arg2 = c2 });
                            pc = nextPc2 + 1;
                            continue;
                        }
                        if (op3 >= 159 && op3 <= 164)
                        {
                            list.Add(new DecodedInsn
                            {
                                Op = OP_LOAD_ICONST_IF_BASE + (op3 - 159),
                                BytePc = pc,
                                Arg1 = loadIdx,
                                Arg2 = c2,
                                Target = nextPc2 + S16(c, nextPc2 + 1)
                            });
                            pc = nextPc2 + 3;
                            continue;
                        }
                    }
                    int loadIdx2;
                    if (TryDecodeLoad(c, nextPc1, out loadIdx2, out nextPc2) && nextPc2 < len && !isTarget[nextPc2])
                    {
                        int op3 = c[nextPc2] & 0xff;
                        int binOp = op3 == 96 ? OP_LOAD_LOAD_IADD :
                                    op3 == 100 ? OP_LOAD_LOAD_ISUB :
                                    op3 == 104 ? OP_LOAD_LOAD_IMUL :
                                    op3 == 46 ? OP_LOAD_LOAD_IALOAD :
                                    op3 == 51 ? OP_LOAD_LOAD_BALOAD :
                                    op3 == 53 ? OP_LOAD_LOAD_SALOAD :
                                    op3 == 50 ? OP_LOAD_LOAD_AALOAD : 0;
                        if (binOp != 0)
                        {
                            list.Add(new DecodedInsn { Op = binOp, BytePc = pc, Arg1 = loadIdx, Arg2 = loadIdx2 });
                            pc = nextPc2 + 1;
                            continue;
                        }
                        if (op3 >= 159 && op3 <= 164)
                        {
                            list.Add(new DecodedInsn
                            {
                                Op = OP_LOAD_LOAD_IF_BASE + (op3 - 159),
                                BytePc = pc,
                                Arg1 = loadIdx,
                                Arg2 = loadIdx2,
                                Target = nextPc2 + S16(c, nextPc2 + 1)
                            });
                            pc = nextPc2 + 3;
                            continue;
                        }
                    }
                }

                if (op == 132 && pc + 3 < len && !isTarget[pc + 3])
                {
                    int op2 = c[pc + 3] & 0xff;
                    if (op2 == 167 || op2 == 200)
                    {
                        int target = (op2 == 167) ? ((pc + 3) + S16(c, pc + 4)) : ((pc + 3) + S32(c, pc + 4));
                        list.Add(new DecodedInsn
                        {
                            Op = OP_IINC_GOTO,
                            BytePc = pc,
                            Arg1 = c[pc + 1] & 0xff,
                            Arg2 = (sbyte)c[pc + 2],
                            Target = target
                        });
                        pc = (op2 == 167) ? (pc + 6) : (pc + 8);
                        continue;
                    }
                }

                // Single instruction decode
                var insn = new DecodedInsn { Op = op, BytePc = pc };
                if (op >= 2 && op <= 8) { insn.Op = OP_ICONST; insn.Arg1 = op - 3; pc += 1; }
                else if (op == 16) { insn.Op = OP_ICONST; insn.Arg1 = (sbyte)c[pc + 1]; pc += 2; }
                else if (op == 17) { insn.Op = OP_ICONST; insn.Arg1 = S16(c, pc + 1); pc += 3; }
                else if (op == 18) { insn.Op = OP_LDC; insn.Obj = ClassParser.Constant(cp, tags, c[pc + 1] & 0xff); pc += 2; }
                else if (op == 19 || op == 20) { insn.Op = OP_LDC; insn.Obj = ClassParser.Constant(cp, tags, U2(c, pc + 1)); pc += 3; }
                else if (op >= 21 && op <= 25) { insn.Op = OP_LOAD; insn.Arg1 = c[pc + 1] & 0xff; pc += 2; }
                else if (op >= 26 && op <= 45) { insn.Op = OP_LOAD; insn.Arg1 = (op - 26) & 3; pc += 1; }
                else if (op >= 54 && op <= 58) { insn.Op = OP_STORE; insn.Arg1 = c[pc + 1] & 0xff; pc += 2; }
                else if (op >= 59 && op <= 78) { insn.Op = OP_STORE; insn.Arg1 = (op - 59) & 3; pc += 1; }
                else if (op == 132) { insn.Arg1 = c[pc + 1] & 0xff; insn.Arg2 = (sbyte)c[pc + 2]; pc += 3; }
                else if ((op >= 153 && op <= 167) || op == 198 || op == 199) { insn.Target = pc + S16(c, pc + 1); pc += 3; }
                else if (op == 168) { insn.Arg1 = pc + 3; insn.Target = pc + S16(c, pc + 1); pc += 3; }
                else if (op == 169) { insn.Arg1 = c[pc + 1] & 0xff; pc += 2; }
                else if (op == 170)
                {
                    int bas = (pc + 4) & ~3;
                    int dflt = pc + S32(c, bas);
                    int low = S32(c, bas + 4), high = S32(c, bas + 8);
                    int cnt = Math.Max(0, high - low + 1);
                    var targets = new int[cnt];
                    for (int k = 0; k < cnt; k++) targets[k] = pc + S32(c, bas + 12 + 4 * k);
                    insn.Obj = new SwitchData { Low = low, High = high, DefaultTarget = dflt, Targets = targets };
                    pc = bas + 12 + 4 * cnt;
                }
                else if (op == 171)
                {
                    int bas = (pc + 4) & ~3;
                    int dflt = pc + S32(c, bas);
                    int npairs = Math.Max(0, S32(c, bas + 4));
                    var keys = new int[npairs];
                    var targets = new int[npairs];
                    for (int k = 0; k < npairs; k++)
                    {
                        int p = bas + 8 + 8 * k;
                        keys[k] = S32(c, p);
                        targets[k] = pc + S32(c, p + 4);
                    }
                    insn.Obj = new SwitchData { DefaultTarget = dflt, Keys = keys, Targets = targets };
                    pc = bas + 8 + 8 * npairs;
                }
                else if (op >= 178 && op <= 181) { insn.Obj = GetFieldRef(m, cp, U2(c, pc + 1)); pc += 3; }
                else if (op >= 182 && op <= 185) { insn.Obj = GetMemberRef(m, cp, U2(c, pc + 1)); pc += (op == 185) ? 5 : 3; }
                else if (op == 186) { insn.Arg1 = U2(c, pc + 1); pc += 5; }
                else if (op == 187 || op == 192 || op == 193) { insn.Obj = GetClassRef(m, cp, U2(c, pc + 1)); pc += 3; }
                else if (op == 188) { insn.Arg1 = c[pc + 1] & 0xff; pc += 2; }
                else if (op == 189) { pc += 3; }
                else if (op == 196)
                {
                    int op2 = c[pc + 1] & 0xff;
                    int idx = U2(c, pc + 2);
                    if (op2 == 132) { insn.Op = 132; insn.Arg1 = idx; insn.Arg2 = S16(c, pc + 4); pc += 6; }
                    else if (op2 >= 21 && op2 <= 25) { insn.Op = OP_LOAD; insn.Arg1 = idx; pc += 4; }
                    else if (op2 >= 54 && op2 <= 58) { insn.Op = OP_STORE; insn.Arg1 = idx; pc += 4; }
                    else if (op2 == 169) { insn.Op = 169; insn.Arg1 = idx; pc += 4; }
                    else throw new InvalidOperationException("bad wide opcode " + op2);
                }
                else if (op == 197) { insn.Obj = GetClassRef(m, cp, U2(c, pc + 1)); insn.Arg1 = c[pc + 3] & 0xff; pc += 4; }
                else if (op == 200) { insn.Target = pc + S32(c, pc + 1); pc += 5; }
                else if (op == 201) { insn.Arg1 = pc + 5; insn.Target = pc + S32(c, pc + 1); pc += 5; }
                else { pc += 1; }

                list.Add(insn);
            }

            // Pass 3: resolve bytePc targets -> decoded instruction indices
            var arr = list.ToArray();
            for (int i = 0; i < arr.Length; i++)
            {
                int op = arr[i].Op;
                if ((op >= 153 && op <= 168) || op == 198 || op == 199 || op == 200 || op == 201
                    || op == OP_IINC_GOTO
                    || (op >= OP_LOAD_IFZ_BASE && op <= OP_LOAD_IFZ_BASE + 5)
                    || (op >= OP_LOAD_ICONST_IF_BASE && op <= OP_LOAD_ICONST_IF_BASE + 5)
                    || (op >= OP_LOAD_LOAD_IF_BASE && op <= OP_LOAD_LOAD_IF_BASE + 5))
                {
                    arr[i].Target = pcToInsn[arr[i].Target];
                }
                else if (op == 170 || op == 171)
                {
                    var sw = (SwitchData)arr[i].Obj;
                    sw.DefaultTarget = pcToInsn[sw.DefaultTarget];
                    for (int k = 0; k < sw.Targets.Length; k++) sw.Targets[k] = pcToInsn[sw.Targets[k]];
                }
            }

            var dm = new DecodedMethod { Insns = arr, PcToInsn = pcToInsn };
            var existing = Interlocked.CompareExchange(ref m.DecodedCode, dm, null) as DecodedMethod;
            return existing ?? dm;
        }

        private static bool TryDecodeIcon(byte[] c, int pc, out int val, out int nextPc)
        {
            int op = c[pc] & 0xff;
            if (op >= 2 && op <= 8) { val = op - 3; nextPc = pc + 1; return true; }
            if (op == 16) { val = (sbyte)c[pc + 1]; nextPc = pc + 2; return true; }
            if (op == 17) { val = S16(c, pc + 1); nextPc = pc + 3; return true; }
            val = 0; nextPc = pc; return false;
        }

        private static bool TryDecodeLoad(byte[] c, int pc, out int idx, out int nextPc)
        {
            int op = c[pc] & 0xff;
            if (op >= 21 && op <= 25) { idx = c[pc + 1] & 0xff; nextPc = pc + 2; return true; }
            if (op >= 26 && op <= 45) { idx = (op - 26) & 3; nextPc = pc + 1; return true; }
            idx = 0; nextPc = pc; return false;
        }

        private static bool TryDecodeStore(byte[] c, int pc, out int idx, out int nextPc)
        {
            int op = c[pc] & 0xff;
            if (op >= 54 && op <= 58) { idx = c[pc + 1] & 0xff; nextPc = pc + 2; return true; }
            if (op >= 59 && op <= 78) { idx = (op - 59) & 3; nextPc = pc + 1; return true; }
            idx = 0; nextPc = pc; return false;
        }

        private static int NextPc(byte[] c, int pc, int op)
        {
            if (op == 16 || op == 18 || (op >= 21 && op <= 25) || (op >= 54 && op <= 58) || op == 169 || op == 188) return pc + 2;
            if (op == 17 || op == 19 || op == 20 || op == 132 || (op >= 153 && op <= 168) || (op >= 178 && op <= 184) || op == 187 || op == 189 || op == 192 || op == 193 || op == 198 || op == 199) return pc + 3;
            if (op == 197) return pc + 4;
            if (op == 185 || op == 186 || op == 200 || op == 201) return pc + 5;
            if (op == 196) return (c[pc + 1] & 0xff) == 132 ? pc + 6 : pc + 4;
            if (op == 170)
            {
                int bas = (pc + 4) & ~3;
                int low = S32(c, bas + 4), high = S32(c, bas + 8);
                return bas + 12 + 4 * Math.Max(0, high - low + 1);
            }
            if (op == 171)
            {
                int bas = (pc + 4) & ~3;
                return bas + 8 + 8 * Math.Max(0, S32(c, bas + 4));
            }
            return pc + 1;
        }

        // ---------- diagnostics & exception mapping ----------

        private static string FormatFrameDetail(JMethod m, int ipc, Slot[] stack, int sp, Slot[] locals)
        {
            try
            {
                byte[] code = m.Code;
                object[] cp = m.Owner.Cp;
                int[] tags = m.Owner.Tags;
                var sb = new System.Text.StringBuilder();
                int op = ipc >= 0 && ipc < code.Length ? (code[ipc] & 0xff) : -1;
                sb.Append("op=").Append(op).Append(" pc=").Append(ipc);
                int lo = Math.Max(0, ipc - 12);
                int hi = Math.Min(code.Length, ipc + 8);
                sb.Append(" bytes=[");
                for (int i = lo; i < hi; i++)
                {
                    if (i > lo) sb.Append(' ');
                    if (i == ipc) sb.Append('*');
                    sb.Append(code[i].ToString("X2"));
                }
                sb.Append("] sp=").Append(sp);
                if (sp > 0)
                {
                    sb.Append(" stack=[");
                    int start = Math.Max(0, sp - 4);
                    for (int i = start; i < sp; i++)
                    {
                        if (i > start) sb.Append(", ");
                        sb.Append(DescribeVal(Slots.Obj(stack[i])));
                    }
                    sb.Append(']');
                }
                if (locals != null && locals.Length > 0)
                {
                    sb.Append(" locals=[");
                    int n = Math.Min(12, locals.Length);
                    for (int i = 0; i < n; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        sb.Append(i).Append(':').Append(DescribeVal(Slots.Obj(locals[i])));
                    }
                    sb.Append(']');
                }
                var refs = new System.Text.StringBuilder();
                for (int i = lo; i + 2 < hi; i++)
                {
                    int bop = code[i] & 0xff;
                    if (bop >= 178 && bop <= 185)
                    {
                        int idx = U2(code, i + 1);
                        if (idx > 0 && idx < tags.Length)
                        {
                            if (bop <= 181 && tags[idx] == 9)
                            {
                                FieldRef fr = GetFieldRef(m, cp, idx);
                                if (refs.Length > 0) refs.Append(", ");
                                refs.Append('@').Append(i).Append(':').Append(fr.Owner).Append('.').Append(fr.Name).Append(':').Append(fr.Desc);
                            }
                            else if (bop >= 182 && (tags[idx] == 10 || tags[idx] == 11))
                            {
                                MemberRef mr = GetMemberRef(m, cp, idx);
                                if (refs.Length > 0) refs.Append(", ");
                                refs.Append('@').Append(i).Append(':').Append(mr.Owner).Append('.').Append(mr.Name).Append(mr.Desc);
                            }
                        }
                    }
                }
                if (refs.Length > 0) sb.Append(" refs=[").Append(refs).Append(']');
                return sb.ToString();
            }
            catch { return ""; }
        }

        private static string DescribeVal(object v)
        {
            if (v == null) return "null";
            var jo = v as JObject;
            if (jo != null) return jo.Cls.Name;
            var arr = v as Array;
            if (arr != null) return v.GetType().Name + "(" + arr.Length + ")";
            if (v is string) return "\"" + ((string)v).Replace("\n", "\\n") + "\"";
            return v.ToString();
        }

        private static readonly HashSet<string> _loggedVmWarnings = new HashSet<string>();

        private static void LogOnce(string tag, string msg)
        {
            string key = tag + msg;
            lock (_loggedVmWarnings)
            {
                if (_loggedVmWarnings.Count > 256 || !_loggedVmWarnings.Add(key)) return;
            }
            Vm.Log(tag + msg);
        }

        private static object ExceptionValue(Exception t)
        {
            var jt = t as JavaThrow;
            if (jt != null) return jt.Obj;
            if (t is MissingMethodException) { LogOnce("[VM] NoSuchMethod: ", t.Message); return new JThrowable("java/lang/NoSuchMethodError", t.Message); }
            if (t is NullReferenceException) return new JThrowable("java/lang/NullPointerException", null);
            if (t is IndexOutOfRangeException) return new JThrowable("java/lang/ArrayIndexOutOfBoundsException", t.Message);
            if (t is DivideByZeroException) return new JThrowable("java/lang/ArithmeticException", "/ by zero");
            if (t is ArgumentOutOfRangeException) return new JThrowable("java/lang/StringIndexOutOfBoundsException", t.Message);
            if (t is ArgumentException) return new JThrowable("java/lang/IllegalArgumentException", t.Message);
            if (t is FormatException || t is OverflowException) return new JThrowable("java/lang/NumberFormatException", t.Message);
            if (t is NotSupportedException) { LogOnce("[VM] Unsupported: ", t.Message); return new JThrowable("java/lang/UnsupportedOperationException", t.Message); }
            if (t is System.Threading.SynchronizationLockException) return new JThrowable("java/lang/IllegalMonitorStateException", t.Message);
            if (t is TypeLoadException) return new JThrowable("java/lang/ClassNotFoundException", t.Message);
            if (t is MicroEmu.Media.CameraException) return new JThrowable("javax/microedition/media/MediaException", t.Message);
            if (t is System.IO.FileNotFoundException) return new JThrowable("java/io/FileNotFoundException", t.Message);
            if (t is System.IO.EndOfStreamException) return new JThrowable("java/io/EOFException", t.Message);
            if (t is System.IO.InvalidDataException) return new JThrowable("java/lang/IllegalArgumentException", t.Message);
            if (t is System.IO.IOException || t is System.Net.Http.HttpRequestException || t is System.Threading.Tasks.TaskCanceledException || t is TimeoutException)
                return new JThrowable("java/io/IOException", t.Message);
            if (t is InvalidCastException) return new JThrowable("java/lang/ClassCastException", t.Message);
            var hj = t as HostJavaException;
            if (hj != null) return new JThrowable(hj.ClassName, hj.Message);
            return null;
        }

        // ---------- arithmetic & conversion helpers ----------

        private static int CompareVal(int op, object a, object b)
        {
            if (op == 148)
            {
                long x = Vm.AsLong(a), y = Vm.AsLong(b);
                return x < y ? -1 : (x == y ? 0 : 1);
            }
            if (op == 149 || op == 150)
            {
                float x = Vm.AsFloat(a), y = Vm.AsFloat(b);
                if (float.IsNaN(x) || float.IsNaN(y)) return (op == 149) ? -1 : 1;
                return x < y ? -1 : (x == y ? 0 : 1);
            }
            double dx = Vm.AsDouble(a), dy = Vm.AsDouble(b);
            if (double.IsNaN(dx) || double.IsNaN(dy)) return (op == 151) ? -1 : 1;
            return dx < dy ? -1 : (dx == dy ? 0 : 1);
        }

        private static Slot Arith(int k, int t, object a, object b)
        {
            switch (t)
            {
                case 0:
                {
                    int x = Vm.AsInt(a), y = Vm.AsInt(b);
                    switch (k)
                    {
                        case 0: return Slots.MakeInt(unchecked(x + y));
                        case 1: return Slots.MakeInt(unchecked(x - y));
                        case 2: return Slots.MakeInt(unchecked(x * y));
                        case 3: return Slots.MakeInt(x / y);
                        default: return Slots.MakeInt(x % y);
                    }
                }
                case 1:
                {
                    long x = Vm.AsLong(a), y = Vm.AsLong(b);
                    switch (k)
                    {
                        case 0: return Slots.MakeLong(unchecked(x + y));
                        case 1: return Slots.MakeLong(unchecked(x - y));
                        case 2: return Slots.MakeLong(unchecked(x * y));
                        case 3: return Slots.MakeLong(x / y);
                        default: return Slots.MakeLong(x % y);
                    }
                }
                case 2:
                {
                    float x = Vm.AsFloat(a), y = Vm.AsFloat(b);
                    switch (k)
                    {
                        case 0: return Slots.MakeFloat(x + y);
                        case 1: return Slots.MakeFloat(x - y);
                        case 2: return Slots.MakeFloat(x * y);
                        case 3: return Slots.MakeFloat(x / y);
                        default: return Slots.MakeFloat(x % y);
                    }
                }
                default:
                {
                    double x = Vm.AsDouble(a), y = Vm.AsDouble(b);
                    switch (k)
                    {
                        case 0: return Slots.MakeDouble(x + y);
                        case 1: return Slots.MakeDouble(x - y);
                        case 2: return Slots.MakeDouble(x * y);
                        case 3: return Slots.MakeDouble(x / y);
                        default: return Slots.MakeDouble(x % y);
                    }
                }
            }
        }

        private static Slot Neg(int t, object a)
        {
            switch (t)
            {
                case 0: return Slots.MakeInt(unchecked(-Vm.AsInt(a)));
                case 1: return Slots.MakeLong(unchecked(-Vm.AsLong(a)));
                case 2: return Slots.MakeFloat(-Vm.AsFloat(a));
                default: return Slots.MakeDouble(-Vm.AsDouble(a));
            }
        }

        private static Slot Shift(int kind, int t, object a, int s)
        {
            if (t == 0)
            {
                int x = Vm.AsInt(a);
                switch (kind)
                {
                    case 0: return Slots.MakeInt(x << s);
                    case 1: return Slots.MakeInt(x >> s);
                    default: return Slots.MakeInt((int)((uint)x >> s));
                }
            }
            long lx = Vm.AsLong(a);
            switch (kind)
            {
                case 0: return Slots.MakeLong(lx << s);
                case 1: return Slots.MakeLong(lx >> s);
                default: return Slots.MakeLong((long)((ulong)lx >> s));
            }
        }

        private static Slot BitOp(int kind, int t, object a, object b)
        {
            if (t == 0)
            {
                int x = Vm.AsInt(a), y = Vm.AsInt(b);
                switch (kind)
                {
                    case 0: return Slots.MakeInt(x & y);
                    case 1: return Slots.MakeInt(x | y);
                    default: return Slots.MakeInt(x ^ y);
                }
            }
            long lx = Vm.AsLong(a), ly = Vm.AsLong(b);
            switch (kind)
            {
                case 0: return Slots.MakeLong(lx & ly);
                case 1: return Slots.MakeLong(lx | ly);
                default: return Slots.MakeLong(lx ^ ly);
            }
        }

        private static Slot Conv(int op, object v)
        {
            switch (op)
            {
                case 133: return Slots.MakeLong((long)Vm.AsInt(v));
                case 134: return Slots.MakeFloat((float)Vm.AsInt(v));
                case 135: return Slots.MakeDouble((double)Vm.AsInt(v));
                case 136: return Slots.MakeInt(unchecked((int)Vm.AsLong(v)));
                case 137: return Slots.MakeFloat((float)Vm.AsLong(v));
                case 138: return Slots.MakeDouble((double)Vm.AsLong(v));
                case 139: return Slots.MakeInt(JavaF2I(Vm.AsFloat(v)));
                case 140: return Slots.MakeLong(JavaF2L(Vm.AsFloat(v)));
                case 141: return Slots.MakeDouble((double)Vm.AsFloat(v));
                case 142: return Slots.MakeInt(JavaD2I(Vm.AsDouble(v)));
                case 143: return Slots.MakeLong(JavaD2L(Vm.AsDouble(v)));
                case 144: return Slots.MakeFloat((float)Vm.AsDouble(v));
                case 145: return Slots.MakeInt((int)unchecked((sbyte)Vm.AsInt(v)));
                case 146: return Slots.MakeInt((int)unchecked((char)Vm.AsInt(v)));
                case 147: return Slots.MakeInt((int)unchecked((short)Vm.AsInt(v)));
                default: throw new InvalidOperationException("bad conversion " + op);
            }
        }

        public static int JavaF2I(float x) { return JavaD2I(x); }
        public static long JavaF2L(float x) { return JavaD2L(x); }
        public static int JavaD2I(double x)
        {
            if (double.IsNaN(x)) return 0;
            if (x >= int.MaxValue) return int.MaxValue;
            if (x <= int.MinValue) return int.MinValue;
            return (int)x;
        }
        public static long JavaD2L(double x)
        {
            if (double.IsNaN(x)) return 0L;
            if (x >= long.MaxValue) return long.MaxValue;
            if (x <= long.MinValue) return long.MinValue;
            return (long)x;
        }

        private static bool IsCat2(object v) { return v is long || v is double; }
        private static bool IsCat2Slot(Slot x)
        {
            return x.T == Slots.TLong || x.T == Slots.TDouble ||
                   (x.T == Slots.TObj && (x.O is long || x.O is double));
        }

        // Direct zero-boxing fast-path for javax/microedition/lcdui/Graphics calls.
        // Bypasses RentArgs, Slots.Obj boxing, NormalizeArgs, InvokeVirtualCore, and HostBridge.
        private static bool TryInvokeGraphicsFast(MemberRef mr, Slot[] s, ref int sp, int argBase)
        {
            if (argBase <= 0) return false;
            var jg = s[argBase - 1].T == Slots.TObj ? s[argBase - 1].O as JGraphics : null;
            if (jg == null) return false;
            var g = jg.G;
            if (g == null) return false;
            int gop = mr.GfxOp;
            if (gop == 0)
            {
                gop = HostSig.Resolve(HostSig.Graphics, mr.Name, mr.Desc);
                mr.GfxOp = gop > 0 ? gop : -1;
            }
            if (gop < 0) return false;
            long t0 = DateTime.UtcNow.Ticks;
            switch (gop)
            {
                case (int)HostOp.G_SetColor_I:
                    g.SetColor(Slots.Int(s[argBase])); sp = argBase - 1; break;
                case (int)HostOp.G_SetColor_III:
                    g.SetColor(Slots.Int(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2])); sp = argBase - 1; break;
                case (int)HostOp.G_GetColor:
                    s[argBase - 1] = Slots.MakeInt(g.Color); sp = argBase; break;
                case (int)HostOp.G_FillRect:
                    g.FillRect(Slots.Int(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3])); sp = argBase - 1; break;
                case (int)HostOp.G_DrawRect:
                    g.DrawRect(Slots.Int(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3])); sp = argBase - 1; break;
                case (int)HostOp.G_DrawLine:
                    g.DrawLine(Slots.Int(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3])); sp = argBase - 1; break;
                case (int)HostOp.G_FillTriangle:
                    g.FillTriangle(Slots.Int(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3]), Slots.Int(s[argBase + 4]), Slots.Int(s[argBase + 5])); sp = argBase - 1; break;
                case (int)HostOp.G_Translate:
                    g.Translate(Slots.Int(s[argBase]), Slots.Int(s[argBase + 1])); sp = argBase - 1; break;
                case (int)HostOp.G_GetTranslateX:
                    s[argBase - 1] = Slots.MakeInt(g.TranslateX); sp = argBase; break;
                case (int)HostOp.G_GetTranslateY:
                    s[argBase - 1] = Slots.MakeInt(g.TranslateY); sp = argBase; break;
                case (int)HostOp.G_SetClip:
                    g.SetClip(Slots.Int(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3])); sp = argBase - 1; break;
                case (int)HostOp.G_ClipRect:
                    g.ClipRect(Slots.Int(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3])); sp = argBase - 1; break;
                case (int)HostOp.G_GetClipX:
                    s[argBase - 1] = Slots.MakeInt(g.ClipX); sp = argBase; break;
                case (int)HostOp.G_GetClipY:
                    s[argBase - 1] = Slots.MakeInt(g.ClipY); sp = argBase; break;
                case (int)HostOp.G_GetClipWidth:
                    s[argBase - 1] = Slots.MakeInt(g.ClipWidth); sp = argBase; break;
                case (int)HostOp.G_GetClipHeight:
                    s[argBase - 1] = Slots.MakeInt(g.ClipHeight); sp = argBase; break;
                case (int)HostOp.G_DrawImage:
                    g.DrawImage((MicroEmu.Lcdui.Image)Slots.Obj(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3])); sp = argBase - 1; break;
                case (int)HostOp.G_DrawRegion:
                    g.DrawRegion((MicroEmu.Lcdui.Image)Slots.Obj(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3]), Slots.Int(s[argBase + 4]), Slots.Int(s[argBase + 5]), Slots.Int(s[argBase + 6]), Slots.Int(s[argBase + 7]), Slots.Int(s[argBase + 8])); sp = argBase - 1; break;
                case (int)HostOp.G_DrawRGB:
                    g.DrawRGB((int[])Slots.Obj(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3]), Slots.Int(s[argBase + 4]), Slots.Int(s[argBase + 5]), Slots.Int(s[argBase + 6]), Slots.Int(s[argBase + 7]) != 0); sp = argBase - 1; break;
                case (int)HostOp.G_DrawString:
                    g.DrawString((string)Slots.Obj(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3])); sp = argBase - 1; break;
                case (int)HostOp.G_DrawSubstring:
                    g.DrawSubstring((string)Slots.Obj(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3]), Slots.Int(s[argBase + 4]), Slots.Int(s[argBase + 5])); sp = argBase - 1; break;
                case (int)HostOp.G_DrawChar:
                    g.DrawChar((char)Slots.Int(s[argBase]), Slots.Int(s[argBase + 1]), Slots.Int(s[argBase + 2]), Slots.Int(s[argBase + 3])); sp = argBase - 1; break;
                case (int)HostOp.G_GetFont:
                    s[argBase - 1] = Slots.MakeObj(g.GetFont()); sp = argBase; break;
                case (int)HostOp.G_SetFont:
                    g.SetFont((MicroEmu.Lcdui.Font)Slots.Obj(s[argBase])); sp = argBase - 1; break;
                default:
                    mr.GfxOp = -1;
                    return false;
            }
            Javax._dbgGfxTicks += DateTime.UtcNow.Ticks - t0;
            Javax._dbgGfxCalls++;
            return true;
        }

        // Zero-boxing direct Slot[] call path for cached interpreted methods:
        // skips RentArgs, primitive boxing, NormalizeArgs, and MakeLocals unboxing.
        private static object CallDirect(Vm vm, JMethod target, object recv, Slot[] s, int argBase, string[] paramDescs)
        {
            int nArgs = paramDescs.Length;
            int minLocals = target.MaxLocals + 2;
            Slot[] childLocals = RentLocals(minLocals);
            int li = 0;
            if (recv != null) childLocals[li++] = Slots.MakeObj(recv);
            for (int i = 0; i < nArgs; i++)
            {
                Slot val = s[argBase + i];
                string pd = paramDescs[i];
                if (li < childLocals.Length) childLocals[li++] = val;
                if (pd.Length == 1 && (pd[0] == 'J' || pd[0] == 'D'))
                    li++;
            }
            return Run(vm, target, childLocals);
        }

        private static short S16(byte[] c, int i) { return unchecked((short)U2(c, i)); }
        private static int U2(byte[] c, int i) { return ((c[i] & 0xff) << 8) | (c[i + 1] & 0xff); }
        private static int S32(byte[] c, int i)
        {
            return (c[i] << 24) | ((c[i + 1] & 0xff) << 16) | ((c[i + 2] & 0xff) << 8) | (c[i + 3] & 0xff);
        }

        private static bool CmpI(int k, int a, int b)
        {
            switch (k)
            {
                case 0: return a == b;
                case 1: return a != b;
                case 2: return a < b;
                case 3: return a >= b;
                case 4: return a > b;
                default: return a <= b;
            }
        }

        private static object NewPrimArray(int atype, int n)
        {
            if (n < 0) throw new JavaThrow(new JThrowable("java/lang/NegativeArraySizeException", n.ToString()));
            switch (atype)
            {
                case 4: case 8: return new byte[n];
                case 5: return new char[n];
                case 6: return new float[n];
                case 7: return new double[n];
                case 9: return new short[n];
                case 10: return new int[n];
                case 11: return new long[n];
                default: throw new InvalidOperationException("bad newarray type " + atype);
            }
        }

        private static object MultiArray(string desc, int[] sizes, int level)
        {
            string elem = desc.Substring(1);
            int n = sizes[level];
            if (n < 0) throw new JavaThrow(new JThrowable("java/lang/NegativeArraySizeException", n.ToString()));
            if (level == sizes.Length - 1)
            {
                switch (elem[0])
                {
                    case 'Z': case 'B': return new byte[n];
                    case 'C': return new char[n];
                    case 'S': return new short[n];
                    case 'I': return new int[n];
                    case 'J': return new long[n];
                    case 'F': return new float[n];
                    case 'D': return new double[n];
                    default: return new object[n];
                }
            }
            var arr = new object[n];
            for (int i = 0; i < n; i++) arr[i] = MultiArray(elem, sizes, level + 1);
            return arr;
        }

        // ---------- resolved constant-pool references (cached per method) ----------

        private static FieldRef GetFieldRef(JMethod m, object[] cp, int idx)
        {
            var r = Volatile.Read(ref m.CpRefs[idx]) as FieldRef;
            if (r == null)
            {
                var ref2 = (int[])cp[idx];
                var nat = (int[])cp[ref2[1]];
                r = new FieldRef { Owner = ClassParser.ClassName(cp, ref2[0]), Name = (string)cp[nat[0]], Desc = (string)cp[nat[1]] };
                var prev = Interlocked.CompareExchange(ref m.CpRefs[idx], r, null) as FieldRef;
                if (prev != null) r = prev;
            }
            return r;
        }

        private static MemberRef GetMemberRef(JMethod m, object[] cp, int idx)
        {
            var r = Volatile.Read(ref m.CpRefs[idx]) as MemberRef;
            if (r == null)
            {
                var ref2 = (int[])cp[idx];
                var nat = (int[])cp[ref2[1]];
                string desc = (string)cp[nat[1]];
                r = new MemberRef
                {
                    Owner = ClassParser.ClassName(cp, ref2[0]),
                    Name = (string)cp[nat[0]],
                    Desc = desc,
                    Params = ClassParser.ParamDescs(desc),
                    ReturnsVoid = desc.EndsWith(")V", StringComparison.Ordinal)
                };
                var prev = Interlocked.CompareExchange(ref m.CpRefs[idx], r, null) as MemberRef;
                if (prev != null) r = prev;
            }
            return r;
        }

        private static ClassRef GetClassRef(JMethod m, object[] cp, int idx)
        {
            var r = Volatile.Read(ref m.CpRefs[idx]) as ClassRef;
            if (r == null)
            {
                r = new ClassRef { Name = ClassParser.ClassName(cp, idx) };
                var prev = Interlocked.CompareExchange(ref m.CpRefs[idx], r, null) as ClassRef;
                if (prev != null) r = prev;
            }
            return r;
        }

        private static int InvokeDynamic(Vm vm, JMethod m, Slot[] s, int sp, int idx)
        {
            object[] cp = m.Owner.Cp;
            int[] tags = m.Owner.Tags;
            var indy = (int[])cp[idx];
            int bsmIdx = indy[0];
            var nat = (int[])cp[indy[1]];
            string callName = (string)cp[nat[0]];
            string callDesc = (string)cp[nat[1]];
            string[] paramDescs = ClassParser.ParamDescs(callDesc);
            var args = new object[paramDescs.Length];
            for (int i = paramDescs.Length - 1; i >= 0; i--) args[i] = Slots.Obj(s[--sp]);

            int[][] bsms = m.Owner.BootstrapMethods;
            if (bsms == null || bsmIdx < 0 || bsmIdx >= bsms.Length)
                throw new InvalidOperationException("missing BootstrapMethods for invokedynamic");
            int[] bsm = bsms[bsmIdx];
            var bsmMh = (int[])cp[bsm[0]];
            var bsmMr = (int[])cp[bsmMh[1]];
            var bsmNat = (int[])cp[bsmMr[1]];
            string bsmOwner = ClassParser.ClassName(cp, bsmMr[0]);
            string bsmName = (string)cp[bsmNat[0]];

            if (bsmOwner == "java/lang/invoke/StringConcatFactory")
            {
                if (bsmName == "makeConcat")
                {
                    var sb = new System.Text.StringBuilder();
                    for (int i = 0; i < args.Length; i++) sb.Append(Libraries.Str(args[i]));
                    s[sp++] = Slots.MakeObj(sb.ToString());
                    return sp;
                }
                if (bsmName == "makeConcatWithConstants")
                {
                    string recipe = (string)cp[(int)cp[bsm[1]]];
                    var sb = new System.Text.StringBuilder();
                    int argI = 0, constI = 2;
                    for (int i = 0; i < recipe.Length; i++)
                    {
                        char ch = recipe[i];
                        if (ch == '\u0001') sb.Append(Libraries.Str(args[argI++]));
                        else if (ch == '\u0002') sb.Append(Libraries.Str(ClassParser.Constant(cp, tags, bsm[constI++])));
                        else sb.Append(ch);
                    }
                    s[sp++] = Slots.MakeObj(sb.ToString());
                    return sp;
                }
            }

            if (bsmOwner == "java/lang/invoke/LambdaMetafactory")
            {
                var implMh = (int[])cp[bsm[2]];
                int refKind = implMh[0];
                var implMr = (int[])cp[implMh[1]];
                var implNat = (int[])cp[implMr[1]];
                string ret = callDesc.Substring(callDesc.IndexOf(')') + 1);
                string ifaceName = (ret.StartsWith("L", StringComparison.Ordinal) && ret.EndsWith(";", StringComparison.Ordinal))
                    ? ret.Substring(1, ret.Length - 2) : "java/lang/Object";
                string samDesc = (string)cp[(int)cp[bsm[1]]];
                s[sp++] = Slots.MakeObj(new JLambda
                {
                    InterfaceName = ifaceName,
                    SamName = callName,
                    SamDesc = samDesc,
                    RefKind = refKind,
                    TargetOwner = ClassParser.ClassName(cp, implMr[0]),
                    TargetName = (string)cp[implNat[0]],
                    TargetDesc = (string)cp[implNat[1]],
                    Captured = args
                });
                return sp;
            }

            throw new NotSupportedException("invokedynamic bootstrap not supported: " + bsmOwner + "." + bsmName);
        }

        // ---------- JIT runtime helpers (shared caches with interpreter) ----------

        internal static void ThrowIfStopped(Vm vm)
        {
            if (vm.Stopped) throw new VmStoppedException();
        }

        public static Exception WrapJitException(Exception t, JMethod m)
        {
            object ex = ExceptionValue(t);
            if (ex == null) return t;
            var jt = t as JavaThrow ?? new JavaThrow(ex);
            jt.AddFrame(m.Owner.Name + "." + m.Name + m.Desc + " (jit)");
            return jt;
        }

        public static object GetStaticFromJit(Vm vm, FieldRef fr)
        {
            if (!fr.StaticResolved)
            {
                JClass sdecl;
                string skey;
                bool sisTyped, sfullyInit;
                int sslotIdx;
                if (vm.ResolveStaticField(fr.Owner, fr.Name, fr.Desc, out sdecl, out skey, out sisTyped, out sslotIdx, out sfullyInit) && sfullyInit)
                {
                    fr.StaticDecl = sdecl;
                    fr.StaticKey = skey;
                    fr.StaticIsTyped = sisTyped;
                    fr.StaticSlotIndex = sslotIdx;
                    fr.StaticResolved = true;
                }
            }
            if (fr.StaticResolved)
            {
                int sidx = fr.StaticSlotIndex;
                if (sidx >= 0) return Volatile.Read(ref fr.StaticDecl.StaticSlots[sidx]);
                object sv;
                if (fr.StaticIsTyped) fr.StaticDecl.TypedStatics.TryGetValue(fr.StaticKey, out sv);
                else fr.StaticDecl.Statics.TryGetValue(fr.StaticKey, out sv);
                return sv;
            }
            return vm.GetStatic(fr.Owner, fr.Name, fr.Desc);
        }

        public static void PutStaticFromJit(Vm vm, FieldRef fr, object sv)
        {
            if (!fr.StaticResolved)
            {
                JClass sdecl;
                string skey;
                bool sisTyped, sfullyInit;
                int sslotIdx;
                if (vm.ResolveStaticField(fr.Owner, fr.Name, fr.Desc, out sdecl, out skey, out sisTyped, out sslotIdx, out sfullyInit) && sfullyInit)
                {
                    fr.StaticDecl = sdecl;
                    fr.StaticKey = skey;
                    fr.StaticIsTyped = sisTyped;
                    fr.StaticSlotIndex = sslotIdx;
                    fr.StaticResolved = true;
                }
            }
            if (fr.StaticResolved)
            {
                int sidx = fr.StaticSlotIndex;
                if (sidx >= 0) Volatile.Write(ref fr.StaticDecl.StaticSlots[sidx], sv);
                else
                {
                    if (fr.StaticIsTyped) fr.StaticDecl.TypedStatics[fr.StaticKey] = sv;
                    fr.StaticDecl.Statics[fr.Name] = sv;
                }
                return;
            }
            vm.PutStatic(fr.Owner, fr.Name, fr.Desc, sv);
        }

        public static object GetFieldFromJit(Vm vm, FieldRef fr, object recvObj)
        {
            if (!fr.DeclResolved)
            {
                fr.DeclOwner = vm.ResolveFieldOwner(fr.Owner, fr.Name, fr.Desc);
                fr.ScopedKey = fr.DeclOwner != null ? Vm.ScopedFieldKey(fr.DeclOwner, fr.Name, fr.Desc) : null;
                fr.FallbackKey = Vm.FieldKey(fr.Name, fr.Desc);
                fr.SlotIndex = vm.ResolveFieldSlot(fr.DeclOwner, fr.ScopedKey);
                fr.DeclResolved = true;
            }
            int sidx = fr.SlotIndex;
            if (sidx >= 0)
            {
                var jo = recvObj as JObject;
                if (jo != null && jo.FieldSlots != null && (uint)sidx < (uint)jo.FieldSlots.Length)
                    return Volatile.Read(ref jo.FieldSlots[sidx]);
            }
            return Vm.GetFieldFast(recvObj, fr.ScopedKey, fr.FallbackKey);
        }

        public static void PutFieldFromJit(Vm vm, FieldRef fr, object o, object v)
        {
            if (!fr.DeclResolved)
            {
                fr.DeclOwner = vm.ResolveFieldOwner(fr.Owner, fr.Name, fr.Desc);
                fr.ScopedKey = fr.DeclOwner != null ? Vm.ScopedFieldKey(fr.DeclOwner, fr.Name, fr.Desc) : null;
                fr.FallbackKey = Vm.FieldKey(fr.Name, fr.Desc);
                fr.SlotIndex = vm.ResolveFieldSlot(fr.DeclOwner, fr.ScopedKey);
                fr.DeclResolved = true;
            }
            int sidx = fr.SlotIndex;
            if (sidx >= 0)
            {
                var jo = o as JObject;
                if (jo != null && jo.FieldSlots != null && (uint)sidx < (uint)jo.FieldSlots.Length)
                {
                    Volatile.Write(ref jo.FieldSlots[sidx], v);
                    return;
                }
            }
            Vm.PutFieldFast(o, fr.ScopedKey, fr.FallbackKey, v);
        }

        public static object InvokeStaticFromJit(Vm vm, MemberRef mr, object[] args)
        {
            if (!mr.StaticChecked)
            {
                if (!(mr.Owner == "java/lang/Enum" && mr.Name == "valueOf"))
                {
                    var cls = vm.Classes.Get(mr.Owner);
                    if (cls != null)
                    {
                        vm.EnsureInit(cls);
                        mr.CachedStatic = vm.FindMethod(cls, mr.Name, mr.Desc);
                    }
                }
                mr.StaticChecked = true;
            }
            if (mr.CachedStatic != null)
                return vm.InvokeMethodFast(mr.CachedStatic, null, args);
            return vm.InvokeStaticInternal(mr.Owner, mr.Name, mr.Desc, args);
        }

        public static object InvokeVirtualFromJit(Vm vm, int op, MemberRef mr, object recv, object[] args)
        {
            if (op == 183)
            {
                if (!mr.SpecialChecked && recv is JObject)
                {
                    var cls = vm.Classes.Get(mr.Owner);
                    if (cls != null) mr.CachedSpecial = vm.FindMethod(cls, mr.Name, mr.Desc);
                    mr.SpecialChecked = true;
                }
                if (mr.CachedSpecial != null && recv is JObject)
                    return vm.InvokeMethodFast(mr.CachedSpecial, recv, args);
                return vm.InvokeVirtualInternal(op, recv, mr.Owner, mr.Name, mr.Desc, args);
            }
            var jo = recv as JObject;
            JMethod cached = null;
            if (jo != null)
            {
                int pcount = Volatile.Read(ref mr.PolyCount);
                for (int k = 0; k < pcount; k++)
                {
                    if (ReferenceEquals(Volatile.Read(ref mr.PolyCls[k]), jo.Cls))
                    {
                        cached = Volatile.Read(ref mr.PolyMethod[k]);
                        break;
                    }
                }
            }
            if (cached != null) return vm.InvokeMethodFast(cached, jo, args);
            object res = vm.InvokeVirtualInternal(op, recv, mr.Owner, mr.Name, mr.Desc, args);
            if (jo != null && mr.Name != "getClass" && !Monitors.IsMonitorCall(mr.Name, mr.Desc))
            {
                var resolved = vm.FindMethod(jo.Cls, mr.Name, mr.Desc);
                if (resolved != null)
                {
                    lock (mr)
                    {
                        bool exists = false;
                        for (int k = 0; k < mr.PolyCount; k++)
                        {
                            if (ReferenceEquals(mr.PolyCls[k], jo.Cls)) { exists = true; break; }
                        }
                        if (!exists)
                        {
                            int slot;
                            if (mr.PolyCount < 4)
                            {
                                slot = mr.PolyCount;
                                Volatile.Write(ref mr.PolyMethod[slot], resolved);
                                Volatile.Write(ref mr.PolyCls[slot], jo.Cls);
                                Volatile.Write(ref mr.PolyCount, slot + 1);
                            }
                            else
                            {
                                slot = mr.PolyNext;
                                mr.PolyNext = (slot + 1) & 3;
                                Volatile.Write(ref mr.PolyCls[slot], null);
                                Volatile.Write(ref mr.PolyMethod[slot], resolved);
                                Volatile.Write(ref mr.PolyCls[slot], jo.Cls);
                            }
                        }
                    }
                }
            }
            return res;
        }

        public static object CheckCastFromJit(Vm vm, object o, string cn)
        {
            if (o != null && !vm.IsInstance(o, cn))
            {
                Libraries.LogLine("[Cast] checkcast " + cn + " failed: actual=" + HostBridge.RuntimeClassName(o));
                throw new InvalidCastException(cn);
            }
            return o;
        }

        public static int InstanceOfFromJit(Vm vm, object o, string cn)
        {
            return (o != null && vm.IsInstance(o, cn)) ? 1 : 0;
        }

        public static object NewPrimArrayFromJit(int atype, int n)
        {
            return NewPrimArray(atype, n);
        }

        public static object NewObjectArrayFromJit(int n)
        {
            if (n < 0) throw new JavaThrow(new JThrowable("java/lang/NegativeArraySizeException", n.ToString()));
            return new object[n];
        }

        internal static int CompareLongFromJit(long x, long y)
        {
            return x < y ? -1 : (x == y ? 0 : 1);
        }

        public static int CompareFloatFromJit(float x, float y, int nanResult)
        {
            if (float.IsNaN(x) || float.IsNaN(y)) return nanResult;
            return x < y ? -1 : (x == y ? 0 : 1);
        }

        public static int CompareDoubleFromJit(double x, double y, int nanResult)
        {
            if (double.IsNaN(x) || double.IsNaN(y)) return nanResult;
            return x < y ? -1 : (x == y ? 0 : 1);
        }
    }

    public sealed class JLambda
    {
        public string InterfaceName;
        public string SamName;
        public string SamDesc;
        public int RefKind;
        public string TargetOwner;
        public string TargetName;
        public string TargetDesc;
        public object[] Captured;

        public object Invoke(Vm vm, object[] callArgs)
        {
            int capLen = Captured != null ? Captured.Length : 0;
            int callLen = callArgs != null ? callArgs.Length : 0;
            var all = new object[capLen + callLen];
            if (capLen > 0) Array.Copy(Captured, 0, all, 0, capLen);
            if (callLen > 0) Array.Copy(callArgs, 0, all, capLen, callLen);

            if (RefKind == 6)
                return vm.InvokeStaticInternal(TargetOwner, TargetName, TargetDesc, all);
            if (RefKind == 8)
                return vm.NewInstance(TargetOwner, TargetDesc, all);
            object recv = all[0];
            var rest = new object[all.Length - 1];
            Array.Copy(all, 1, rest, 0, rest.Length);
            int op = RefKind == 7 ? 183 : (RefKind == 9 ? 185 : 182);
            return vm.InvokeVirtualInternal(op, recv, TargetOwner, TargetName, TargetDesc, rest);
        }
    }
}
