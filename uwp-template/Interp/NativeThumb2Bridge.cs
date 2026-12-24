// Managed bridge to native ARM Thumb-2 JitBridge.dll (UWP Windows 10 Mobile).
// Zero unsafe code, C# 7.3 compatible. Uses GCHandle pinning and a thread-local
// RuntimeFrame stack so recursive/nested calls from Thumb-2 code work safely.
// Falls back cleanly to managed RegisterIR when JitBridge.dll is unavailable
// or when the OS refuses executable memory.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace MicroEmu.Interp
{
    public static class NativeThumb2Bridge
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        internal struct NativeThumb2Context
        {
            public IntPtr Ir;
            public IntPtr Lr;
            public IntPtr Fr;
            public IntPtr Dr;
            public IntPtr Stopped;
            public IntPtr LongConsts;
            public IntPtr FloatConsts;
            public IntPtr DoubleConsts;
            public int RetLo;
            public int RetHi;
            public int RetKind;
            public int ExceptionFlag;
            public int StopTick;
            public IntPtr VmHandle;
            public IntPtr Helpers;
            public int Reserved;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void FnCtxIntInt(IntPtr ctx, int a, int b);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void FnCtxIntIntInt(IntPtr ctx, int a, int b, int c);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int FnCtxIntRet(IntPtr ctx, int a);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int FnCtxIntIntRet(IntPtr ctx, int a, int b);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int FnCtxIntIntIntRet(IntPtr ctx, int a, int b, int c);

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int jb_probe_exec_memory();

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr jb_upload_code(byte[] bytes, UIntPtr size);

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr jb_get_helpers();

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern void jb_set_managed_callbacks(
            FnCtxIntInt fnAload,
            FnCtxIntInt fnAstore,
            FnCtxIntRet fnArrayLen,
            FnCtxIntIntInt fnNewArray,
            FnCtxIntInt fnANewArray,
            FnCtxIntIntInt fnCheckCast,
            FnCtxIntIntRet fnInstanceOf,
            FnCtxIntIntInt fnGetStatic,
            FnCtxIntIntInt fnPutStatic,
            FnCtxIntIntInt fnGetField,
            FnCtxIntIntInt fnPutField,
            FnCtxIntInt fnInvoke,
            FnCtxIntIntIntRet fnObjCmp,
            FnCtxIntInt fnObjMov,
            FnCtxIntInt fnConstO);

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int jb_call_thumb2(IntPtr entry, ref NativeThumb2Context ctx);

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int jb_selftest_thumb2();

        private sealed class RuntimeFrame
        {
            public Vm Vm;
            public Jit.RegMethod Rm;
            public int[] Ir;
            public long[] Lr;
            public float[] Fr;
            public double[] Dr;
            public object[] Or;
            public Exception PendingEx;
        }

        private static readonly object _initLock = new object();
        private static int _state = -1; // -1 unknown, 0 unavailable, 1 ready
        private static int _execMode = -1;
        private static IntPtr _helpersPtr;
        private static string _status = "not checked yet";

        // Cumulative counters for the on-screen JIT overlay.
        private static long _nativeCalls;
        private static long _callbackCalls;
        public static long NativeCallCount { get { return Interlocked.Read(ref _nativeCalls); } }
        public static long CallbackCount { get { return Interlocked.Read(ref _callbackCalls); } }

        // Human-readable result of the last availability check (for the on-screen JIT overlay).
        public static string Status
        {
            get { return _status; }
        }

        // Keep callback delegates rooted forever so GC cannot collect them.
        private static FnCtxIntInt _cbAload;
        private static FnCtxIntInt _cbAstore;
        private static FnCtxIntRet _cbArrayLen;
        private static FnCtxIntIntInt _cbNewArray;
        private static FnCtxIntInt _cbANewArray;
        private static FnCtxIntIntInt _cbCheckCast;
        private static FnCtxIntIntRet _cbInstanceOf;
        private static FnCtxIntIntInt _cbGetStatic;
        private static FnCtxIntIntInt _cbPutStatic;
        private static FnCtxIntIntInt _cbGetField;
        private static FnCtxIntIntInt _cbPutField;
        private static FnCtxIntInt _cbInvoke;
        private static FnCtxIntIntIntRet _cbObjCmp;
        private static FnCtxIntInt _cbObjMov;
        private static FnCtxIntInt _cbConstO;

        // Native callbacks always run synchronously on the thread that entered native code,
        // so the active frame is per-thread. Nested entries save/restore it. No lock per callback.
        [ThreadStatic] private static RuntimeFrame _tlsFrame;
        [ThreadStatic] private static Stack<RuntimeFrame> _framePool;

        // Constant pools belong to the compiled RegMethod and never change, so pin them once
        // per method instead of allocating/freeing three GCHandles on every native call.
        private sealed class PinnedConsts
        {
            public readonly GCHandle Lc, Fc, Dc;
            public PinnedConsts(Jit.RegMethod rm)
            {
                if (rm.LongConsts != null) Lc = GCHandle.Alloc(rm.LongConsts, GCHandleType.Pinned);
                if (rm.FloatConsts != null) Fc = GCHandle.Alloc(rm.FloatConsts, GCHandleType.Pinned);
                if (rm.DoubleConsts != null) Dc = GCHandle.Alloc(rm.DoubleConsts, GCHandleType.Pinned);
            }
        }
        private static readonly ConditionalWeakTable<Jit.RegMethod, PinnedConsts> _pinnedConsts =
            new ConditionalWeakTable<Jit.RegMethod, PinnedConsts>();

        public static int ExecMemoryMode
        {
            get
            {
                if (!IsAvailable) return -1;
                return Volatile.Read(ref _execMode);
            }
        }

        public static bool IsAvailable
        {
            get
            {
                int st = Volatile.Read(ref _state);
                if (st >= 0) return st == 1;
                lock (_initLock)
                {
                    st = _state;
                    if (st >= 0) return st == 1;
                    bool ok = false;
                    int selftest = int.MinValue;
                    try
                    {
                        int mode = jb_probe_exec_memory();
                        Volatile.Write(ref _execMode, mode);
                        if (mode > 0)
                        {
                            selftest = jb_selftest_thumb2();
                        }
                        if (mode > 0 && selftest == 42)
                        {
                            RegisterCallbacks();
                            _helpersPtr = jb_get_helpers();
                            ok = _helpersPtr != IntPtr.Zero;
                        }
                        _status = "probe=" + mode + " selftest=" + (selftest == int.MinValue ? "skipped" : selftest.ToString())
                                + " helpers=" + (ok ? "ok" : "null");
                    }
                    catch (Exception ex)
                    {
                        ok = false;
                        _status = "exception=" + ex.GetType().Name + ": " + ex.Message;
                    }
                    Volatile.Write(ref _state, ok ? 1 : 0);
                    return ok;
                }
            }
        }

        private static void RegisterCallbacks()
        {
            _cbAload = CbAload;
            _cbAstore = CbAstore;
            _cbArrayLen = CbArrayLen;
            _cbNewArray = CbNewArray;
            _cbANewArray = CbANewArray;
            _cbCheckCast = CbCheckCast;
            _cbInstanceOf = CbInstanceOf;
            _cbGetStatic = CbGetStatic;
            _cbPutStatic = CbPutStatic;
            _cbGetField = CbGetField;
            _cbPutField = CbPutField;
            _cbInvoke = CbInvoke;
            _cbObjCmp = CbObjCmp;
            _cbObjMov = CbObjMov;
            _cbConstO = CbConstO;
            jb_set_managed_callbacks(
                _cbAload, _cbAstore, _cbArrayLen, _cbNewArray, _cbANewArray,
                _cbCheckCast, _cbInstanceOf, _cbGetStatic, _cbPutStatic,
                _cbGetField, _cbPutField, _cbInvoke, _cbObjCmp, _cbObjMov, _cbConstO);
        }

        public static IntPtr Upload(byte[] code)
        {
            if (!IsAvailable || code == null || code.Length == 0) return IntPtr.Zero;
            return jb_upload_code(code, (UIntPtr)code.Length);
        }

        private static RuntimeFrame GetFrame(IntPtr ctxPtr)
        {
            Interlocked.Increment(ref _callbackCalls);
            return _tlsFrame;
        }

        private static void SetEx(IntPtr ctxPtr, RuntimeFrame f, Exception ex)
        {
            f.PendingEx = ex;
            Marshal.WriteInt32(ctxPtr, Thumb2Abi.OffException, Thumb2Abi.ExThrown);
        }

        private static void CbAload(IntPtr ctxPtr, int packed, int idx)
        {
            var f = GetFrame(ctxPtr);
            int kind = (packed >> 24) & 0xF;
            int objReg = (packed >> 12) & 0xFFF;
            int dst = packed & 0xFFF;
            try
            {
                switch (kind)
                {
                    case Thumb2Abi.ArrInt: f.Ir[dst] = ((int[])f.Or[objReg])[idx]; break;
                    case Thumb2Abi.ArrLong: f.Lr[dst] = ((long[])f.Or[objReg])[idx]; break;
                    case Thumb2Abi.ArrFloat: f.Fr[dst] = ((float[])f.Or[objReg])[idx]; break;
                    case Thumb2Abi.ArrDouble: f.Dr[dst] = ((double[])f.Or[objReg])[idx]; break;
                    case Thumb2Abi.ArrObj: f.Or[dst] = ((object[])f.Or[objReg])[idx]; break;
                    case Thumb2Abi.ArrByte: f.Ir[dst] = (sbyte)((byte[])f.Or[objReg])[idx]; break;
                    case Thumb2Abi.ArrChar: f.Ir[dst] = ((char[])f.Or[objReg])[idx]; break;
                    case Thumb2Abi.ArrShort: f.Ir[dst] = ((short[])f.Or[objReg])[idx]; break;
                }
            }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static void CbAstore(IntPtr ctxPtr, int packed, int idx)
        {
            var f = GetFrame(ctxPtr);
            int kind = (packed >> 24) & 0xF;
            int objReg = (packed >> 12) & 0xFFF;
            int val = packed & 0xFFF;
            try
            {
                switch (kind)
                {
                    case Thumb2Abi.ArrInt: ((int[])f.Or[objReg])[idx] = f.Ir[val]; break;
                    case Thumb2Abi.ArrLong: ((long[])f.Or[objReg])[idx] = f.Lr[val]; break;
                    case Thumb2Abi.ArrFloat: ((float[])f.Or[objReg])[idx] = f.Fr[val]; break;
                    case Thumb2Abi.ArrDouble: ((double[])f.Or[objReg])[idx] = f.Dr[val]; break;
                    case Thumb2Abi.ArrObj: ((object[])f.Or[objReg])[idx] = f.Or[val]; break;
                    case Thumb2Abi.ArrByte: ((byte[])f.Or[objReg])[idx] = unchecked((byte)f.Ir[val]); break;
                    case Thumb2Abi.ArrChar: ((char[])f.Or[objReg])[idx] = unchecked((char)f.Ir[val]); break;
                    case Thumb2Abi.ArrShort: ((short[])f.Or[objReg])[idx] = unchecked((short)f.Ir[val]); break;
                }
            }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static int CbArrayLen(IntPtr ctxPtr, int objReg)
        {
            var f = GetFrame(ctxPtr);
            try { return ((Array)f.Or[objReg]).Length; }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); return 0; }
        }

        private static void CbNewArray(IntPtr ctxPtr, int dstObj, int atype, int count)
        {
            var f = GetFrame(ctxPtr);
            try { f.Or[dstObj] = Exec.NewPrimArrayFromJit(atype, count); }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static void CbANewArray(IntPtr ctxPtr, int dstObj, int count)
        {
            var f = GetFrame(ctxPtr);
            try { f.Or[dstObj] = Exec.NewObjectArrayFromJit(count); }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static void CbCheckCast(IntPtr ctxPtr, int dstObj, int srcObj, int insnIdx)
        {
            var f = GetFrame(ctxPtr);
            try { f.Or[dstObj] = Exec.CheckCastFromJit(f.Vm, f.Or[srcObj], (string)f.Rm.Code[insnIdx].Obj); }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static int CbInstanceOf(IntPtr ctxPtr, int srcObj, int insnIdx)
        {
            var f = GetFrame(ctxPtr);
            try { return Exec.InstanceOfFromJit(f.Vm, f.Or[srcObj], (string)f.Rm.Code[insnIdx].Obj); }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); return 0; }
        }

        private static void CbGetStatic(IntPtr ctxPtr, int dstReg, int insnIdx, int typeKind)
        {
            var f = GetFrame(ctxPtr);
            try
            {
                object v = Exec.GetStaticFromJit(f.Vm, (Exec.FieldRef)f.Rm.Code[insnIdx].Obj);
                StoreTyped(f, dstReg, typeKind, v);
            }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static void CbPutStatic(IntPtr ctxPtr, int srcReg, int insnIdx, int typeKind)
        {
            var f = GetFrame(ctxPtr);
            try
            {
                Exec.PutStaticFromJit(f.Vm, (Exec.FieldRef)f.Rm.Code[insnIdx].Obj, LoadTyped(f, srcReg, typeKind));
            }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static void CbGetField(IntPtr ctxPtr, int dstReg, int objReg, int packed)
        {
            var f = GetFrame(ctxPtr);
            try
            {
                int insnIdx = packed >> 4;
                int typeKind = packed & 0xF;
                object v = Exec.GetFieldFromJit(f.Vm, (Exec.FieldRef)f.Rm.Code[insnIdx].Obj, f.Or[objReg]);
                StoreTyped(f, dstReg, typeKind, v);
            }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static void CbPutField(IntPtr ctxPtr, int srcReg, int objReg, int packed)
        {
            var f = GetFrame(ctxPtr);
            try
            {
                int insnIdx = packed >> 4;
                int typeKind = packed & 0xF;
                Exec.PutFieldFromJit(f.Vm, (Exec.FieldRef)f.Rm.Code[insnIdx].Obj, f.Or[objReg], LoadTyped(f, srcReg, typeKind));
            }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static void CbInvoke(IntPtr ctxPtr, int insnIdx, int dstReg)
        {
            var f = GetFrame(ctxPtr);
            try
            {
                var info = (Jit.RegInvokeInfo)f.Rm.Code[insnIdx].Obj;
                int nArgs = info.ArgRegs.Length;
                object[] args = nArgs == 0 ? Exec.EmptyArgs : Exec.RentArgs(nArgs);
                try
                {
                    for (int a = 0; a < nArgs; a++)
                        args[a] = LoadTyped(f, info.ArgRegs[a], (int)info.ArgTypes[a]);
                    object res = info.ByteOp == 184
                        ? Exec.InvokeStaticFromJit(f.Vm, info.Mr, args)
                        : Exec.InvokeVirtualFromJit(f.Vm, info.ByteOp, info.Mr, f.Or[info.RecvReg], args);
                    if (dstReg >= 0)
                        StoreTyped(f, dstReg, (int)info.RetType, res);
                }
                finally
                {
                    if (nArgs > 0) Exec.ReturnArgs(args);
                }
            }
            catch (Exception ex) { SetEx(ctxPtr, f, ex); }
        }

        private static int CbObjCmp(IntPtr ctxPtr, int opKind, int regA, int regB)
        {
            var f = GetFrame(ctxPtr);
            switch (opKind)
            {
                case 0: return ReferenceEquals(f.Or[regA], f.Or[regB]) ? 1 : 0;
                case 1: return !ReferenceEquals(f.Or[regA], f.Or[regB]) ? 1 : 0;
                case 2: return f.Or[regA] == null ? 1 : 0;
                default: return f.Or[regA] != null ? 1 : 0;
            }
        }

        private static void CbObjMov(IntPtr ctxPtr, int dstObj, int srcObj)
        {
            var f = GetFrame(ctxPtr);
            f.Or[dstObj] = f.Or[srcObj];
        }

        private static void CbConstO(IntPtr ctxPtr, int dstObj, int insnIdx)
        {
            var f = GetFrame(ctxPtr);
            f.Or[dstObj] = f.Rm.Code[insnIdx].Obj;
        }

        private static void StoreTyped(RuntimeFrame f, int reg, int typeKind, object v)
        {
            switch ((Jit.JType)typeKind)
            {
                case Jit.JType.Int: f.Ir[reg] = Vm.AsInt(v); break;
                case Jit.JType.Long: f.Lr[reg] = Vm.AsLong(v); break;
                case Jit.JType.Float: f.Fr[reg] = Vm.AsFloat(v); break;
                case Jit.JType.Double: f.Dr[reg] = Vm.AsDouble(v); break;
                default: f.Or[reg] = v; break;
            }
        }

        private static object LoadTyped(RuntimeFrame f, int reg, int typeKind)
        {
            switch ((Jit.JType)typeKind)
            {
                case Jit.JType.Int: return Vm.Box(f.Ir[reg]);
                case Jit.JType.Long: return f.Lr[reg];
                case Jit.JType.Float: return f.Fr[reg];
                case Jit.JType.Double: return f.Dr[reg];
                default: return f.Or[reg];
            }
        }

        internal static object Execute(IntPtr entry, Jit.RegMethod rm, Vm vm, Slot[] slots)
        {
            Interlocked.Increment(ref _nativeCalls);
            int[] ir = rm.IntCount != 0 ? Jit.RentI(rm.IntCount) : null;
            long[] lr = rm.LongCount != 0 ? Jit.RentL(rm.LongCount) : null;
            float[] fr = rm.FloatCount != 0 ? Jit.RentF(rm.FloatCount) : null;
            double[] dr = rm.DoubleCount != 0 ? Jit.RentD(rm.DoubleCount) : null;
            object[] or = rm.ObjCount != 0 ? Jit.RentO(rm.ObjCount) : null;

            var pool = _framePool ?? (_framePool = new Stack<RuntimeFrame>(16));
            var frame = pool.Count > 0 ? pool.Pop() : new RuntimeFrame();
            frame.Vm = vm; frame.Rm = rm; frame.Ir = ir; frame.Lr = lr;
            frame.Fr = fr; frame.Dr = dr; frame.Or = or; frame.PendingEx = null;
            RuntimeFrame prevFrame = _tlsFrame;
            _tlsFrame = frame;

            GCHandle hIr = default(GCHandle), hLr = default(GCHandle), hFr = default(GCHandle),
                     hDr = default(GCHandle);
            var pins = _pinnedConsts.GetValue(rm, key => new PinnedConsts(key));
            try
            {
                var pLoc = rm.ParamLocalIdx;
                var pReg = rm.ParamRegIdx;
                var pTyp = rm.ParamTypes;
                for (int i = 0; i < pLoc.Length; i++)
                {
                    int li = pLoc[i], ri = pReg[i];
                    switch (pTyp[i])
                    {
                        case Jit.JType.Int: ir[ri] = Slots.Int(slots[li]); break;
                        case Jit.JType.Long: lr[ri] = Slots.Long(slots[li]); break;
                        case Jit.JType.Float: fr[ri] = Slots.Float(slots[li]); break;
                        case Jit.JType.Double: dr[ri] = Slots.Double(slots[li]); break;
                        default: or[ri] = Slots.Obj(slots[li]); break;
                    }
                }
                // vm.StopFlagBuf is pinned live so cross-thread Vm.StopCurrent() interrupts running ARM Thumb-2 loops immediately.

                var ctx = new NativeThumb2Context
                {
                    Ir = ir != null ? (hIr = GCHandle.Alloc(ir, GCHandleType.Pinned)).AddrOfPinnedObject() : IntPtr.Zero,
                    Lr = lr != null ? (hLr = GCHandle.Alloc(lr, GCHandleType.Pinned)).AddrOfPinnedObject() : IntPtr.Zero,
                    Fr = fr != null ? (hFr = GCHandle.Alloc(fr, GCHandleType.Pinned)).AddrOfPinnedObject() : IntPtr.Zero,
                    Dr = dr != null ? (hDr = GCHandle.Alloc(dr, GCHandleType.Pinned)).AddrOfPinnedObject() : IntPtr.Zero,
                    Stopped = vm.StopFlagPtr,
                    LongConsts = pins.Lc.IsAllocated ? pins.Lc.AddrOfPinnedObject() : IntPtr.Zero,
                    FloatConsts = pins.Fc.IsAllocated ? pins.Fc.AddrOfPinnedObject() : IntPtr.Zero,
                    DoubleConsts = pins.Dc.IsAllocated ? pins.Dc.AddrOfPinnedObject() : IntPtr.Zero,
                    VmHandle = IntPtr.Zero,
                    Helpers = _helpersPtr
                };

                int rc = jb_call_thumb2(entry, ref ctx);
                if (rc == 1 || ctx.ExceptionFlag == Thumb2Abi.ExStopped)
                    throw new VmStoppedException();
                if (rc == 2 || ctx.ExceptionFlag == Thumb2Abi.ExThrown)
                {
                    if (frame.PendingEx != null)
                        throw Exec.WrapJitException(frame.PendingEx, rm.Method);
                    throw Exec.WrapJitException(new JavaThrow(new JThrowable("java/lang/ArithmeticException", "/ by zero")), rm.Method);
                }
                switch (ctx.RetKind)
                {
                    case Thumb2Abi.RetInt: return Vm.Box(ctx.RetLo);
                    case Thumb2Abi.RetLong:
                    {
                        long lv = ((long)(uint)ctx.RetHi << 32) | (uint)ctx.RetLo;
                        return lv;
                    }
                    case Thumb2Abi.RetFloat: return BitConverter.ToSingle(BitConverter.GetBytes(ctx.RetLo), 0);
                    case Thumb2Abi.RetDouble:
                    {
                        long bits = ((long)(uint)ctx.RetHi << 32) | (uint)ctx.RetLo;
                        return BitConverter.Int64BitsToDouble(bits);
                    }
                    case Thumb2Abi.RetObj: return or[ctx.RetLo];
                    default: return null;
                }
            }
            catch (Exception ex)
            {
                if (ex is VmStoppedException || ex is JavaThrow) throw;
                throw Exec.WrapJitException(ex, rm.Method);
            }
            finally
            {
                if (hIr.IsAllocated) hIr.Free();
                if (hLr.IsAllocated) hLr.Free();
                if (hFr.IsAllocated) hFr.Free();
                if (hDr.IsAllocated) hDr.Free();
                frame.Vm = null; frame.Rm = null; frame.Ir = null; frame.Lr = null;
                frame.Fr = null; frame.Dr = null; frame.Or = null; frame.PendingEx = null;
                if (pool.Count < 32) pool.Push(frame);
                _tlsFrame = prevFrame;
                if (ir != null) Jit.ReturnI(ir);
                if (lr != null) Jit.ReturnL(lr);
                if (fr != null) Jit.ReturnF(fr);
                if (dr != null) Jit.ReturnD(dr);
                if (or != null) Jit.ReturnO(or, rm.ObjCount);
            }
        }
    }
}
