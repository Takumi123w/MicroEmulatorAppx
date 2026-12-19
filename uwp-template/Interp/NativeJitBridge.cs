// Optional native C++ ARM32 bridge (JitBridge.dll) for UWP W10M.
// Provides:
//   - UWP RWX executable memory probing/allocation modeled on J2ME-for-WP
//     (CreateFileMappingFromApp + MapViewOfFileFromApp -> VirtualProtectFromApp)
//   - Native ARM Thumb-2 self-test (jit_test_thumb2_exec)
//   - Native C++ ARM32 pure-int RegisterIR executor (zero CLR bounds checks)
// Falls back cleanly to managed RegisterIR / ExpressionTree when JitBridge.dll
// is absent (desktop Linux/macOS tests, or builds without the C++ ARM toolset).
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace MicroEmu.Interp
{
    public static class NativeJitBridge
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        internal struct NativeIrInsn
        {
            public byte Op;
            public byte Flags;
            public short D;
            public short A;
            public short B;
            public int Imm;
            public int Imm2;
        }

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int jit_probe_exec_memory();

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int jit_test_thumb2_exec();

        [DllImport("JitBridge.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int jit_exec_int_ir(
            NativeIrInsn[] code,
            int count,
            int[] ir,
            int irLen,
            out int outRet,
            ref int stepBudget);

        // -1 = unknown, 0 = unavailable, 1 = loaded
        private static int _loadState = -1;
        private static int _execMode = -1;
        private static int _thumb2TestResult = int.MinValue;

        public static bool IsAvailable
        {
            get
            {
                int st = Volatile.Read(ref _loadState);
                if (st >= 0) return st == 1;
                bool ok = false;
                try
                {
                    int mode = jit_probe_exec_memory();
                    Volatile.Write(ref _execMode, mode);
                    ok = true;
                }
                catch (DllNotFoundException) { ok = false; }
                catch (EntryPointNotFoundException) { ok = false; }
                catch (BadImageFormatException) { ok = false; }
                catch (Exception) { ok = false; }
                Volatile.Write(ref _loadState, ok ? 1 : 0);
                return ok;
            }
        }

        // 0 = RW only (no exec), 1 = CreateFileMappingFromApp RWX, 2 = VirtualProtectFromApp RWX, -1 = bridge missing
        public static int ExecMemoryMode
        {
            get
            {
                if (!IsAvailable) return -1;
                return Volatile.Read(ref _execMode);
            }
        }

        // Runs the 2-instruction ARM Thumb-2 dynamic codegen test once (expects 42).
        public static int Thumb2SelfTestResult
        {
            get
            {
                if (!IsAvailable) return -100;
                int cached = Volatile.Read(ref _thumb2TestResult);
                if (cached != int.MinValue) return cached;
                int r;
                try { r = jit_test_thumb2_exec(); }
                catch (Exception) { r = -101; }
                Volatile.Write(ref _thumb2TestResult, r);
                return r;
            }
        }

        internal static bool TryRunPureInt(NativeIrInsn[] code, int[] ir, out int ret, ref int stepBudget)
        {
            ret = 0;
            if (!IsAvailable) return false;
            try
            {
                return jit_exec_int_ir(code, code.Length, ir, ir.Length, out ret, ref stepBudget) == 1;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
