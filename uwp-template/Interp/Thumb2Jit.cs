// Full ARM Thumb-2 JIT code generator for MicroEmu.Interp.
// Compiles Jit.cs typed RegInsn[] IR into pure ARM Thumb-2 machine code
// (zero ThumbEE, matching J2ME-for-WP ENABLE_ARM_V7=false).
//
// Calling convention (AAPCS32, Thumb state entry | 1):
//   int32_t entry(Thumb2Context* ctx)
//   Returns: 0 = normal completion (result in ctx->ret_*),
//            1 = VM stopped (VmStoppedException),
//            2 = exception raised by helper (ctx->exception_flag != 0).
using System;
using System.Collections.Generic;

namespace MicroEmu.Interp
{
    public enum Thumb2HelperId : int
    {
        Idiv = 0,       // int32_t(int32_t a, int32_t b, ctx*)
        Irem = 1,       // int32_t(int32_t a, int32_t b, ctx*)
        Lmul = 2,       // void(ctx*, int dstL, int aL, int bL)
        Ldiv = 3,       // void(ctx*, int dstL, int aL, int bL) [may throw]
        Lrem = 4,       // void(ctx*, int dstL, int aL, int bL) [may throw]
        Lshl = 5,       // void(ctx*, int dstL, int aL, int shift)
        Lshr = 6,       // void(ctx*, int dstL, int aL, int shift)
        Lushr = 7,      // void(ctx*, int dstL, int aL, int shift)
        Lcmp = 8,       // int32_t(ctx*, int aL, int bL)
        Fadd = 9,       // void(ctx*, int dstF, int aF, int bF)
        Fsub = 10,      // void(ctx*, int dstF, int aF, int bF)
        Fmul = 11,      // void(ctx*, int dstF, int aF, int bF)
        Fdiv = 12,      // void(ctx*, int dstF, int aF, int bF)
        Frem = 13,      // void(ctx*, int dstF, int aF, int bF)
        Dadd = 14,      // void(ctx*, int dstD, int aD, int bD)
        Dsub = 15,      // void(ctx*, int dstD, int aD, int bD)
        Dmul = 16,      // void(ctx*, int dstD, int aD, int bD)
        Ddiv = 17,      // void(ctx*, int dstD, int aD, int bD)
        Drem = 18,      // void(ctx*, int dstD, int aD, int bD)
        I2f = 19,       // void(ctx*, int dstF, int valI)
        I2d = 20,       // void(ctx*, int dstD, int valI)
        L2f = 21,       // void(ctx*, int dstF, int srcL)
        L2d = 22,       // void(ctx*, int dstD, int srcL)
        F2i = 23,       // int32_t(ctx*, int srcF)
        F2l = 24,       // void(ctx*, int dstL, int srcF)
        F2d = 25,       // void(ctx*, int dstD, int srcF)
        D2i = 26,       // int32_t(ctx*, int srcD)
        D2l = 27,       // void(ctx*, int dstL, int srcD)
        D2f = 28,       // void(ctx*, int dstF, int srcD)
        Fcmpl = 29,     // int32_t(ctx*, int aF, int bF)
        Fcmpg = 30,     // int32_t(ctx*, int aF, int bF)
        Dcmpl = 31,     // int32_t(ctx*, int aD, int bD)
        Dcmpg = 32,     // int32_t(ctx*, int aD, int bD)
        Aload = 33,     // void(ctx*, int packed(kind<<24 | obj<<12 | dst), int idx) [may throw]
        Astore = 34,    // void(ctx*, int packed(kind<<24 | obj<<12 | val), int idx) [may throw]
        ArrayLen = 35,  // int32_t(ctx*, int objReg) [may throw]
        NewArray = 36,  // void(ctx*, int dstObj, int atype, int count) [may throw]
        ANewArray = 37, // void(ctx*, int dstObj, int count) [may throw]
        CheckCast = 38, // void(ctx*, int dstObj, int srcObj, int insnIdx) [may throw]
        InstanceOf = 39,// int32_t(ctx*, int srcObj, int insnIdx) [may throw]
        GetStatic = 40, // void(ctx*, int dstReg, int insnIdx, int typeKind) [may throw]
        PutStatic = 41, // void(ctx*, int srcReg, int insnIdx, int typeKind) [may throw]
        GetField = 42,  // void(ctx*, int dstReg, int objReg, int packed(insnIdx<<4 | typeKind)) [may throw]
        PutField = 43,  // void(ctx*, int srcReg, int objReg, int packed(insnIdx<<4 | typeKind)) [may throw]
        Invoke = 44,    // void(ctx*, int insnIdx, int dstReg) [may throw]
        ObjCmp = 45,    // int32_t(ctx*, int opKind(0=eq,1=ne,2=null,3=nonnull), int regA, int regB)
        ObjMov = 46,    // void(ctx*, int dstObj, int srcObj)
        ConstO = 47,    // void(ctx*, int dstObj, int insnIdx)
        Count = 48
    }

    public static class Thumb2Abi
    {
        // Offsets inside 32-bit ARM Thumb2Context struct (64 bytes total).
        public const int OffIr = 0x00;
        public const int OffLr = 0x04;
        public const int OffFr = 0x08;
        public const int OffDr = 0x0C;
        public const int OffStopped = 0x10;
        public const int OffLongConsts = 0x14;
        public const int OffFloatConsts = 0x18;
        public const int OffDoubleConsts = 0x1C;
        public const int OffRetLo = 0x20;
        public const int OffRetHi = 0x24;
        public const int OffRetKind = 0x28;
        public const int OffException = 0x2C;
        public const int OffStopTick = 0x30;
        public const int OffVmHandle = 0x34;
        public const int OffHelpers = 0x38;
        public const int OffReserved = 0x3C;
        public const int ContextSize = 0x40;

        public const int RetVoid = 0;
        public const int RetInt = 1;
        public const int RetLong = 2;
        public const int RetFloat = 3;
        public const int RetDouble = 4;
        public const int RetObj = 5;

        public const int ExNone = 0;
        public const int ExStopped = 1;
        public const int ExThrown = 2;

        // Array element kind IDs for Aload/Astore helpers.
        public const int ArrInt = 0;
        public const int ArrLong = 1;
        public const int ArrFloat = 2;
        public const int ArrDouble = 3;
        public const int ArrObj = 4;
        public const int ArrByte = 5;
        public const int ArrChar = 6;
        public const int ArrShort = 7;

        public static int PackArrOp(int kind, int objReg, int valOrDstReg)
        {
            return ((kind & 0xF) << 24) | ((objReg & 0xFFF) << 12) | (valOrDstReg & 0xFFF);
        }

        public static int PackFieldOp(int insnIdx, int typeKind)
        {
            return (insnIdx << 4) | (typeKind & 0xF);
        }
    }

    public sealed class Thumb2CompiledMethod
    {
        public byte[] Code;
        public Jit.RegMethod Ir;
        public int[] PinnedIntRegs; // index = armReg - 4 (r4..r9), value = ir index or -1
        public bool IsPureNative;   // true if zero helper calls (pure int/long/branch/switch)
        public int HelperCallCount;
    }

    public static class Thumb2Jit
    {
        private const ArmReg R_CTX = ArmReg.R11;
        private const ArmReg R_IR = ArmReg.R10;
        private const int MaxPinnedRegs = 6; // r4..r9

        private static readonly ArmReg[] PinnedArmRegs =
        {
            ArmReg.R4, ArmReg.R5, ArmReg.R6, ArmReg.R7, ArmReg.R8, ArmReg.R9
        };

        private static ArmCond CmpKindToCond(int kind)
        {
            switch (kind)
            {
                case 0: return ArmCond.EQ;
                case 1: return ArmCond.NE;
                case 2: return ArmCond.LT;
                case 3: return ArmCond.GE;
                case 4: return ArmCond.GT;
                default: return ArmCond.LE;
            }
        }

        // Assign hottest int registers (weighted by loop nesting/use count) to r4..r9.
        private static int[] AllocateIntRegs(Jit.RegMethod rm, out ArmReg[] irToArm)
        {
            int n = rm.IntCount;
            irToArm = new ArmReg[Math.Max(1, n)];
            for (int i = 0; i < irToArm.Length; i++) irToArm[i] = ArmReg.PC; // sentinel = spilled

            int[] pinned = new int[MaxPinnedRegs];
            for (int i = 0; i < MaxPinnedRegs; i++) pinned[i] = -1;
            if (n == 0) return pinned;

            var code = rm.Code;
            var score = new int[n];
            // Detect basic loop ranges via backward branches.
            var loopDepth = new int[code.Length];
            for (int i = 0; i < code.Length; i++)
            {
                byte op = code[i].Op;
                if (op == Jit.R_GOTO || op == Jit.R_IINC_GOTO
                    || (op >= Jit.R_IFZ_BASE && op <= Jit.R_IFNONNULL)
                    || (op >= Jit.R_IINC_IF_BASE && op <= Jit.R_IINC_IF_REG_BASE + 5))
                {
                    int t = code[i].Imm;
                    if (t >= 0 && t <= i)
                    {
                        for (int j = t; j <= i; j++) loopDepth[j]++;
                    }
                }
            }

            for (int i = 0; i < code.Length; i++)
            {
                int w = 1 + (loopDepth[i] * 8);
                var insn = code[i];
                switch (insn.Op)
                {
                    case Jit.R_MOV_I:
                    case Jit.R_I2B: case Jit.R_I2C: case Jit.R_I2S:
                    case Jit.R_INEG:
                    case Jit.R_IADDC: case Jit.R_ISUBC: case Jit.R_IMULC:
                    case Jit.R_IANDC: case Jit.R_ISHLC: case Jit.R_ISHRC: case Jit.R_IUSHRC:
                    case Jit.R_L2I: case Jit.R_F2I: case Jit.R_D2I:
                        Bump(score, insn.D, w); Bump(score, insn.A, w); break;
                    case Jit.R_CONST_I:
                    case Jit.R_IINC:
                    case Jit.R_IINC_GOTO:
                        Bump(score, insn.D, w); break;
                    case Jit.R_IADD: case Jit.R_ISUB: case Jit.R_IMUL:
                    case Jit.R_IDIV: case Jit.R_IREM:
                    case Jit.R_IAND: case Jit.R_IOR: case Jit.R_IXOR:
                    case Jit.R_ISHL: case Jit.R_ISHR: case Jit.R_IUSHR:
                        Bump(score, insn.D, w); Bump(score, insn.A, w); Bump(score, insn.B, w); break;
                    case Jit.R_IFICMP_BASE: case Jit.R_IFICMP_BASE + 1: case Jit.R_IFICMP_BASE + 2:
                    case Jit.R_IFICMP_BASE + 3: case Jit.R_IFICMP_BASE + 4: case Jit.R_IFICMP_BASE + 5:
                        Bump(score, insn.A, w); Bump(score, insn.B, w); break;
                    case Jit.R_IFZ_BASE: case Jit.R_IFZ_BASE + 1: case Jit.R_IFZ_BASE + 2:
                    case Jit.R_IFZ_BASE + 3: case Jit.R_IFZ_BASE + 4: case Jit.R_IFZ_BASE + 5:
                    case Jit.R_IFICMPC_BASE: case Jit.R_IFICMPC_BASE + 1: case Jit.R_IFICMPC_BASE + 2:
                    case Jit.R_IFICMPC_BASE + 3: case Jit.R_IFICMPC_BASE + 4: case Jit.R_IFICMPC_BASE + 5:
                    case Jit.R_RET_I:
                    case Jit.R_TABLESWITCH:
                    case Jit.R_LOOKUPSWITCH:
                        Bump(score, insn.A, w); break;
                    case Jit.R_IINC_IF_BASE: case Jit.R_IINC_IF_BASE + 1: case Jit.R_IINC_IF_BASE + 2:
                    case Jit.R_IINC_IF_BASE + 3: case Jit.R_IINC_IF_BASE + 4: case Jit.R_IINC_IF_BASE + 5:
                        Bump(score, insn.D, w); break;
                    case Jit.R_IINC_IF_REG_BASE: case Jit.R_IINC_IF_REG_BASE + 1: case Jit.R_IINC_IF_REG_BASE + 2:
                    case Jit.R_IINC_IF_REG_BASE + 3: case Jit.R_IINC_IF_REG_BASE + 4: case Jit.R_IINC_IF_REG_BASE + 5:
                        Bump(score, insn.D, w); Bump(score, insn.A, w); break;
                    case Jit.R_I2L:
                        Bump(score, insn.A, w); break;
                    case Jit.R_LCMP: case Jit.R_FCMPL: case Jit.R_FCMPG: case Jit.R_DCMPL: case Jit.R_DCMPG:
                    case Jit.R_ARRAYLEN: case Jit.R_INSTANCEOF:
                        Bump(score, insn.D, w); break;
                    case Jit.R_IALOAD: case Jit.R_BALOAD: case Jit.R_CALOAD: case Jit.R_SALOAD:
                        Bump(score, insn.D, w); Bump(score, insn.B, w); break;
                    case Jit.R_LALOAD: case Jit.R_FALOAD: case Jit.R_DALOAD: case Jit.R_AALOAD:
                        Bump(score, insn.B, w); break;
                    case Jit.R_IASTORE: case Jit.R_BASTORE: case Jit.R_CASTORE: case Jit.R_SASTORE:
                        Bump(score, insn.B, w); Bump(score, insn.D, w); break;
                    case Jit.R_LASTORE: case Jit.R_FASTORE: case Jit.R_DASTORE: case Jit.R_AASTORE:
                        Bump(score, insn.B, w); break;
                    case Jit.R_NEWARRAY: case Jit.R_ANEWARRAY:
                        Bump(score, insn.A, w); break;
                }
            }

            // Pick top MaxPinnedRegs registers by score.
            var picked = new bool[n];
            int slots = Math.Min(n, MaxPinnedRegs);
            for (int s = 0; s < slots; s++)
            {
                int bestIdx = -1, bestScore = -1;
                for (int i = 0; i < n; i++)
                {
                    if (!picked[i] && score[i] > bestScore)
                    {
                        bestScore = score[i];
                        bestIdx = i;
                    }
                }
                if (bestIdx < 0) break;
                picked[bestIdx] = true;
                pinned[s] = bestIdx;
                irToArm[bestIdx] = PinnedArmRegs[s];
            }
            return pinned;
        }

        private static void Bump(int[] score, int reg, int w)
        {
            if (reg >= 0 && reg < score.Length) score[reg] += w;
        }

        public static Thumb2CompiledMethod Compile(Jit.RegMethod rm)
        {
            if (rm == null || rm.Code == null || rm.Code.Length == 0) return null;

            var code = rm.Code;
            var a = new Thumb2Assembler(Math.Max(256, code.Length * 16));
            ArmReg[] irToArm;
            int[] pinned = AllocateIntRegs(rm, out irToArm);

            var labels = new Thumb2Label[code.Length];
            for (int i = 0; i < code.Length; i++) labels[i] = a.CreateLabel();
            var lblExit = a.CreateLabel();
            var lblStop = a.CreateLabel();
            var lblException = a.CreateLabel();

            int helperCalls = 0;

            // --- Helper lambdas ---
            Action<int, ArmReg> loadInt = (reg, dst) =>
            {
                ArmReg pr = irToArm[reg];
                if (pr != ArmReg.PC) a.Mov(dst, pr);
                else a.Ldr(dst, R_IR, reg * 4);
            };
            Func<int, ArmReg, ArmReg> getInt = (reg, fallback) =>
            {
                ArmReg pr = irToArm[reg];
                if (pr != ArmReg.PC) return pr;
                a.Ldr(fallback, R_IR, reg * 4);
                return fallback;
            };
            Action<int, ArmReg> storeInt = (reg, src) =>
            {
                ArmReg pr = irToArm[reg];
                if (pr != ArmReg.PC) a.Mov(pr, src);
                else a.Str(src, R_IR, reg * 4);
            };
            Func<int, ArmReg, ArmReg> dstInt = (reg, fallback) =>
            {
                ArmReg pr = irToArm[reg];
                return pr != ArmReg.PC ? pr : fallback;
            };
            Action<int, ArmReg> finishInt = (reg, used) =>
            {
                if (irToArm[reg] == ArmReg.PC) a.Str(used, R_IR, reg * 4);
            };
            Action<int> flushOneInt = (reg) =>
            {
                if (reg >= 0 && reg < irToArm.Length && irToArm[reg] != ArmReg.PC)
                    a.Str(irToArm[reg], R_IR, reg * 4);
            };
            Action<int> reloadOneInt = (reg) =>
            {
                if (reg >= 0 && reg < irToArm.Length && irToArm[reg] != ArmReg.PC)
                    a.Ldr(irToArm[reg], R_IR, reg * 4);
            };
            Action flushAllInt = () =>
            {
                for (int k = 0; k < MaxPinnedRegs; k++)
                    if (pinned[k] >= 0) a.Str(PinnedArmRegs[k], R_IR, pinned[k] * 4);
            };
            Action<int, ArmReg, ArmReg> loadLong = (reg, lo, hi) =>
            {
                a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffLr);
                a.Ldrd(lo, hi, ArmReg.R12, reg * 8);
            };
            Action<int, ArmReg, ArmReg> storeLong = (reg, lo, hi) =>
            {
                a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffLr);
                a.Strd(lo, hi, ArmReg.R12, reg * 8);
            };
            Action<Thumb2HelperId, bool> callHelper = (id, canThrow) =>
            {
                helperCalls++;
                a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffHelpers);
                a.Ldr(ArmReg.R12, ArmReg.R12, (int)id * 4);
                a.Blx(ArmReg.R12);
                if (canThrow)
                {
                    a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffException);
                    a.CmpImm(ArmReg.R12, 0);
                    a.B(ArmCond.NE, lblException);
                }
            };
            Action emitStopPoll = () =>
            {
                var skip = a.CreateLabel();
                a.Ldr(ArmReg.R12, ArmReg.SP, 0);
                a.AddImm(ArmReg.R12, ArmReg.R12, 1);
                a.Str(ArmReg.R12, ArmReg.SP, 0);
                // Bottom 10 bits == 0 iff (tick & 1023) == 0 (zero scratch clobber!).
                a.LslImm(ArmReg.R12, ArmReg.R12, 22);
                a.CmpImm(ArmReg.R12, 0);
                a.B(ArmCond.NE, skip);
                a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffStopped);
                a.Ldr(ArmReg.R12, ArmReg.R12, 0);
                a.CmpImm(ArmReg.R12, 0);
                a.B(ArmCond.NE, lblStop);
                a.Bind(skip);
            };

            // --- Prologue (AAPCS32 8-byte aligned stack) ---
            ushort saveMask = (ushort)(
                Thumb2Assembler.RegBit(ArmReg.R4) | Thumb2Assembler.RegBit(ArmReg.R5) |
                Thumb2Assembler.RegBit(ArmReg.R6) | Thumb2Assembler.RegBit(ArmReg.R7) |
                Thumb2Assembler.RegBit(ArmReg.R8) | Thumb2Assembler.RegBit(ArmReg.R9) |
                Thumb2Assembler.RegBit(ArmReg.R10) | Thumb2Assembler.RegBit(ArmReg.R11) |
                Thumb2Assembler.RegBit(ArmReg.LR));
            a.Push(saveMask);           // 36 bytes
            a.SubImm(ArmReg.SP, ArmReg.SP, 12); // +12 = 48 bytes (8-byte aligned)
            a.MovW(ArmReg.R12, 0);
            a.Str(ArmReg.R12, ArmReg.SP, 0);    // stopTick = 0
            a.Mov(R_CTX, ArmReg.R0);            // r11 = ctx
            a.Ldr(R_IR, R_CTX, Thumb2Abi.OffIr);// r10 = ctx->ir

            // Load initial pinned int regs (parameters are already populated in ir[]).
            for (int k = 0; k < MaxPinnedRegs; k++)
            {
                if (pinned[k] >= 0)
                    a.Ldr(PinnedArmRegs[k], R_IR, pinned[k] * 4);
            }

            // --- Emit instruction stream ---
            for (int i = 0; i < code.Length; i++)
            {
                a.Bind(labels[i]);
                a.MaybeFlushLiterals();
                var insn = code[i];

                switch (insn.Op)
                {
                    case Jit.R_NOP:
                        break;

                    case Jit.R_CHKSTOP:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffStopped);
                        a.Ldr(ArmReg.R12, ArmReg.R12, 0);
                        a.CmpImm(ArmReg.R12, 0);
                        a.B(ArmCond.NE, lblStop);
                        break;

                    case Jit.R_MOV_I:
                    {
                        ArmReg sr = getInt(insn.A, ArmReg.R0);
                        storeInt(insn.D, sr);
                        break;
                    }
                    case Jit.R_MOV_L:
                        loadLong(insn.A, ArmReg.R0, ArmReg.R1);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    case Jit.R_MOV_F:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffFr);
                        a.Ldr(ArmReg.R0, ArmReg.R12, insn.A * 4);
                        a.Str(ArmReg.R0, ArmReg.R12, insn.D * 4);
                        break;
                    case Jit.R_MOV_D:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffDr);
                        a.Ldrd(ArmReg.R0, ArmReg.R1, ArmReg.R12, insn.A * 8);
                        a.Strd(ArmReg.R0, ArmReg.R1, ArmReg.R12, insn.D * 8);
                        break;
                    case Jit.R_MOV_O:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, insn.A);
                        callHelper(Thumb2HelperId.ObjMov, false);
                        break;

                    case Jit.R_CONST_I:
                    {
                        ArmReg dr = dstInt(insn.D, ArmReg.R0);
                        a.MovImm32(dr, insn.Imm);
                        finishInt(insn.D, dr);
                        break;
                    }
                    case Jit.R_CONST_L:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffLongConsts);
                        a.Ldrd(ArmReg.R0, ArmReg.R1, ArmReg.R12, insn.Imm * 8);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    case Jit.R_CONST_F:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffFloatConsts);
                        a.Ldr(ArmReg.R0, ArmReg.R12, insn.Imm * 4);
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffFr);
                        a.Str(ArmReg.R0, ArmReg.R12, insn.D * 4);
                        break;
                    case Jit.R_CONST_D:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffDoubleConsts);
                        a.Ldrd(ArmReg.R0, ArmReg.R1, ArmReg.R12, insn.Imm * 8);
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffDr);
                        a.Strd(ArmReg.R0, ArmReg.R1, ArmReg.R12, insn.D * 8);
                        break;
                    case Jit.R_CONST_O:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, i);
                        callHelper(Thumb2HelperId.ConstO, false);
                        break;

                    // ---- Int ALU ----
                    case Jit.R_IADD:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Add(rd, ra, rb);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_ISUB:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Sub(rd, ra, rb);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IMUL:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Mul(rd, ra, rb);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IDIV:
                        loadInt(insn.A, ArmReg.R0);
                        loadInt(insn.B, ArmReg.R1);
                        a.Mov(ArmReg.R2, R_CTX);
                        callHelper(Thumb2HelperId.Idiv, true);
                        storeInt(insn.D, ArmReg.R0);
                        break;
                    case Jit.R_IREM:
                        loadInt(insn.A, ArmReg.R0);
                        loadInt(insn.B, ArmReg.R1);
                        a.Mov(ArmReg.R2, R_CTX);
                        callHelper(Thumb2HelperId.Irem, true);
                        storeInt(insn.D, ArmReg.R0);
                        break;
                    case Jit.R_IAND:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.And(rd, ra, rb);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IOR:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Orr(rd, ra, rb);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IXOR:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Eor(rd, ra, rb);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_ISHL:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        a.AndImm(ArmReg.R2, rb, 31);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Lsl(rd, ra, ArmReg.R2);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_ISHR:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        a.AndImm(ArmReg.R2, rb, 31);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Asr(rd, ra, ArmReg.R2);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IUSHR:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        a.AndImm(ArmReg.R2, rb, 31);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Lsr(rd, ra, ArmReg.R2);
                        finishInt(insn.D, rd);
                        break;
                    }

                    // ---- Int ALU with immediate ----
                    case Jit.R_IADDC:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.AddImm(rd, ra, insn.Imm, ArmReg.R1);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_ISUBC:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.SubImm(rd, ra, insn.Imm, ArmReg.R1);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IMULC:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.MovImm32(ArmReg.R1, insn.Imm);
                        a.Mul(rd, ra, ArmReg.R1);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IANDC:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.AndImm(rd, ra, insn.Imm, ArmReg.R1);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_ISHLC:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.LslImm(rd, ra, insn.Imm & 31);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_ISHRC:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.AsrImm(rd, ra, insn.Imm & 31);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IUSHRC:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.LsrImm(rd, ra, insn.Imm & 31);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IINC:
                    {
                        ArmReg rd = getInt(insn.D, ArmReg.R0);
                        a.AddImm(rd, rd, insn.Imm, ArmReg.R1);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_IINC_GOTO:
                    {
                        ArmReg rd = getInt(insn.D, ArmReg.R0);
                        a.AddImm(rd, rd, insn.A, ArmReg.R1);
                        finishInt(insn.D, rd);
                        if (insn.Imm <= i) emitStopPoll();
                        a.B(labels[insn.Imm]);
                        break;
                    }

                    // ---- Long ALU (inline 64-bit for add/sub/and/or/xor/neg!) ----
                    case Jit.R_LADD:
                        loadLong(insn.A, ArmReg.R0, ArmReg.R1);
                        loadLong(insn.B, ArmReg.R2, ArmReg.R3);
                        a.Add(ArmReg.R0, ArmReg.R0, ArmReg.R2, true);
                        a.Adc(ArmReg.R1, ArmReg.R1, ArmReg.R3);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    case Jit.R_LSUB:
                        loadLong(insn.A, ArmReg.R0, ArmReg.R1);
                        loadLong(insn.B, ArmReg.R2, ArmReg.R3);
                        a.Sub(ArmReg.R0, ArmReg.R0, ArmReg.R2, true);
                        a.Sbc(ArmReg.R1, ArmReg.R1, ArmReg.R3);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    case Jit.R_LAND:
                        loadLong(insn.A, ArmReg.R0, ArmReg.R1);
                        loadLong(insn.B, ArmReg.R2, ArmReg.R3);
                        a.And(ArmReg.R0, ArmReg.R0, ArmReg.R2);
                        a.And(ArmReg.R1, ArmReg.R1, ArmReg.R3);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    case Jit.R_LOR:
                        loadLong(insn.A, ArmReg.R0, ArmReg.R1);
                        loadLong(insn.B, ArmReg.R2, ArmReg.R3);
                        a.Orr(ArmReg.R0, ArmReg.R0, ArmReg.R2);
                        a.Orr(ArmReg.R1, ArmReg.R1, ArmReg.R3);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    case Jit.R_LXOR:
                        loadLong(insn.A, ArmReg.R0, ArmReg.R1);
                        loadLong(insn.B, ArmReg.R2, ArmReg.R3);
                        a.Eor(ArmReg.R0, ArmReg.R0, ArmReg.R2);
                        a.Eor(ArmReg.R1, ArmReg.R1, ArmReg.R3);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    case Jit.R_LNEG:
                        loadLong(insn.A, ArmReg.R0, ArmReg.R1);
                        a.RsbImm(ArmReg.R0, ArmReg.R0, 0, true);
                        a.MovW(ArmReg.R2, 0);
                        a.Sbc(ArmReg.R1, ArmReg.R2, ArmReg.R1);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    case Jit.R_LMUL:
                        EmitLongBinHelper(a, insn, Thumb2HelperId.Lmul, callHelper, false);
                        break;
                    case Jit.R_LDIV:
                        EmitLongBinHelper(a, insn, Thumb2HelperId.Ldiv, callHelper, true);
                        break;
                    case Jit.R_LREM:
                        EmitLongBinHelper(a, insn, Thumb2HelperId.Lrem, callHelper, true);
                        break;
                    case Jit.R_LSHL:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, insn.A);
                        loadInt(insn.B, ArmReg.R3);
                        callHelper(Thumb2HelperId.Lshl, false);
                        break;
                    case Jit.R_LSHR:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, insn.A);
                        loadInt(insn.B, ArmReg.R3);
                        callHelper(Thumb2HelperId.Lshr, false);
                        break;
                    case Jit.R_LUSHR:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, insn.A);
                        loadInt(insn.B, ArmReg.R3);
                        callHelper(Thumb2HelperId.Lushr, false);
                        break;

                    // ---- Float / Double ALU (IEEE-754 exact via helper table; neg inline!) ----
                    case Jit.R_FADD: EmitLongBinHelper(a, insn, Thumb2HelperId.Fadd, callHelper, false); break;
                    case Jit.R_FSUB: EmitLongBinHelper(a, insn, Thumb2HelperId.Fsub, callHelper, false); break;
                    case Jit.R_FMUL: EmitLongBinHelper(a, insn, Thumb2HelperId.Fmul, callHelper, false); break;
                    case Jit.R_FDIV: EmitLongBinHelper(a, insn, Thumb2HelperId.Fdiv, callHelper, false); break;
                    case Jit.R_FREM: EmitLongBinHelper(a, insn, Thumb2HelperId.Frem, callHelper, false); break;
                    case Jit.R_DADD: EmitLongBinHelper(a, insn, Thumb2HelperId.Dadd, callHelper, false); break;
                    case Jit.R_DSUB: EmitLongBinHelper(a, insn, Thumb2HelperId.Dsub, callHelper, false); break;
                    case Jit.R_DMUL: EmitLongBinHelper(a, insn, Thumb2HelperId.Dmul, callHelper, false); break;
                    case Jit.R_DDIV: EmitLongBinHelper(a, insn, Thumb2HelperId.Ddiv, callHelper, false); break;
                    case Jit.R_DREM: EmitLongBinHelper(a, insn, Thumb2HelperId.Drem, callHelper, false); break;

                    case Jit.R_INEG:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Neg(rd, ra);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_FNEG:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffFr);
                        a.Ldr(ArmReg.R0, ArmReg.R12, insn.A * 4);
                        a.EorImm(ArmReg.R0, ArmReg.R0, unchecked((int)0x80000000), ArmReg.R1);
                        a.Str(ArmReg.R0, ArmReg.R12, insn.D * 4);
                        break;
                    case Jit.R_DNEG:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffDr);
                        a.Ldrd(ArmReg.R0, ArmReg.R1, ArmReg.R12, insn.A * 8);
                        a.EorImm(ArmReg.R1, ArmReg.R1, unchecked((int)0x80000000), ArmReg.R2);
                        a.Strd(ArmReg.R0, ArmReg.R1, ArmReg.R12, insn.D * 8);
                        break;

                    // ---- Conversions ----
                    case Jit.R_I2L:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        a.Mov(ArmReg.R0, ra);
                        a.AsrImm(ArmReg.R1, ra, 31);
                        storeLong(insn.D, ArmReg.R0, ArmReg.R1);
                        break;
                    }
                    case Jit.R_L2I:
                    {
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffLr);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Ldr(rd, ArmReg.R12, insn.A * 8); // little-endian low 32 bits
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_I2B:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Sxtb(rd, ra);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_I2C:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Uxth(rd, ra);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_I2S:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rd = dstInt(insn.D, ArmReg.R0);
                        a.Sxth(rd, ra);
                        finishInt(insn.D, rd);
                        break;
                    }
                    case Jit.R_I2F:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        loadInt(insn.A, ArmReg.R2);
                        callHelper(Thumb2HelperId.I2f, false);
                        break;
                    case Jit.R_I2D:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        loadInt(insn.A, ArmReg.R2);
                        callHelper(Thumb2HelperId.I2d, false);
                        break;
                    case Jit.R_L2F: EmitConvHelper(a, insn, Thumb2HelperId.L2f, callHelper); break;
                    case Jit.R_L2D: EmitConvHelper(a, insn, Thumb2HelperId.L2d, callHelper); break;
                    case Jit.R_F2I:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.A);
                        callHelper(Thumb2HelperId.F2i, false);
                        storeInt(insn.D, ArmReg.R0);
                        break;
                    case Jit.R_F2L: EmitConvHelper(a, insn, Thumb2HelperId.F2l, callHelper); break;
                    case Jit.R_F2D: EmitConvHelper(a, insn, Thumb2HelperId.F2d, callHelper); break;
                    case Jit.R_D2I:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.A);
                        callHelper(Thumb2HelperId.D2i, false);
                        storeInt(insn.D, ArmReg.R0);
                        break;
                    case Jit.R_D2L: EmitConvHelper(a, insn, Thumb2HelperId.D2l, callHelper); break;
                    case Jit.R_D2F: EmitConvHelper(a, insn, Thumb2HelperId.D2f, callHelper); break;

                    // ---- Comparisons ----
                    case Jit.R_LCMP: EmitCmpHelper(a, insn, Thumb2HelperId.Lcmp, callHelper, storeInt); break;
                    case Jit.R_FCMPL: EmitCmpHelper(a, insn, Thumb2HelperId.Fcmpl, callHelper, storeInt); break;
                    case Jit.R_FCMPG: EmitCmpHelper(a, insn, Thumb2HelperId.Fcmpg, callHelper, storeInt); break;
                    case Jit.R_DCMPL: EmitCmpHelper(a, insn, Thumb2HelperId.Dcmpl, callHelper, storeInt); break;
                    case Jit.R_DCMPG: EmitCmpHelper(a, insn, Thumb2HelperId.Dcmpg, callHelper, storeInt); break;

                    // ---- Arrays ----
                    case Jit.R_IALOAD:
                        EmitAload(a, insn, Thumb2Abi.ArrInt, loadInt, callHelper, reloadOneInt);
                        break;
                    case Jit.R_LALOAD:
                        EmitAload(a, insn, Thumb2Abi.ArrLong, loadInt, callHelper, null);
                        break;
                    case Jit.R_FALOAD:
                        EmitAload(a, insn, Thumb2Abi.ArrFloat, loadInt, callHelper, null);
                        break;
                    case Jit.R_DALOAD:
                        EmitAload(a, insn, Thumb2Abi.ArrDouble, loadInt, callHelper, null);
                        break;
                    case Jit.R_AALOAD:
                        EmitAload(a, insn, Thumb2Abi.ArrObj, loadInt, callHelper, null);
                        break;
                    case Jit.R_BALOAD:
                        EmitAload(a, insn, Thumb2Abi.ArrByte, loadInt, callHelper, reloadOneInt);
                        break;
                    case Jit.R_CALOAD:
                        EmitAload(a, insn, Thumb2Abi.ArrChar, loadInt, callHelper, reloadOneInt);
                        break;
                    case Jit.R_SALOAD:
                        EmitAload(a, insn, Thumb2Abi.ArrShort, loadInt, callHelper, reloadOneInt);
                        break;

                    case Jit.R_IASTORE:
                        EmitAstore(a, insn, Thumb2Abi.ArrInt, loadInt, callHelper, flushOneInt);
                        break;
                    case Jit.R_LASTORE:
                        EmitAstore(a, insn, Thumb2Abi.ArrLong, loadInt, callHelper, null);
                        break;
                    case Jit.R_FASTORE:
                        EmitAstore(a, insn, Thumb2Abi.ArrFloat, loadInt, callHelper, null);
                        break;
                    case Jit.R_DASTORE:
                        EmitAstore(a, insn, Thumb2Abi.ArrDouble, loadInt, callHelper, null);
                        break;
                    case Jit.R_AASTORE:
                        EmitAstore(a, insn, Thumb2Abi.ArrObj, loadInt, callHelper, null);
                        break;
                    case Jit.R_BASTORE:
                        EmitAstore(a, insn, Thumb2Abi.ArrByte, loadInt, callHelper, flushOneInt);
                        break;
                    case Jit.R_CASTORE:
                        EmitAstore(a, insn, Thumb2Abi.ArrChar, loadInt, callHelper, flushOneInt);
                        break;
                    case Jit.R_SASTORE:
                        EmitAstore(a, insn, Thumb2Abi.ArrShort, loadInt, callHelper, flushOneInt);
                        break;

                    case Jit.R_ARRAYLEN:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.A);
                        callHelper(Thumb2HelperId.ArrayLen, true);
                        storeInt(insn.D, ArmReg.R0);
                        break;
                    case Jit.R_NEWARRAY:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, insn.Imm);
                        loadInt(insn.A, ArmReg.R3);
                        callHelper(Thumb2HelperId.NewArray, true);
                        break;
                    case Jit.R_ANEWARRAY:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        loadInt(insn.A, ArmReg.R2);
                        callHelper(Thumb2HelperId.ANewArray, true);
                        break;
                    case Jit.R_CHECKCAST:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, insn.A);
                        a.MovImm32(ArmReg.R3, i);
                        callHelper(Thumb2HelperId.CheckCast, true);
                        break;
                    case Jit.R_INSTANCEOF:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.A);
                        a.MovImm32(ArmReg.R2, i);
                        callHelper(Thumb2HelperId.InstanceOf, true);
                        storeInt(insn.D, ArmReg.R0);
                        break;

                    // ---- Branches ----
                    case Jit.R_GOTO:
                        if (insn.Imm <= i) emitStopPoll();
                        a.B(labels[insn.Imm]);
                        break;

                    case Jit.R_IINC_IF_BASE:
                    case Jit.R_IINC_IF_BASE + 1:
                    case Jit.R_IINC_IF_BASE + 2:
                    case Jit.R_IINC_IF_BASE + 3:
                    case Jit.R_IINC_IF_BASE + 4:
                    case Jit.R_IINC_IF_BASE + 5:
                    {
                        ArmReg rd = getInt(insn.D, ArmReg.R0);
                        a.AddImm(rd, rd, insn.B, ArmReg.R1);
                        finishInt(insn.D, rd);
                        a.CmpImm(rd, insn.Imm2, ArmReg.R1);
                        ArmCond cond = CmpKindToCond(insn.Op - Jit.R_IINC_IF_BASE);
                        if (insn.Imm <= i)
                        {
                            var skip = a.CreateLabel();
                            a.B(InvertCond(cond), skip);
                            emitStopPoll();
                            a.B(labels[insn.Imm]);
                            a.Bind(skip);
                        }
                        else
                        {
                            a.B(cond, labels[insn.Imm]);
                        }
                        break;
                    }

                    case Jit.R_IINC_IF_REG_BASE:
                    case Jit.R_IINC_IF_REG_BASE + 1:
                    case Jit.R_IINC_IF_REG_BASE + 2:
                    case Jit.R_IINC_IF_REG_BASE + 3:
                    case Jit.R_IINC_IF_REG_BASE + 4:
                    case Jit.R_IINC_IF_REG_BASE + 5:
                    {
                        ArmReg rd = getInt(insn.D, ArmReg.R0);
                        a.AddImm(rd, rd, insn.B, ArmReg.R1);
                        finishInt(insn.D, rd);
                        ArmReg ra = getInt(insn.A, ArmReg.R1);
                        a.Cmp(rd, ra);
                        ArmCond cond = CmpKindToCond(insn.Op - Jit.R_IINC_IF_REG_BASE);
                        if (insn.Imm <= i)
                        {
                            var skip = a.CreateLabel();
                            a.B(InvertCond(cond), skip);
                            emitStopPoll();
                            a.B(labels[insn.Imm]);
                            a.Bind(skip);
                        }
                        else
                        {
                            a.B(cond, labels[insn.Imm]);
                        }
                        break;
                    }

                    case Jit.R_IFZ_BASE:
                    case Jit.R_IFZ_BASE + 1:
                    case Jit.R_IFZ_BASE + 2:
                    case Jit.R_IFZ_BASE + 3:
                    case Jit.R_IFZ_BASE + 4:
                    case Jit.R_IFZ_BASE + 5:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        a.CmpImm(ra, 0);
                        a.B(CmpKindToCond(insn.Op - Jit.R_IFZ_BASE), labels[insn.Imm]);
                        break;
                    }

                    case Jit.R_IFICMP_BASE:
                    case Jit.R_IFICMP_BASE + 1:
                    case Jit.R_IFICMP_BASE + 2:
                    case Jit.R_IFICMP_BASE + 3:
                    case Jit.R_IFICMP_BASE + 4:
                    case Jit.R_IFICMP_BASE + 5:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        ArmReg rb = getInt(insn.B, ArmReg.R1);
                        a.Cmp(ra, rb);
                        a.B(CmpKindToCond(insn.Op - Jit.R_IFICMP_BASE), labels[insn.Imm]);
                        break;
                    }

                    case Jit.R_IFICMPC_BASE:
                    case Jit.R_IFICMPC_BASE + 1:
                    case Jit.R_IFICMPC_BASE + 2:
                    case Jit.R_IFICMPC_BASE + 3:
                    case Jit.R_IFICMPC_BASE + 4:
                    case Jit.R_IFICMPC_BASE + 5:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        a.CmpImm(ra, insn.Imm2, ArmReg.R1);
                        a.B(CmpKindToCond(insn.Op - Jit.R_IFICMPC_BASE), labels[insn.Imm]);
                        break;
                    }

                    case Jit.R_IFACMPEQ:
                        EmitObjBranch(a, 0, insn.A, insn.B, labels[insn.Imm], callHelper);
                        break;
                    case Jit.R_IFACMPNE:
                        EmitObjBranch(a, 1, insn.A, insn.B, labels[insn.Imm], callHelper);
                        break;
                    case Jit.R_IFNULL:
                        EmitObjBranch(a, 2, insn.A, 0, labels[insn.Imm], callHelper);
                        break;
                    case Jit.R_IFNONNULL:
                        EmitObjBranch(a, 3, insn.A, 0, labels[insn.Imm], callHelper);
                        break;

                    // ---- Switches (emitted directly as Thumb-2 compare/branch) ----
                    case Jit.R_TABLESWITCH:
                    {
                        var sw = (Jit.RegSwitchInfo)insn.Obj;
                        ArmReg key = getInt(insn.A, ArmReg.R0);
                        for (int k = 0; k < sw.Targets.Length; k++)
                        {
                            a.CmpImm(key, sw.Low + k, ArmReg.R1);
                            a.B(ArmCond.EQ, labels[sw.Targets[k]]);
                        }
                        a.B(labels[sw.DefaultTarget]);
                        break;
                    }
                    case Jit.R_LOOKUPSWITCH:
                    {
                        var sw = (Jit.RegSwitchInfo)insn.Obj;
                        ArmReg key = getInt(insn.A, ArmReg.R0);
                        EmitLookupSwitch(a, key, sw.Keys, sw.Targets, 0, sw.Keys.Length - 1, labels, sw.DefaultTarget);
                        break;
                    }

                    // ---- Returns ----
                    case Jit.R_RET_I:
                    {
                        ArmReg ra = getInt(insn.A, ArmReg.R0);
                        a.Str(ra, R_CTX, Thumb2Abi.OffRetLo);
                        a.MovW(ArmReg.R12, Thumb2Abi.RetInt);
                        a.Str(ArmReg.R12, R_CTX, Thumb2Abi.OffRetKind);
                        a.MovW(ArmReg.R0, 0);
                        a.B(lblExit);
                        break;
                    }
                    case Jit.R_RET_L:
                        loadLong(insn.A, ArmReg.R0, ArmReg.R1);
                        a.Str(ArmReg.R0, R_CTX, Thumb2Abi.OffRetLo);
                        a.Str(ArmReg.R1, R_CTX, Thumb2Abi.OffRetHi);
                        a.MovW(ArmReg.R12, Thumb2Abi.RetLong);
                        a.Str(ArmReg.R12, R_CTX, Thumb2Abi.OffRetKind);
                        a.MovW(ArmReg.R0, 0);
                        a.B(lblExit);
                        break;
                    case Jit.R_RET_F:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffFr);
                        a.Ldr(ArmReg.R0, ArmReg.R12, insn.A * 4);
                        a.Str(ArmReg.R0, R_CTX, Thumb2Abi.OffRetLo);
                        a.MovW(ArmReg.R12, Thumb2Abi.RetFloat);
                        a.Str(ArmReg.R12, R_CTX, Thumb2Abi.OffRetKind);
                        a.MovW(ArmReg.R0, 0);
                        a.B(lblExit);
                        break;
                    case Jit.R_RET_D:
                        a.Ldr(ArmReg.R12, R_CTX, Thumb2Abi.OffDr);
                        a.Ldrd(ArmReg.R0, ArmReg.R1, ArmReg.R12, insn.A * 8);
                        a.Str(ArmReg.R0, R_CTX, Thumb2Abi.OffRetLo);
                        a.Str(ArmReg.R1, R_CTX, Thumb2Abi.OffRetHi);
                        a.MovW(ArmReg.R12, Thumb2Abi.RetDouble);
                        a.Str(ArmReg.R12, R_CTX, Thumb2Abi.OffRetKind);
                        a.MovW(ArmReg.R0, 0);
                        a.B(lblExit);
                        break;
                    case Jit.R_RET_O:
                        a.MovImm32(ArmReg.R0, insn.A);
                        a.Str(ArmReg.R0, R_CTX, Thumb2Abi.OffRetLo);
                        a.MovW(ArmReg.R12, Thumb2Abi.RetObj);
                        a.Str(ArmReg.R12, R_CTX, Thumb2Abi.OffRetKind);
                        a.MovW(ArmReg.R0, 0);
                        a.B(lblExit);
                        break;
                    case Jit.R_RET_V:
                        a.MovW(ArmReg.R12, Thumb2Abi.RetVoid);
                        a.Str(ArmReg.R12, R_CTX, Thumb2Abi.OffRetKind);
                        a.MovW(ArmReg.R0, 0);
                        a.B(lblExit);
                        break;

                    // ---- Fields ----
                    case Jit.R_GETSTATIC:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, i);
                        a.MovImm32(ArmReg.R3, insn.Flags);
                        callHelper(Thumb2HelperId.GetStatic, true);
                        if (insn.Flags == 1) reloadOneInt(insn.D);
                        break;
                    case Jit.R_PUTSTATIC:
                        if (insn.Flags == 1) flushOneInt(insn.A);
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.A);
                        a.MovImm32(ArmReg.R2, i);
                        a.MovImm32(ArmReg.R3, insn.Flags);
                        callHelper(Thumb2HelperId.PutStatic, true);
                        break;
                    case Jit.R_GETFIELD:
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.D);
                        a.MovImm32(ArmReg.R2, insn.A);
                        a.MovImm32(ArmReg.R3, Thumb2Abi.PackFieldOp(i, insn.Flags));
                        callHelper(Thumb2HelperId.GetField, true);
                        if (insn.Flags == 1) reloadOneInt(insn.D);
                        break;
                    case Jit.R_PUTFIELD:
                        if (insn.Flags == 1) flushOneInt(insn.B);
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, insn.B);
                        a.MovImm32(ArmReg.R2, insn.A);
                        a.MovImm32(ArmReg.R3, Thumb2Abi.PackFieldOp(i, insn.Flags));
                        callHelper(Thumb2HelperId.PutField, true);
                        break;

                    // ---- Invokes ----
                    case Jit.R_INVOKE:
                    {
                        var inv = (Jit.RegInvokeInfo)insn.Obj;
                        flushAllInt();
                        a.Mov(ArmReg.R0, R_CTX);
                        a.MovImm32(ArmReg.R1, i);
                        a.MovImm32(ArmReg.R2, insn.D);
                        callHelper(Thumb2HelperId.Invoke, true);
                        if (insn.D >= 0 && inv != null && inv.RetType == Jit.JType.Int)
                            reloadOneInt(insn.D);
                        break;
                    }

                    default:
                        return null;
                }
            }

            // --- Common exit stubs ---
            a.Bind(lblStop);
            a.MovW(ArmReg.R12, Thumb2Abi.ExStopped);
            a.Str(ArmReg.R12, R_CTX, Thumb2Abi.OffException);
            a.MovW(ArmReg.R0, 1);
            a.B(lblExit);

            a.Bind(lblException);
            a.MovW(ArmReg.R0, 2);

            a.Bind(lblExit);
            a.AddImm(ArmReg.SP, ArmReg.SP, 12);
            a.Pop(saveMask);
            a.Bx(ArmReg.LR);

            return new Thumb2CompiledMethod
            {
                Code = a.ToArray(),
                Ir = rm,
                PinnedIntRegs = pinned,
                IsPureNative = helperCalls == 0,
                HelperCallCount = helperCalls
            };
        }

        private static ArmCond InvertCond(ArmCond c)
        {
            return (ArmCond)((int)c ^ 1);
        }

        private static void EmitLongBinHelper(Thumb2Assembler a, Jit.RegInsn insn, Thumb2HelperId id, Action<Thumb2HelperId, bool> callHelper, bool canThrow)
        {
            a.Mov(ArmReg.R0, R_CTX);
            a.MovImm32(ArmReg.R1, insn.D);
            a.MovImm32(ArmReg.R2, insn.A);
            a.MovImm32(ArmReg.R3, insn.B);
            callHelper(id, canThrow);
        }

        private static void EmitConvHelper(Thumb2Assembler a, Jit.RegInsn insn, Thumb2HelperId id, Action<Thumb2HelperId, bool> callHelper)
        {
            a.Mov(ArmReg.R0, R_CTX);
            a.MovImm32(ArmReg.R1, insn.D);
            a.MovImm32(ArmReg.R2, insn.A);
            callHelper(id, false);
        }

        private static void EmitCmpHelper(Thumb2Assembler a, Jit.RegInsn insn, Thumb2HelperId id, Action<Thumb2HelperId, bool> callHelper, Action<int, ArmReg> storeInt)
        {
            a.Mov(ArmReg.R0, R_CTX);
            a.MovImm32(ArmReg.R1, insn.A);
            a.MovImm32(ArmReg.R2, insn.B);
            callHelper(id, false);
            storeInt(insn.D, ArmReg.R0);
        }

        private static void EmitAload(Thumb2Assembler a, Jit.RegInsn insn, int kind, Action<int, ArmReg> loadInt, Action<Thumb2HelperId, bool> callHelper, Action<int> reloadInt)
        {
            a.Mov(ArmReg.R0, R_CTX);
            a.MovImm32(ArmReg.R1, Thumb2Abi.PackArrOp(kind, insn.A, insn.D));
            loadInt(insn.B, ArmReg.R2);
            callHelper(Thumb2HelperId.Aload, true);
            if (reloadInt != null) reloadInt(insn.D);
        }

        private static void EmitAstore(Thumb2Assembler a, Jit.RegInsn insn, int kind, Action<int, ArmReg> loadInt, Action<Thumb2HelperId, bool> callHelper, Action<int> flushInt)
        {
            if (flushInt != null) flushInt(insn.D);
            a.Mov(ArmReg.R0, R_CTX);
            a.MovImm32(ArmReg.R1, Thumb2Abi.PackArrOp(kind, insn.A, insn.D));
            loadInt(insn.B, ArmReg.R2);
            callHelper(Thumb2HelperId.Astore, true);
        }

        private static void EmitObjBranch(Thumb2Assembler a, int opKind, int regA, int regB, Thumb2Label target, Action<Thumb2HelperId, bool> callHelper)
        {
            a.Mov(ArmReg.R0, R_CTX);
            a.MovImm32(ArmReg.R1, opKind);
            a.MovImm32(ArmReg.R2, regA);
            a.MovImm32(ArmReg.R3, regB);
            callHelper(Thumb2HelperId.ObjCmp, false);
            a.CmpImm(ArmReg.R0, 0);
            a.B(ArmCond.NE, target);
        }

        private static void EmitLookupSwitch(
            Thumb2Assembler a, ArmReg key, int[] keys, int[] targets,
            int lo, int hi, Thumb2Label[] labels, int defaultTarget)
        {
            int count = hi - lo + 1;
            if (count <= 0)
            {
                a.B(labels[defaultTarget]);
                return;
            }
            if (count <= 4)
            {
                for (int k = lo; k <= hi; k++)
                {
                    a.CmpImm(key, keys[k], ArmReg.R1);
                    a.B(ArmCond.EQ, labels[targets[k]]);
                }
                a.B(labels[defaultTarget]);
                return;
            }
            int mid = (lo + hi) >> 1;
            a.CmpImm(key, keys[mid], ArmReg.R1);
            a.B(ArmCond.EQ, labels[targets[mid]]);
            var right = a.CreateLabel();
            a.B(ArmCond.GT, right);
            EmitLookupSwitch(a, key, keys, targets, lo, mid - 1, labels, defaultTarget);
            a.Bind(right);
            EmitLookupSwitch(a, key, keys, targets, mid + 1, hi, labels, defaultTarget);
        }
    }
}
