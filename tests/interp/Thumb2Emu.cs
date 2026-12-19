// Software ARM Thumb-2 CPU emulator for verifying emitted Thumb-2 JIT machine code
// on non-ARM hosts (Linux x86_64 CI). Executes the exact bytes produced by Thumb2Jit
// with real ARM32 registers (r0-r15), CPSR flags (N,Z,C,V), 32-bit virtual memory,
// exact 64-byte Thumb2Context layout, and AAPCS32 callee-saved / SP invariants.
using System;
using System.Collections.Generic;
using MicroEmu.Interp;

public sealed class Thumb2Emu
{
    public readonly uint[] R = new uint[16];
    public bool FlagN, FlagZ, FlagC, FlagV;

    private const uint BaseCode = 0x00100000u;
    private const uint BaseCtx = 0x10000000u;
    private const uint BaseHelpers = 0x10001000u;
    private const uint BaseIr = 0x10002000u;
    private const uint BaseLr = 0x10004000u;
    private const uint BaseFr = 0x10008000u;
    private const uint BaseDr = 0x1000A000u;
    private const uint BaseStop = 0x1000E000u;
    private const uint BaseLc = 0x10010000u;
    private const uint BaseFc = 0x10012000u;
    private const uint BaseDc = 0x10014000u;
    private const uint BaseHelperStubs = 0x20000000u;
    private const uint BaseStack = 0x30000000u;
    private const uint StackSize = 0x00004000u;
    private const uint ReturnSentinel = 0xDEAD0000u;

    private byte[] _code;
    private byte[] _stack = new byte[StackSize];
    private byte[] _ctx = new byte[Thumb2Abi.ContextSize];
    private int[] _ir;
    private long[] _lr;
    private float[] _fr;
    private double[] _dr;
    private object[] _or;
    private int[] _stopFlag;
    private long[] _lConsts;
    private float[] _fConsts;
    private double[] _dConsts;
    private Jit.RegMethod _rm;
    private Vm _vm;
    private Exception _pendingEx;

    public int InsnCount { get; private set; }
    public int HelperCallCount { get; private set; }

    public object Execute(Thumb2CompiledMethod cm, Vm vm, Slot[] slots, int[] externalStopFlag = null, int maxInsns = 2000000)
    {
        var rm = cm.Ir;
        _code = cm.Code;
        _rm = rm;
        _vm = vm;
        _pendingEx = null;
        InsnCount = 0;
        HelperCallCount = 0;
        Array.Clear(_stack, 0, _stack.Length);
        Array.Clear(_ctx, 0, _ctx.Length);

        _ir = new int[Math.Max(1, rm.IntCount)];
        _lr = new long[Math.Max(1, rm.LongCount)];
        _fr = new float[Math.Max(1, rm.FloatCount)];
        _dr = new double[Math.Max(1, rm.DoubleCount)];
        _or = new object[Math.Max(1, rm.ObjCount)];
        _stopFlag = externalStopFlag ?? new int[1];
        _lConsts = rm.LongConsts ?? new long[0];
        _fConsts = rm.FloatConsts ?? new float[0];
        _dConsts = rm.DoubleConsts ?? new double[0];

        for (int i = 0; i < rm.ParamLocalIdx.Length; i++)
        {
            int li = rm.ParamLocalIdx[i];
            int ri = rm.ParamRegIdx[i];
            switch (rm.ParamTypes[i])
            {
                case Jit.JType.Int: _ir[ri] = Slots.Int(slots[li]); break;
                case Jit.JType.Long: _lr[ri] = Slots.Long(slots[li]); break;
                case Jit.JType.Float: _fr[ri] = Slots.Float(slots[li]); break;
                case Jit.JType.Double: _dr[ri] = Slots.Double(slots[li]); break;
                default: _or[ri] = Slots.Obj(slots[li]); break;
            }
        }

        WriteU32(_ctx, Thumb2Abi.OffIr, BaseIr);
        WriteU32(_ctx, Thumb2Abi.OffLr, BaseLr);
        WriteU32(_ctx, Thumb2Abi.OffFr, BaseFr);
        WriteU32(_ctx, Thumb2Abi.OffDr, BaseDr);
        WriteU32(_ctx, Thumb2Abi.OffStopped, BaseStop);
        WriteU32(_ctx, Thumb2Abi.OffLongConsts, BaseLc);
        WriteU32(_ctx, Thumb2Abi.OffFloatConsts, BaseFc);
        WriteU32(_ctx, Thumb2Abi.OffDoubleConsts, BaseDc);
        WriteU32(_ctx, Thumb2Abi.OffHelpers, BaseHelpers);

        Array.Clear(R, 0, R.Length);
        uint entrySp = BaseStack + StackSize - 16;
        uint[] savedCallee = new uint[8];
        for (int r = 4; r <= 11; r++) { R[r] = 0xCAFE0000u + (uint)r; savedCallee[r - 4] = R[r]; }
        R[0] = BaseCtx;
        R[13] = entrySp;
        R[14] = ReturnSentinel | 1u;
        R[15] = BaseCode;

        int itCond = -1, itCount = 0;

        while (true)
        {
            uint pc = R[15] & ~1u;
            if (pc == ReturnSentinel) break;
            if (InsnCount++ > maxInsns) throw new InvalidOperationException("Thumb2Emu exceeded instruction budget");

            if (pc >= BaseHelperStubs && pc < BaseHelperStubs + (uint)Thumb2HelperId.Count * 4u)
            {
                int id = (int)((pc - BaseHelperStubs) >> 2);
                InvokeHelper((Thumb2HelperId)id);
                R[15] = R[14] & ~1u;
                continue;
            }

            if (pc < BaseCode || pc + 1 >= BaseCode + (uint)_code.Length)
                throw new InvalidOperationException(string.Format("Thumb2Emu PC out of bounds: 0x{0:X8}", pc));

            int off = (int)(pc - BaseCode);
            ushort hw1 = (ushort)(_code[off] | (_code[off + 1] << 8));
            bool is32 = Thumb2Disasm.Is32Bit(hw1);
            int size = is32 ? 4 : 2;
            uint nextPc = pc + (uint)size;

            bool exec = true;
            if (itCount > 0)
            {
                exec = EvalCond((ArmCond)itCond);
                itCount--;
            }

            if (!is32)
            {
                if (exec) Exec16(hw1, pc, nextPc, out itCond, out itCount);
                else R[15] = nextPc;
            }
            else
            {
                ushort hw2 = (ushort)(_code[off + 2] | (_code[off + 3] << 8));
                uint insn = ((uint)hw1 << 16) | hw2;
                if (exec) Exec32(insn, pc, nextPc);
                else R[15] = nextPc;
            }
        }

        // Verify AAPCS32 invariants: SP and callee-saved r4-r11 preserved!
        if (R[13] != entrySp)
            throw new InvalidOperationException(string.Format("AAPCS SP mismatch: got 0x{0:X8} expected 0x{1:X8}", R[13], entrySp));
        for (int r = 4; r <= 11; r++)
            if (R[r] != savedCallee[r - 4])
                throw new InvalidOperationException(string.Format("AAPCS r{0} clobbered: got 0x{1:X8} expected 0x{2:X8}", r, R[r], savedCallee[r - 4]));

        int rc = (int)R[0];
        int exFlag = (int)ReadU32(_ctx, Thumb2Abi.OffException);
        if (rc == 1 || exFlag == Thumb2Abi.ExStopped)
            throw new VmStoppedException();
        if (rc == 2 || exFlag == Thumb2Abi.ExThrown)
        {
            if (_pendingEx != null) throw Exec.WrapJitException(_pendingEx, rm.Method);
            throw Exec.WrapJitException(new JavaThrow(new JThrowable("java/lang/ArithmeticException", "/ by zero")), rm.Method);
        }

        int retKind = (int)ReadU32(_ctx, Thumb2Abi.OffRetKind);
        int retLo = (int)ReadU32(_ctx, Thumb2Abi.OffRetLo);
        int retHi = (int)ReadU32(_ctx, Thumb2Abi.OffRetHi);
        switch (retKind)
        {
            case Thumb2Abi.RetInt: return Vm.Box(retLo);
            case Thumb2Abi.RetLong: return ((long)(uint)retHi << 32) | (uint)retLo;
            case Thumb2Abi.RetFloat: return BitConverter.ToSingle(BitConverter.GetBytes(retLo), 0);
            case Thumb2Abi.RetDouble: return BitConverter.Int64BitsToDouble(((long)(uint)retHi << 32) | (uint)retLo);
            case Thumb2Abi.RetObj: return _or[retLo];
            default: return null;
        }
    }

    private bool EvalCond(ArmCond c)
    {
        switch (c)
        {
            case ArmCond.EQ: return FlagZ;
            case ArmCond.NE: return !FlagZ;
            case ArmCond.CS: return FlagC;
            case ArmCond.CC: return !FlagC;
            case ArmCond.MI: return FlagN;
            case ArmCond.PL: return !FlagN;
            case ArmCond.VS: return FlagV;
            case ArmCond.VC: return !FlagV;
            case ArmCond.HI: return FlagC && !FlagZ;
            case ArmCond.LS: return !FlagC || FlagZ;
            case ArmCond.GE: return FlagN == FlagV;
            case ArmCond.LT: return FlagN != FlagV;
            case ArmCond.GT: return !FlagZ && (FlagN == FlagV);
            case ArmCond.LE: return FlagZ || (FlagN != FlagV);
            default: return true;
        }
    }

    private uint AddWithCarry(uint a, uint b, bool carryIn)
    {
        ulong usum = (ulong)a + b + (carryIn ? 1ul : 0ul);
        long ssum = (long)(int)a + (int)b + (carryIn ? 1L : 0L);
        uint res = (uint)usum;
        FlagN = (res & 0x80000000u) != 0;
        FlagZ = res == 0;
        FlagC = usum > 0xFFFFFFFFul;
        FlagV = (long)(int)res != ssum;
        return res;
    }

    private void SetNZ(uint v)
    {
        FlagN = (v & 0x80000000u) != 0;
        FlagZ = v == 0;
    }

    private uint ReadMem32(uint addr)
    {
        if (addr >= BaseCode && addr + 3 < BaseCode + (uint)_code.Length)
            return ReadU32(_code, (int)(addr - BaseCode));
        if (addr >= BaseCtx && addr + 3 < BaseCtx + (uint)_ctx.Length)
            return ReadU32(_ctx, (int)(addr - BaseCtx));
        if (addr >= BaseStack && addr + 3 < BaseStack + StackSize)
            return ReadU32(_stack, (int)(addr - BaseStack));
        if (addr >= BaseHelpers && addr + 3 < BaseHelpers + (uint)Thumb2HelperId.Count * 4u)
            return BaseHelperStubs + (addr - BaseHelpers);
        if (addr >= BaseIr && addr + 3 < BaseIr + (uint)_ir.Length * 4u)
            return (uint)_ir[(addr - BaseIr) >> 2];
        if (addr == BaseStop)
            return (uint)_stopFlag[0];
        if (addr >= BaseLr && addr + 3 < BaseLr + (uint)_lr.Length * 8u)
        {
            int idx = (int)((addr - BaseLr) >> 3);
            bool hi = ((addr - BaseLr) & 4u) != 0;
            return hi ? (uint)((ulong)_lr[idx] >> 32) : (uint)_lr[idx];
        }
        if (addr >= BaseFr && addr + 3 < BaseFr + (uint)_fr.Length * 4u)
            return BitConverter.ToUInt32(BitConverter.GetBytes(_fr[(addr - BaseFr) >> 2]), 0);
        if (addr >= BaseDr && addr + 3 < BaseDr + (uint)_dr.Length * 8u)
        {
            int idx = (int)((addr - BaseDr) >> 3);
            bool hi = ((addr - BaseDr) & 4u) != 0;
            ulong bits = (ulong)BitConverter.DoubleToInt64Bits(_dr[idx]);
            return hi ? (uint)(bits >> 32) : (uint)bits;
        }
        if (addr >= BaseLc && addr + 3 < BaseLc + (uint)_lConsts.Length * 8u)
        {
            int idx = (int)((addr - BaseLc) >> 3);
            bool hi = ((addr - BaseLc) & 4u) != 0;
            return hi ? (uint)((ulong)_lConsts[idx] >> 32) : (uint)_lConsts[idx];
        }
        if (addr >= BaseFc && addr + 3 < BaseFc + (uint)_fConsts.Length * 4u)
            return BitConverter.ToUInt32(BitConverter.GetBytes(_fConsts[(addr - BaseFc) >> 2]), 0);
        if (addr >= BaseDc && addr + 3 < BaseDc + (uint)_dConsts.Length * 8u)
        {
            int idx = (int)((addr - BaseDc) >> 3);
            bool hi = ((addr - BaseDc) & 4u) != 0;
            ulong bits = (ulong)BitConverter.DoubleToInt64Bits(_dConsts[idx]);
            return hi ? (uint)(bits >> 32) : (uint)bits;
        }
        throw new InvalidOperationException(string.Format("Thumb2Emu invalid read32 @ 0x{0:X8}", addr));
    }

    private void WriteMem32(uint addr, uint val)
    {
        if (addr >= BaseCtx && addr + 3 < BaseCtx + (uint)_ctx.Length)
        {
            WriteU32(_ctx, (int)(addr - BaseCtx), val);
            return;
        }
        if (addr >= BaseStack && addr + 3 < BaseStack + StackSize)
        {
            WriteU32(_stack, (int)(addr - BaseStack), val);
            return;
        }
        if (addr >= BaseIr && addr + 3 < BaseIr + (uint)_ir.Length * 4u)
        {
            _ir[(addr - BaseIr) >> 2] = (int)val;
            return;
        }
        if (addr >= BaseLr && addr + 3 < BaseLr + (uint)_lr.Length * 8u)
        {
            int idx = (int)((addr - BaseLr) >> 3);
            bool hi = ((addr - BaseLr) & 4u) != 0;
            ulong cur = (ulong)_lr[idx];
            cur = hi ? ((cur & 0xFFFFFFFFul) | ((ulong)val << 32)) : ((cur & 0xFFFFFFFF00000000ul) | val);
            _lr[idx] = (long)cur;
            return;
        }
        if (addr >= BaseFr && addr + 3 < BaseFr + (uint)_fr.Length * 4u)
        {
            _fr[(addr - BaseFr) >> 2] = BitConverter.ToSingle(BitConverter.GetBytes(val), 0);
            return;
        }
        if (addr >= BaseDr && addr + 3 < BaseDr + (uint)_dr.Length * 8u)
        {
            int idx = (int)((addr - BaseDr) >> 3);
            bool hi = ((addr - BaseDr) & 4u) != 0;
            ulong cur = (ulong)BitConverter.DoubleToInt64Bits(_dr[idx]);
            cur = hi ? ((cur & 0xFFFFFFFFul) | ((ulong)val << 32)) : ((cur & 0xFFFFFFFF00000000ul) | val);
            _dr[idx] = BitConverter.Int64BitsToDouble((long)cur);
            return;
        }
        throw new InvalidOperationException(string.Format("Thumb2Emu invalid write32 @ 0x{0:X8}", addr));
    }

    private void Exec16(ushort hw, uint pc, uint nextPc, out int itCond, out int itCount)
    {
        itCond = -1;
        itCount = 0;
        if (hw == 0xBF00) { R[15] = nextPc; return; }
        if ((hw & 0xFF00) == 0xBF00)
        {
            int mask = hw & 0xF;
            if (mask == 0x8) { itCond = (hw >> 4) & 0xF; itCount = 1; R[15] = nextPc; return; }
            throw new NotSupportedException(string.Format("IT mask 0x{0:X}", mask));
        }
        if ((hw & 0xFF87) == 0x4700) { R[15] = R[(hw >> 3) & 0xF] & ~1u; return; }
        if ((hw & 0xFF87) == 0x4780)
        {
            uint target = R[(hw >> 3) & 0xF] & ~1u;
            R[14] = nextPc | 1u;
            R[15] = target;
            return;
        }
        if ((hw & 0xFF00) == 0x4600)
        {
            int rd = (hw & 7) | ((hw >> 4) & 8);
            int rm = (hw >> 3) & 0xF;
            R[rd] = R[rm];
            R[15] = nextPc;
            return;
        }
        throw new NotSupportedException(string.Format("Unsupported Thumb16 0x{0:X4} @ 0x{1:X8}", hw, pc));
    }

    private static int SignExtend(uint v, int bits)
    {
        int s = 32 - bits;
        return (int)(v << s) >> s;
    }

    private void Exec32(uint insn, uint pc, uint nextPc)
    {
        // PUSH.W
        if ((insn & 0xFFFF0000u) == 0xE92D0000u)
        {
            ushort mask = (ushort)insn;
            for (int i = 15; i >= 0; i--)
                if ((mask & (1 << i)) != 0) { R[13] -= 4; WriteMem32(R[13], R[i]); }
            R[15] = nextPc;
            return;
        }
        // POP.W
        if ((insn & 0xFFFF0000u) == 0xE8BD0000u)
        {
            ushort mask = (ushort)insn;
            for (int i = 0; i < 16; i++)
                if ((mask & (1 << i)) != 0) { R[i] = ReadMem32(R[13]); R[13] += 4; }
            R[15] = nextPc;
            return;
        }
        // B.W (T4)
        if ((insn & 0xF800D000u) == 0xF0009000u)
        {
            uint s = (insn >> 26) & 1u, imm10 = (insn >> 16) & 0x3FFu;
            uint i1 = (insn >> 13) & 1u, i2 = (insn >> 11) & 1u, imm11 = insn & 0x7FFu;
            uint j1 = (~(i1 ^ s)) & 1u, j2 = (~(i2 ^ s)) & 1u;
            int rel = SignExtend((s << 24) | (j1 << 23) | (j2 << 22) | (imm10 << 12) | (imm11 << 1), 25);
            R[15] = (uint)((int)(pc + 4) + rel);
            return;
        }
        // B<cond>.W (T3)
        if ((insn & 0xF800D000u) == 0xF0008000u)
        {
            uint s = (insn >> 26) & 1u, cond = (insn >> 22) & 0xFu, imm6 = (insn >> 16) & 0x3Fu;
            uint j1 = (insn >> 13) & 1u, j2 = (insn >> 11) & 1u, imm11 = insn & 0x7FFu;
            int rel = SignExtend((s << 20) | (j2 << 19) | (j1 << 18) | (imm6 << 12) | (imm11 << 1), 21);
            R[15] = EvalCond((ArmCond)cond) ? (uint)((int)(pc + 4) + rel) : nextPc;
            return;
        }
        // MOVW / MOVT
        if ((insn & 0xFBF08000u) == 0xF2400000u || (insn & 0xFBF08000u) == 0xF2C00000u)
        {
            bool isTop = (insn & 0x00800000u) != 0;
            uint imm16 = (((insn >> 16) & 0xFu) << 12) | (((insn >> 26) & 1u) << 11) | (((insn >> 12) & 7u) << 8) | (insn & 0xFFu);
            uint rd = (insn >> 8) & 0xFu;
            R[rd] = isTop ? ((R[rd] & 0xFFFFu) | (imm16 << 16)) : imm16;
            R[15] = nextPc;
            return;
        }
        // ADDW / SUBW
        if ((insn & 0xFBF08000u) == 0xF2000000u || (insn & 0xFBF08000u) == 0xF2A00000u)
        {
            bool isSub = (insn & 0x00A00000u) == 0x00A00000u;
            uint imm12 = (((insn >> 26) & 1u) << 11) | (((insn >> 12) & 7u) << 8) | (insn & 0xFFu);
            uint rn = (insn >> 16) & 0xFu, rd = (insn >> 8) & 0xFu;
            R[rd] = isSub ? (R[rn] - imm12) : (R[rn] + imm12);
            R[15] = nextPc;
            return;
        }
        // Data processing (modified immediate)
        if ((insn & 0xFA008000u) == 0xF0000000u)
        {
            uint op = (insn >> 21) & 0xFu;
            bool s = ((insn >> 20) & 1u) != 0;
            uint rn = (insn >> 16) & 0xFu, rd = (insn >> 8) & 0xFu;
            uint imm12 = (((insn >> 26) & 1u) << 11) | (((insn >> 12) & 7u) << 8) | (insn & 0xFFu);
            uint imm = Thumb2Disasm.ExpandModImm(imm12);
            ExecAlu(op, s, rd, rn, imm);
            R[15] = nextPc;
            return;
        }
        // Data processing (shifted register)
        if ((insn & 0xFE008000u) == 0xEA000000u)
        {
            uint op = (insn >> 21) & 0xFu;
            bool s = ((insn >> 20) & 1u) != 0;
            uint rn = (insn >> 16) & 0xFu, rd = (insn >> 8) & 0xFu, rm = insn & 0xFu;
            int sh = (int)((((insn >> 12) & 7u) << 2) | ((insn >> 6) & 3u));
            uint st = (insn >> 4) & 3u;
            uint val = ApplyShift(R[rm], st, sh);
            ExecAlu(op, s, rd, rn, val);
            R[15] = nextPc;
            return;
        }
        // LDR literal
        if ((insn & 0xFF7F0000u) == 0xF85F0000u)
        {
            bool up = (insn & 0x00800000u) != 0;
            uint rt = (insn >> 12) & 0xFu;
            uint imm12 = insn & 0xFFFu;
            uint alignPc = (pc + 4) & ~3u;
            R[rt] = ReadMem32(up ? (alignPc + imm12) : (alignPc - imm12));
            R[15] = nextPc;
            return;
        }
        // LDR/STR imm12
        if ((insn & 0xFFE00000u) == 0xF8C00000u)
        {
            bool isLdr = (insn & 0x00100000u) != 0;
            uint rn = (insn >> 16) & 0xFu, rt = (insn >> 12) & 0xFu;
            uint addr = R[rn] + (insn & 0xFFFu);
            if (isLdr) R[rt] = ReadMem32(addr); else WriteMem32(addr, R[rt]);
            R[15] = nextPc;
            return;
        }
        // LDR/STR neg imm8
        if ((insn & 0xFFE00F00u) == 0xF8400C00u)
        {
            bool isLdr = (insn & 0x00100000u) != 0;
            uint rn = (insn >> 16) & 0xFu, rt = (insn >> 12) & 0xFu;
            uint addr = R[rn] - (insn & 0xFFu);
            if (isLdr) R[rt] = ReadMem32(addr); else WriteMem32(addr, R[rt]);
            R[15] = nextPc;
            return;
        }
        // LDR/STR register shifted
        if ((insn & 0xFFE00FC0u) == 0xF8400000u)
        {
            bool isLdr = (insn & 0x00100000u) != 0;
            uint rn = (insn >> 16) & 0xFu, rt = (insn >> 12) & 0xFu, rm = insn & 0xFu;
            int lsl = (int)((insn >> 4) & 3u);
            uint addr = R[rn] + (R[rm] << lsl);
            if (isLdr) R[rt] = ReadMem32(addr); else WriteMem32(addr, R[rt]);
            R[15] = nextPc;
            return;
        }
        // LDRD / STRD
        if ((insn & 0xFF600000u) == 0xE9400000u)
        {
            bool up = (insn & 0x00800000u) != 0;
            bool isLdr = (insn & 0x00100000u) != 0;
            uint rn = (insn >> 16) & 0xFu, rt = (insn >> 12) & 0xFu, rt2 = (insn >> 8) & 0xFu;
            uint disp = (insn & 0xFFu) * 4u;
            uint addr = up ? (R[rn] + disp) : (R[rn] - disp);
            if (isLdr) { R[rt] = ReadMem32(addr); R[rt2] = ReadMem32(addr + 4); }
            else { WriteMem32(addr, R[rt]); WriteMem32(addr + 4, R[rt2]); }
            R[15] = nextPc;
            return;
        }
        // MUL / MLA / MLS / SMULL
        if ((insn & 0xFFF0F0F0u) == 0xFB00F000u)
        {
            R[(insn >> 8) & 0xF] = unchecked(R[(insn >> 16) & 0xF] * R[insn & 0xF]);
            R[15] = nextPc; return;
        }
        if ((insn & 0xFFF000F0u) == 0xFB000000u)
        {
            R[(insn >> 8) & 0xF] = unchecked(R[(insn >> 16) & 0xF] * R[insn & 0xF] + R[(insn >> 12) & 0xF]);
            R[15] = nextPc; return;
        }
        if ((insn & 0xFFF000F0u) == 0xFB000010u)
        {
            R[(insn >> 8) & 0xF] = unchecked(R[(insn >> 12) & 0xF] - R[(insn >> 16) & 0xF] * R[insn & 0xF]);
            R[15] = nextPc; return;
        }
        if ((insn & 0xFFF000F0u) == 0xFB800000u)
        {
            long prod = (long)(int)R[(insn >> 16) & 0xF] * (long)(int)R[insn & 0xF];
            R[(insn >> 12) & 0xF] = (uint)prod;
            R[(insn >> 8) & 0xF] = (uint)((ulong)prod >> 32);
            R[15] = nextPc; return;
        }
        // LSL/LSR/ASR/ROR register
        if ((insn & 0xFF90F0F0u) == 0xFA00F000u)
        {
            uint op = (insn >> 21) & 3u;
            uint rn = (insn >> 16) & 0xFu, rd = (insn >> 8) & 0xFu, rm = insn & 0xFu;
            int amt = (int)(R[rm] & 0xFFu);
            R[rd] = ApplyRegShift(R[rn], op, amt);
            R[15] = nextPc; return;
        }
        // SXTB/SXTH/UXTB/UXTH
        if ((insn & 0xFFFFF0F0u) == 0xFA4FF080u) { R[(insn >> 8) & 0xF] = (uint)(int)(sbyte)R[insn & 0xF]; R[15] = nextPc; return; }
        if ((insn & 0xFFFFF0F0u) == 0xFA0FF080u) { R[(insn >> 8) & 0xF] = (uint)(int)(short)R[insn & 0xF]; R[15] = nextPc; return; }
        if ((insn & 0xFFFFF0F0u) == 0xFA5FF080u) { R[(insn >> 8) & 0xF] = R[insn & 0xF] & 0xFFu; R[15] = nextPc; return; }
        if ((insn & 0xFFFFF0F0u) == 0xFA1FF080u) { R[(insn >> 8) & 0xF] = R[insn & 0xF] & 0xFFFFu; R[15] = nextPc; return; }

        throw new NotSupportedException(string.Format("Unsupported Thumb32 0x{0:X8} @ 0x{1:X8}: {2}", insn, pc, Thumb2Disasm.Disassemble(_code, _code.Length)));
    }

    private uint ApplyShift(uint v, uint type, int amt)
    {
        if (amt == 0) return v;
        switch (type)
        {
            case 0: return v << amt;
            case 1: return v >> amt;
            case 2: return (uint)((int)v >> amt);
            default: return (v >> amt) | (v << (32 - amt));
        }
    }

    private uint ApplyRegShift(uint v, uint type, int amt)
    {
        if (amt == 0) return v;
        if (amt >= 32)
        {
            if (type == 2) return (v & 0x80000000u) != 0 ? 0xFFFFFFFFu : 0u;
            return 0u;
        }
        return ApplyShift(v, type, amt);
    }

    private void ExecAlu(uint op, bool s, uint rd, uint rn, uint op2)
    {
        uint res = 0;
        switch (op)
        {
            case 0: res = R[rn] & op2; if (s) SetNZ(res); break;
            case 1: res = R[rn] & ~op2; if (s) SetNZ(res); break;
            case 2: res = (rn == 15 ? 0u : R[rn]) | op2; if (s) SetNZ(res); break;
            case 3: res = (rn == 15 ? 0u : R[rn]) | ~op2; if (s) SetNZ(res); break;
            case 4: res = R[rn] ^ op2; if (s) SetNZ(res); break;
            case 8: res = s ? AddWithCarry(R[rn], op2, false) : (R[rn] + op2); break;
            case 10: res = s ? AddWithCarry(R[rn], op2, FlagC) : (R[rn] + op2 + (FlagC ? 1u : 0u)); break;
            case 11: res = s ? AddWithCarry(R[rn], ~op2, FlagC) : (R[rn] + ~op2 + (FlagC ? 1u : 0u)); break;
            case 13: res = s ? AddWithCarry(R[rn], ~op2, true) : (R[rn] - op2); break;
            case 14: res = s ? AddWithCarry(~R[rn], op2, true) : (op2 - R[rn]); break;
            default: throw new NotSupportedException("ALU op " + op);
        }
        if (rd != 15) R[rd] = res;
    }

    private void SetThrown(Exception ex)
    {
        _pendingEx = ex;
        WriteU32(_ctx, Thumb2Abi.OffException, Thumb2Abi.ExThrown);
    }

    private void InvokeHelper(Thumb2HelperId id)
    {
        HelperCallCount++;
        int a = (int)R[0], b = (int)R[1], c = (int)R[2], d = (int)R[3];
        try
        {
            switch (id)
            {
                case Thumb2HelperId.Idiv:
                    if (b == 0) { WriteU32(_ctx, Thumb2Abi.OffException, Thumb2Abi.ExThrown); R[0] = 0; return; }
                    R[0] = (a == int.MinValue && b == -1) ? unchecked((uint)int.MinValue) : (uint)(a / b);
                    return;
                case Thumb2HelperId.Irem:
                    if (b == 0) { WriteU32(_ctx, Thumb2Abi.OffException, Thumb2Abi.ExThrown); R[0] = 0; return; }
                    R[0] = (a == int.MinValue && b == -1) ? 0u : (uint)(a % b);
                    return;
                case Thumb2HelperId.Lmul: _lr[b] = unchecked(_lr[c] * _lr[d]); return;
                case Thumb2HelperId.Ldiv:
                    if (_lr[d] == 0) { WriteU32(_ctx, Thumb2Abi.OffException, Thumb2Abi.ExThrown); return; }
                    _lr[b] = (_lr[c] == long.MinValue && _lr[d] == -1) ? long.MinValue : (_lr[c] / _lr[d]);
                    return;
                case Thumb2HelperId.Lrem:
                    if (_lr[d] == 0) { WriteU32(_ctx, Thumb2Abi.OffException, Thumb2Abi.ExThrown); return; }
                    _lr[b] = (_lr[c] == long.MinValue && _lr[d] == -1) ? 0L : (_lr[c] % _lr[d]);
                    return;
                case Thumb2HelperId.Lshl: _lr[b] = _lr[c] << (d & 63); return;
                case Thumb2HelperId.Lshr: _lr[b] = _lr[c] >> (d & 63); return;
                case Thumb2HelperId.Lushr: _lr[b] = (long)((ulong)_lr[c] >> (d & 63)); return;
                case Thumb2HelperId.Lcmp: R[0] = (uint)(_lr[b] < _lr[c] ? -1 : (_lr[b] == _lr[c] ? 0 : 1)); return;
                case Thumb2HelperId.Fadd: _fr[b] = _fr[c] + _fr[d]; return;
                case Thumb2HelperId.Fsub: _fr[b] = _fr[c] - _fr[d]; return;
                case Thumb2HelperId.Fmul: _fr[b] = _fr[c] * _fr[d]; return;
                case Thumb2HelperId.Fdiv: _fr[b] = _fr[c] / _fr[d]; return;
                case Thumb2HelperId.Frem: _fr[b] = _fr[c] % _fr[d]; return;
                case Thumb2HelperId.Dadd: _dr[b] = _dr[c] + _dr[d]; return;
                case Thumb2HelperId.Dsub: _dr[b] = _dr[c] - _dr[d]; return;
                case Thumb2HelperId.Dmul: _dr[b] = _dr[c] * _dr[d]; return;
                case Thumb2HelperId.Ddiv: _dr[b] = _dr[c] / _dr[d]; return;
                case Thumb2HelperId.Drem: _dr[b] = _dr[c] % _dr[d]; return;
                case Thumb2HelperId.I2f: _fr[b] = c; return;
                case Thumb2HelperId.I2d: _dr[b] = c; return;
                case Thumb2HelperId.L2f: _fr[b] = _lr[c]; return;
                case Thumb2HelperId.L2d: _dr[b] = _lr[c]; return;
                case Thumb2HelperId.F2i: R[0] = (uint)Exec.JavaF2I(_fr[b]); return;
                case Thumb2HelperId.F2l: _lr[b] = Exec.JavaF2L(_fr[c]); return;
                case Thumb2HelperId.F2d: _dr[b] = _fr[c]; return;
                case Thumb2HelperId.D2i: R[0] = (uint)Exec.JavaD2I(_dr[b]); return;
                case Thumb2HelperId.D2l: _lr[b] = Exec.JavaD2L(_dr[c]); return;
                case Thumb2HelperId.D2f: _fr[b] = (float)_dr[c]; return;
                case Thumb2HelperId.Fcmpl: R[0] = (uint)Exec.CompareFloatFromJit(_fr[b], _fr[c], -1); return;
                case Thumb2HelperId.Fcmpg: R[0] = (uint)Exec.CompareFloatFromJit(_fr[b], _fr[c], 1); return;
                case Thumb2HelperId.Dcmpl: R[0] = (uint)Exec.CompareDoubleFromJit(_dr[b], _dr[c], -1); return;
                case Thumb2HelperId.Dcmpg: R[0] = (uint)Exec.CompareDoubleFromJit(_dr[b], _dr[c], 1); return;
                case Thumb2HelperId.Aload:
                {
                    int kind = (b >> 24) & 0xF, objReg = (b >> 12) & 0xFFF, dst = b & 0xFFF;
                    switch (kind)
                    {
                        case Thumb2Abi.ArrInt: _ir[dst] = ((int[])_or[objReg])[c]; break;
                        case Thumb2Abi.ArrLong: _lr[dst] = ((long[])_or[objReg])[c]; break;
                        case Thumb2Abi.ArrFloat: _fr[dst] = ((float[])_or[objReg])[c]; break;
                        case Thumb2Abi.ArrDouble: _dr[dst] = ((double[])_or[objReg])[c]; break;
                        case Thumb2Abi.ArrObj: _or[dst] = ((object[])_or[objReg])[c]; break;
                        case Thumb2Abi.ArrByte: _ir[dst] = (sbyte)((byte[])_or[objReg])[c]; break;
                        case Thumb2Abi.ArrChar: _ir[dst] = ((char[])_or[objReg])[c]; break;
                        case Thumb2Abi.ArrShort: _ir[dst] = ((short[])_or[objReg])[c]; break;
                    }
                    return;
                }
                case Thumb2HelperId.Astore:
                {
                    int kind = (b >> 24) & 0xF, objReg = (b >> 12) & 0xFFF, val = b & 0xFFF;
                    switch (kind)
                    {
                        case Thumb2Abi.ArrInt: ((int[])_or[objReg])[c] = _ir[val]; break;
                        case Thumb2Abi.ArrLong: ((long[])_or[objReg])[c] = _lr[val]; break;
                        case Thumb2Abi.ArrFloat: ((float[])_or[objReg])[c] = _fr[val]; break;
                        case Thumb2Abi.ArrDouble: ((double[])_or[objReg])[c] = _dr[val]; break;
                        case Thumb2Abi.ArrObj: ((object[])_or[objReg])[c] = _or[val]; break;
                        case Thumb2Abi.ArrByte: ((byte[])_or[objReg])[c] = unchecked((byte)_ir[val]); break;
                        case Thumb2Abi.ArrChar: ((char[])_or[objReg])[c] = unchecked((char)_ir[val]); break;
                        case Thumb2Abi.ArrShort: ((short[])_or[objReg])[c] = unchecked((short)_ir[val]); break;
                    }
                    return;
                }
                case Thumb2HelperId.ArrayLen: R[0] = (uint)((Array)_or[b]).Length; return;
                case Thumb2HelperId.NewArray: _or[b] = Exec.NewPrimArrayFromJit(c, d); return;
                case Thumb2HelperId.ANewArray: _or[b] = Exec.NewObjectArrayFromJit(c); return;
                case Thumb2HelperId.CheckCast: _or[b] = Exec.CheckCastFromJit(_vm, _or[c], (string)_rm.Code[d].Obj); return;
                case Thumb2HelperId.InstanceOf: R[0] = (uint)Exec.InstanceOfFromJit(_vm, _or[b], (string)_rm.Code[c].Obj); return;
                case Thumb2HelperId.GetStatic: StoreTyped(b, d, Exec.GetStaticFromJit(_vm, (Exec.FieldRef)_rm.Code[c].Obj)); return;
                case Thumb2HelperId.PutStatic: Exec.PutStaticFromJit(_vm, (Exec.FieldRef)_rm.Code[c].Obj, LoadTyped(b, d)); return;
                case Thumb2HelperId.GetField:
                    StoreTyped(b, d & 0xF, Exec.GetFieldFromJit(_vm, (Exec.FieldRef)_rm.Code[d >> 4].Obj, _or[c]));
                    return;
                case Thumb2HelperId.PutField:
                    Exec.PutFieldFromJit(_vm, (Exec.FieldRef)_rm.Code[d >> 4].Obj, _or[c], LoadTyped(b, d & 0xF));
                    return;
                case Thumb2HelperId.Invoke:
                {
                    var info = (Jit.RegInvokeInfo)_rm.Code[b].Obj;
                    int nArgs = info.ArgRegs.Length;
                    object[] args = nArgs == 0 ? Exec.EmptyArgs : new object[nArgs];
                    for (int i = 0; i < nArgs; i++) args[i] = LoadTyped(info.ArgRegs[i], (int)info.ArgTypes[i]);
                    object res = info.ByteOp == 184
                        ? Exec.InvokeStaticFromJit(_vm, info.Mr, args)
                        : Exec.InvokeVirtualFromJit(_vm, info.ByteOp, info.Mr, _or[info.RecvReg], args);
                    if (c >= 0) StoreTyped(c, (int)info.RetType, res);
                    return;
                }
                case Thumb2HelperId.ObjCmp:
                    if (b == 0) R[0] = ReferenceEquals(_or[c], _or[d]) ? 1u : 0u;
                    else if (b == 1) R[0] = !ReferenceEquals(_or[c], _or[d]) ? 1u : 0u;
                    else if (b == 2) R[0] = _or[c] == null ? 1u : 0u;
                    else R[0] = _or[c] != null ? 1u : 0u;
                    return;
                case Thumb2HelperId.ObjMov: _or[b] = _or[c]; return;
                case Thumb2HelperId.ConstO: _or[b] = _rm.Code[c].Obj; return;
                default: throw new NotSupportedException("Helper " + id);
            }
        }
        catch (Exception ex) { SetThrown(ex); }
    }

    private void StoreTyped(int reg, int t, object v)
    {
        switch ((Jit.JType)t)
        {
            case Jit.JType.Int: _ir[reg] = Vm.AsInt(v); break;
            case Jit.JType.Long: _lr[reg] = Vm.AsLong(v); break;
            case Jit.JType.Float: _fr[reg] = Vm.AsFloat(v); break;
            case Jit.JType.Double: _dr[reg] = Vm.AsDouble(v); break;
            default: _or[reg] = v; break;
        }
    }

    private object LoadTyped(int reg, int t)
    {
        switch ((Jit.JType)t)
        {
            case Jit.JType.Int: return Vm.Box(_ir[reg]);
            case Jit.JType.Long: return _lr[reg];
            case Jit.JType.Float: return _fr[reg];
            case Jit.JType.Double: return _dr[reg];
            default: return _or[reg];
        }
    }

    private static uint ReadU32(byte[] buf, int off)
    {
        return (uint)(buf[off] | (buf[off + 1] << 8) | (buf[off + 2] << 16) | (buf[off + 3] << 24));
    }

    private static void WriteU32(byte[] buf, int off, uint v)
    {
        buf[off] = (byte)(v & 0xFFu);
        buf[off + 1] = (byte)((v >> 8) & 0xFFu);
        buf[off + 2] = (byte)((v >> 16) & 0xFFu);
        buf[off + 3] = (byte)((v >> 24) & 0xFFu);
    }
}
