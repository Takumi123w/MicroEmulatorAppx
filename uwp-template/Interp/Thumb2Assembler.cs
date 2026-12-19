// Pure ARM Thumb-2 (ARMv6T2 / ARMv7-A, zero ThumbEE) binary assembler.
// Ported in design from J2ME-for-WP phoneME_feature cpu/thumb2/Assembler_thumb2
// and BinaryAssembler_thumb2 (ENABLE_ARM_V7=false pure Thumb-2 mode).
// Includes the ldr_address(rd, 0) fix documented in J2ME-for-WP ISSUES.md:
// loading 0 always emits MOVW #0 instead of reading a constant/gp table slot.
// Zero unsafe, zero System.Reflection.Emit, C# 7.3 compatible for UWP.
using System;
using System.Collections.Generic;

namespace MicroEmu.Interp
{
    public enum ArmReg : byte
    {
        R0 = 0,
        R1 = 1,
        R2 = 2,
        R3 = 3,
        R4 = 4,
        R5 = 5,
        R6 = 6,
        R7 = 7,
        R8 = 8,
        R9 = 9,
        R10 = 10,
        R11 = 11,
        R12 = 12,
        SP = 13,
        LR = 14,
        PC = 15
    }

    public enum ArmCond : byte
    {
        EQ = 0,  // Equal (Z == 1)
        NE = 1,  // Not equal (Z == 0)
        CS = 2,  // Carry set / unsigned >= (C == 1)
        CC = 3,  // Carry clear / unsigned < (C == 0)
        MI = 4,  // Negative (N == 1)
        PL = 5,  // Positive or zero (N == 0)
        VS = 6,  // Overflow (V == 1)
        VC = 7,  // No overflow (V == 0)
        HI = 8,  // Unsigned > (C == 1 && Z == 0)
        LS = 9,  // Unsigned <= (C == 0 || Z == 1)
        GE = 10, // Signed >= (N == V)
        LT = 11, // Signed < (N != V)
        GT = 12, // Signed > (Z == 0 && N == V)
        LE = 13, // Signed <= (Z == 1 || N != V)
        AL = 14  // Always
    }

    public enum ArmShift : byte
    {
        LSL = 0,
        LSR = 1,
        ASR = 2,
        ROR = 3
    }

    public sealed class Thumb2Label
    {
        internal int Position = -1; // >= 0 when bound
        internal readonly List<BranchFixup> Fixups = new List<BranchFixup>();

        public bool IsBound { get { return Position >= 0; } }
    }

    internal struct BranchFixup
    {
        public int Offset;    // byte offset of the branch instruction
        public ArmCond Cond;  // AL = unconditional B.W (T4), else B<cond>.W (T3)
        public bool IsLitLdr; // true = LDR.W Rt, [PC, #offset] literal fixup
        public byte Rt;       // target register for literal fixup
    }

    internal struct LiteralEntry
    {
        public int Value;
        public Thumb2Label Label;
    }

    public sealed class Thumb2Assembler
    {
        private byte[] _buf;
        private int _pos;
        private readonly List<LiteralEntry> _pendingLiterals = new List<LiteralEntry>();
        private readonly Dictionary<int, Thumb2Label> _literalMap = new Dictionary<int, Thumb2Label>();

        public Thumb2Assembler(int initialCapacity = 512)
        {
            _buf = new byte[Math.Max(64, initialCapacity)];
            _pos = 0;
        }

        public int Position { get { return _pos; } }

        public Thumb2Label CreateLabel()
        {
            return new Thumb2Label();
        }

        private void EnsureCapacity(int extra)
        {
            int need = _pos + extra;
            if (need <= _buf.Length) return;
            int newCap = _buf.Length * 2;
            while (newCap < need) newCap *= 2;
            var next = new byte[newCap];
            Buffer.BlockCopy(_buf, 0, next, 0, _pos);
            _buf = next;
        }

        public void Emit16(ushort hw)
        {
            EnsureCapacity(2);
            _buf[_pos] = (byte)(hw & 0xFF);
            _buf[_pos + 1] = (byte)((hw >> 8) & 0xFF);
            _pos += 2;
        }

        // Thumb-2 32-bit instruction encoding: high halfword first in memory.
        public void Emit32(uint insn)
        {
            Emit16((ushort)(insn >> 16));
            Emit16((ushort)(insn & 0xFFFF));
        }

        private void Patch32At(int offset, uint insn)
        {
            ushort hw1 = (ushort)(insn >> 16);
            ushort hw2 = (ushort)(insn & 0xFFFF);
            _buf[offset] = (byte)(hw1 & 0xFF);
            _buf[offset + 1] = (byte)((hw1 >> 8) & 0xFF);
            _buf[offset + 2] = (byte)(hw2 & 0xFF);
            _buf[offset + 3] = (byte)((hw2 >> 8) & 0xFF);
        }

        public void EmitWordData(int word)
        {
            EnsureCapacity(4);
            uint u = (uint)word;
            _buf[_pos] = (byte)(u & 0xFF);
            _buf[_pos + 1] = (byte)((u >> 8) & 0xFF);
            _buf[_pos + 2] = (byte)((u >> 16) & 0xFF);
            _buf[_pos + 3] = (byte)((u >> 24) & 0xFF);
            _pos += 4;
        }

        public void Align4()
        {
            if ((_pos & 3) != 0) Nop();
        }

        public byte[] ToArray()
        {
            FlushLiterals();
            var result = new byte[_pos];
            Buffer.BlockCopy(_buf, 0, result, 0, _pos);
            return result;
        }

        // ---------- Label binding and fixups ----------

        public void Bind(Thumb2Label label)
        {
            if (label.IsBound) throw new InvalidOperationException("Thumb2Label already bound");
            label.Position = _pos;
            for (int i = 0; i < label.Fixups.Count; i++)
            {
                var fx = label.Fixups[i];
                if (fx.IsLitLdr)
                    PatchLiteralLoad(fx.Offset, (ArmReg)fx.Rt, label.Position);
                else
                    PatchBranch(fx.Offset, fx.Cond, label.Position);
            }
            label.Fixups.Clear();
        }

        private void PatchBranch(int instrOff, ArmCond cond, int targetOff)
        {
            // Thumb PC during branch execution is instrOff + 4.
            int rel = targetOff - (instrOff + 4);
            if ((rel & 1) != 0) throw new InvalidOperationException("Unaligned Thumb-2 branch target");
            if (cond == ArmCond.AL)
                Patch32At(instrOff, EncodeBranchT4(rel));
            else
                Patch32At(instrOff, EncodeCondBranchT3(cond, rel));
        }

        private void PatchLiteralLoad(int instrOff, ArmReg rt, int litOff)
        {
            // Thumb PC aligned down to 4 bytes: Align(instrOff + 4, 4).
            int pc = (instrOff + 4) & ~3;
            int rel = litOff - pc;
            if (rel <= -4096 || rel >= 4096)
                throw new InvalidOperationException("Thumb-2 literal pool out of range: " + rel);
            uint u = rel >= 0 ? 1u : 0u;
            uint imm12 = (uint)(rel >= 0 ? rel : -rel);
            uint insn = 0xF85F0000u | (u << 23) | ((uint)rt << 12) | imm12;
            Patch32At(instrOff, insn);
        }

        // B.W encoding T4 (unconditional, +/-16 MB range)
        private static uint EncodeBranchT4(int rel)
        {
            if (rel < -16777216 || rel > 16777214)
                throw new InvalidOperationException("Thumb-2 B.W out of range: " + rel);
            uint u = (uint)rel;
            uint s = (u >> 24) & 1u;
            uint i1 = (~((u >> 23) ^ s)) & 1u;
            uint i2 = (~((u >> 22) ^ s)) & 1u;
            uint imm10 = (u >> 12) & 0x3FFu;
            uint imm11 = (u >> 1) & 0x7FFu;
            uint hw1 = 0xF000u | (s << 10) | imm10;
            uint hw2 = 0x9000u | (i1 << 13) | (i2 << 11) | imm11;
            return (hw1 << 16) | hw2;
        }

        // B<cond>.W encoding T3 (conditional, +/-1 MB range)
        // Note: T3 uses J1/J2 directly (NOT inverted like T4):
        // imm32 = SignExtend(S:J2:J1:imm6:imm11:'0', 32)
        private static uint EncodeCondBranchT3(ArmCond cond, int rel)
        {
            if (rel < -1048576 || rel > 1048574)
                throw new InvalidOperationException("Thumb-2 B<cond>.W out of range: " + rel);
            uint u = (uint)rel;
            uint s = (u >> 20) & 1u;
            uint j2 = (u >> 19) & 1u;
            uint j1 = (u >> 18) & 1u;
            uint imm6 = (u >> 12) & 0x3Fu;
            uint imm11 = (u >> 1) & 0x7FFu;
            uint hw1 = 0xF000u | (s << 10) | ((uint)cond << 6) | imm6;
            uint hw2 = 0x8000u | (j1 << 13) | (j2 << 11) | imm11;
            return (hw1 << 16) | hw2;
        }

        // ---------- Literal pool (explicitly avoids ldr_address(0) gp-table bug) ----------

        public void LdrLiteral(ArmReg rt, int imm32)
        {
            if (imm32 == 0)
            {
                // Explicitly emit MOVW #0 per J2ME-for-WP ISSUES.md fix.
                MovW(rt, 0);
                return;
            }
            Thumb2Label label;
            if (!_literalMap.TryGetValue(imm32, out label))
            {
                label = CreateLabel();
                _literalMap[imm32] = label;
                _pendingLiterals.Add(new LiteralEntry { Value = imm32, Label = label });
            }
            int instrOff = _pos;
            Emit32(0xF8DF0000u | ((uint)rt << 12)); // placeholder LDR.W rt, [pc, #0]
            if (label.IsBound)
                PatchLiteralLoad(instrOff, rt, label.Position);
            else
                label.Fixups.Add(new BranchFixup { Offset = instrOff, IsLitLdr = true, Rt = (byte)rt });
        }

        public void FlushLiterals()
        {
            if (_pendingLiterals.Count == 0) return;
            Align4();
            for (int i = 0; i < _pendingLiterals.Count; i++)
            {
                var entry = _pendingLiterals[i];
                Bind(entry.Label);
                EmitWordData(entry.Value);
            }
            _pendingLiterals.Clear();
            _literalMap.Clear();
        }

        // Flush literals inline when code gets large enough to threaten the +/-4095 PC-rel limit.
        public void MaybeFlushLiterals()
        {
            if (_pendingLiterals.Count == 0) return;
            int firstOff = _pendingLiterals[0].Label.Fixups.Count > 0 ? _pendingLiterals[0].Label.Fixups[0].Offset : _pos;
            if (_pos - firstOff > 2048 || _pendingLiterals.Count >= 64)
            {
                var skip = CreateLabel();
                B(skip);
                FlushLiterals();
                Bind(skip);
            }
        }

        // ---------- Modified immediate encoder (ThumbExpandImm) ----------

        public static bool TryEncodeModImm(uint imm, out uint encoded)
        {
            // Case 1: 0x000000XY
            if ((imm & 0xFFFFFF00u) == 0)
            {
                encoded = imm;
                return true;
            }
            // Case 2: 0x00XY00XY
            uint b0 = imm & 0xFFu;
            if (imm == ((b0 << 16) | b0))
            {
                encoded = (1u << 8) | b0;
                return true;
            }
            // Case 3: 0xXY00XY00
            uint b1 = (imm >> 8) & 0xFFu;
            if (imm == ((b1 << 24) | (b1 << 8)))
            {
                encoded = (2u << 8) | b1;
                return true;
            }
            // Case 4: 0xXYXYXYXY
            if (imm == (b0 | (b0 << 8) | (b0 << 16) | (b0 << 24)))
            {
                encoded = (3u << 8) | b0;
                return true;
            }
            // Case 5: rotated 8-bit value 1xxxxxxx
            for (int r = 8; r < 32; r++)
            {
                uint rot = (imm << r) | (imm >> (32 - r));
                if ((rot & 0xFFFFFF00u) == 0 && (rot & 0x80u) != 0)
                {
                    encoded = ((uint)r << 7) | (rot & 0x7Fu);
                    return true;
                }
            }
            encoded = 0;
            return false;
        }

        private void EmitModImm(uint opBase, bool setFlags, ArmReg rn, ArmReg rd, uint imm12Enc)
        {
            uint i = (imm12Enc >> 11) & 1u;
            uint imm3 = (imm12Enc >> 8) & 7u;
            uint imm8 = imm12Enc & 0xFFu;
            uint insn = opBase | (i << 26) | (setFlags ? (1u << 20) : 0u) | ((uint)rn << 16) | (imm3 << 12) | ((uint)rd << 8) | imm8;
            Emit32(insn);
        }

        // ---------- Misc / System / Stack ----------

        public void Nop() { Emit16(0xBF00); }

        public void Push(ushort regMask)
        {
            Emit32(0xE92D0000u | regMask);
        }

        public void Pop(ushort regMask)
        {
            Emit32(0xE8BD0000u | regMask);
        }

        public static ushort RegBit(ArmReg r) { return (ushort)(1 << (int)r); }

        public void It(ArmCond cond, byte mask = 0x8)
        {
            Emit16((ushort)(0xBF00 | ((int)cond << 4) | (mask & 0xF)));
        }

        public void Bx(ArmReg rm) { Emit16((ushort)(0x4700 | ((int)rm << 3))); }
        public void Blx(ArmReg rm) { Emit16((ushort)(0x4780 | ((int)rm << 3))); }

        // ---------- Branches ----------

        public void B(Thumb2Label label)
        {
            B(ArmCond.AL, label);
        }

        public void B(ArmCond cond, Thumb2Label label)
        {
            int instrOff = _pos;
            if (label.IsBound)
            {
                int rel = label.Position - (instrOff + 4);
                Emit32(cond == ArmCond.AL ? EncodeBranchT4(rel) : EncodeCondBranchT3(cond, rel));
            }
            else
            {
                Emit32(cond == ArmCond.AL ? 0xF0009000u : (0xF0008000u | ((uint)cond << 22)));
                label.Fixups.Add(new BranchFixup { Offset = instrOff, Cond = cond, IsLitLdr = false });
            }
        }

        // ---------- Move / Immediate building ----------

        public void Mov(ArmReg rd, ArmReg rm)
        {
            if (rd == rm) return;
            Emit16((ushort)(0x4600 | (((int)rd & 8) << 4) | ((int)rm << 3) | ((int)rd & 7)));
        }

        // MOVW Rd, #imm16 (T3) — zero-extends to 32 bits, never modifies flags.
        public void MovW(ArmReg rd, ushort imm16)
        {
            uint imm4 = ((uint)imm16 >> 12) & 0xFu;
            uint i = ((uint)imm16 >> 11) & 1u;
            uint imm3 = ((uint)imm16 >> 8) & 7u;
            uint imm8 = (uint)imm16 & 0xFFu;
            uint hw1 = 0xF240u | (i << 10) | imm4;
            uint hw2 = (imm3 << 12) | ((uint)rd << 8) | imm8;
            Emit32((hw1 << 16) | hw2);
        }

        // MOVT Rd, #imm16 (T1) — sets top 16 bits, preserves low 16 bits.
        public void MovT(ArmReg rd, ushort imm16)
        {
            uint imm4 = ((uint)imm16 >> 12) & 0xFu;
            uint i = ((uint)imm16 >> 11) & 1u;
            uint imm3 = ((uint)imm16 >> 8) & 7u;
            uint imm8 = (uint)imm16 & 0xFFu;
            uint hw1 = 0xF2C0u | (i << 10) | imm4;
            uint hw2 = (imm3 << 12) | ((uint)rd << 8) | imm8;
            Emit32((hw1 << 16) | hw2);
        }

        public void MovImm32(ArmReg rd, int value)
        {
            uint u = (uint)value;
            if ((u & 0xFFFF0000u) == 0)
            {
                MovW(rd, (ushort)u);
                return;
            }
            uint enc;
            if (TryEncodeModImm(u, out enc))
            {
                EmitModImm(0xF04F0000u, false, (ArmReg)15, rd, enc); // MOV.W rd, #imm
                return;
            }
            if (TryEncodeModImm(~u, out enc))
            {
                EmitModImm(0xF06F0000u, false, (ArmReg)15, rd, enc); // MVN.W rd, #~imm
                return;
            }
            MovW(rd, (ushort)(u & 0xFFFFu));
            MovT(rd, (ushort)(u >> 16));
        }

        // ---------- ALU (register) ----------

        private void EmitAluReg(uint opBase, bool setFlags, ArmReg rd, ArmReg rn, ArmReg rm, ArmShift shift = ArmShift.LSL, int shiftAmt = 0)
        {
            uint imm3 = ((uint)shiftAmt >> 2) & 7u;
            uint imm2 = (uint)shiftAmt & 3u;
            uint insn = opBase | (setFlags ? (1u << 20) : 0u) | ((uint)rn << 16) | (imm3 << 12) | ((uint)rd << 8) | (imm2 << 6) | ((uint)shift << 4) | (uint)rm;
            Emit32(insn);
        }

        public void Add(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEB000000u, setFlags, rd, rn, rm); }
        public void Adc(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEB400000u, setFlags, rd, rn, rm); }
        public void Sub(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEBA00000u, setFlags, rd, rn, rm); }
        public void Sbc(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEB600000u, setFlags, rd, rn, rm); }
        public void Rsb(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEBC00000u, setFlags, rd, rn, rm); }
        public void And(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEA000000u, setFlags, rd, rn, rm); }
        public void Bic(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEA200000u, setFlags, rd, rn, rm); }
        public void Orr(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEA400000u, setFlags, rd, rn, rm); }
        public void Eor(ArmReg rd, ArmReg rn, ArmReg rm, bool setFlags = false) { EmitAluReg(0xEA800000u, setFlags, rd, rn, rm); }
        public void Mvn(ArmReg rd, ArmReg rm) { EmitAluReg(0xEA600000u, false, rd, ArmReg.PC, rm); }

        public void AddShifted(ArmReg rd, ArmReg rn, ArmReg rm, ArmShift shift, int amt) { EmitAluReg(0xEB000000u, false, rd, rn, rm, shift, amt); }
        public void SubShifted(ArmReg rd, ArmReg rn, ArmReg rm, ArmShift shift, int amt) { EmitAluReg(0xEBA00000u, false, rd, rn, rm, shift, amt); }

        public void Neg(ArmReg rd, ArmReg rn, bool setFlags = false)
        {
            EmitModImm(0xF1C00000u, setFlags, rn, rd, 0); // RSB rd, rn, #0
        }

        public void Cmp(ArmReg rn, ArmReg rm) { EmitAluReg(0xEBA00000u, true, ArmReg.PC, rn, rm); }
        public void Cmn(ArmReg rn, ArmReg rm) { EmitAluReg(0xEB000000u, true, ArmReg.PC, rn, rm); }
        public void Tst(ArmReg rn, ArmReg rm) { EmitAluReg(0xEA000000u, true, ArmReg.PC, rn, rm); }

        // ---------- ALU (immediate) ----------

        public void AddImm(ArmReg rd, ArmReg rn, int imm, ArmReg scratch = ArmReg.R12)
        {
            if (imm == 0) { Mov(rd, rn); return; }
            if (imm > 0 && imm <= 4095)
            {
                uint u = (uint)imm;
                uint i = (u >> 11) & 1u;
                uint imm3 = (u >> 8) & 7u;
                uint imm8 = u & 0xFFu;
                Emit32(0xF2000000u | (i << 26) | ((uint)rn << 16) | (imm3 << 12) | ((uint)rd << 8) | imm8); // ADDW
                return;
            }
            if (imm < 0 && imm >= -4095)
            {
                uint u = (uint)(-imm);
                uint i = (u >> 11) & 1u;
                uint imm3 = (u >> 8) & 7u;
                uint imm8 = u & 0xFFu;
                Emit32(0xF2A00000u | (i << 26) | ((uint)rn << 16) | (imm3 << 12) | ((uint)rd << 8) | imm8); // SUBW
                return;
            }
            uint enc;
            if (TryEncodeModImm((uint)imm, out enc))
            {
                EmitModImm(0xF1000000u, false, rn, rd, enc);
                return;
            }
            if (TryEncodeModImm((uint)(-(long)imm), out enc) && imm != int.MinValue)
            {
                EmitModImm(0xF1A00000u, false, rn, rd, enc);
                return;
            }
            if (scratch == rn) throw new ArgumentException("scratch cannot alias rn");
            MovImm32(scratch, imm);
            Add(rd, rn, scratch);
        }

        public void SubImm(ArmReg rd, ArmReg rn, int imm, ArmReg scratch = ArmReg.R12)
        {
            if (imm == int.MinValue)
            {
                if (scratch == rn) throw new ArgumentException("scratch cannot alias rn");
                MovImm32(scratch, imm);
                Sub(rd, rn, scratch);
                return;
            }
            AddImm(rd, rn, -imm, scratch);
        }

        public void AndImm(ArmReg rd, ArmReg rn, int imm, ArmReg scratch = ArmReg.R12)
        {
            uint enc;
            if (TryEncodeModImm((uint)imm, out enc))
            {
                EmitModImm(0xF0000000u, false, rn, rd, enc);
                return;
            }
            if (TryEncodeModImm(~(uint)imm, out enc))
            {
                EmitModImm(0xF0200000u, false, rn, rd, enc); // BIC
                return;
            }
            if (scratch == rn) throw new ArgumentException("scratch cannot alias rn");
            MovImm32(scratch, imm);
            And(rd, rn, scratch);
        }

        public void OrrImm(ArmReg rd, ArmReg rn, int imm, ArmReg scratch = ArmReg.R12)
        {
            uint enc;
            if (TryEncodeModImm((uint)imm, out enc))
            {
                EmitModImm(0xF0400000u, false, rn, rd, enc);
                return;
            }
            if (scratch == rn) throw new ArgumentException("scratch cannot alias rn");
            MovImm32(scratch, imm);
            Orr(rd, rn, scratch);
        }

        public void EorImm(ArmReg rd, ArmReg rn, int imm, ArmReg scratch = ArmReg.R12)
        {
            uint enc;
            if (TryEncodeModImm((uint)imm, out enc))
            {
                EmitModImm(0xF0800000u, false, rn, rd, enc);
                return;
            }
            if (scratch == rn) throw new ArgumentException("scratch cannot alias rn");
            MovImm32(scratch, imm);
            Eor(rd, rn, scratch);
        }

        public void CmpImm(ArmReg rn, int imm, ArmReg scratch = ArmReg.R12)
        {
            uint enc;
            if (TryEncodeModImm((uint)imm, out enc))
            {
                EmitModImm(0xF1B00000u, false, rn, ArmReg.PC, enc); // CMP.W (S already set in F1B0)
                return;
            }
            if (imm != int.MinValue && TryEncodeModImm((uint)(-imm), out enc))
            {
                EmitModImm(0xF1100000u, false, rn, ArmReg.PC, enc); // CMN.W
                return;
            }
            if (scratch == rn) throw new ArgumentException("scratch cannot alias rn");
            MovImm32(scratch, imm);
            Cmp(rn, scratch);
        }

        public void TstImm(ArmReg rn, int imm, ArmReg scratch = ArmReg.R12)
        {
            uint enc;
            if (TryEncodeModImm((uint)imm, out enc))
            {
                EmitModImm(0xF0100000u, false, rn, ArmReg.PC, enc); // TST.W
                return;
            }
            if (scratch == rn) throw new ArgumentException("scratch cannot alias rn");
            MovImm32(scratch, imm);
            Tst(rn, scratch);
        }

        public void RsbImm(ArmReg rd, ArmReg rn, int imm, bool setFlags = false)
        {
            uint enc;
            if (!TryEncodeModImm((uint)imm, out enc))
                throw new ArgumentOutOfRangeException("imm");
            EmitModImm(0xF1C00000u, setFlags, rn, rd, enc);
        }

        public void AdcImm(ArmReg rd, ArmReg rn, int imm, bool setFlags = false)
        {
            uint enc;
            if (!TryEncodeModImm((uint)imm, out enc))
                throw new ArgumentOutOfRangeException("imm");
            EmitModImm(0xF1400000u, setFlags, rn, rd, enc);
        }

        public void SbcImm(ArmReg rd, ArmReg rn, int imm, bool setFlags = false)
        {
            uint enc;
            if (!TryEncodeModImm((uint)imm, out enc))
                throw new ArgumentOutOfRangeException("imm");
            EmitModImm(0xF1600000u, setFlags, rn, rd, enc);
        }

        // ---------- Multiply ----------

        public void Mul(ArmReg rd, ArmReg rn, ArmReg rm)
        {
            Emit32(0xFB00F000u | ((uint)rn << 16) | ((uint)rd << 8) | (uint)rm);
        }

        public void Mla(ArmReg rd, ArmReg rn, ArmReg rm, ArmReg ra)
        {
            Emit32(0xFB000000u | ((uint)rn << 16) | ((uint)ra << 12) | ((uint)rd << 8) | (uint)rm);
        }

        public void Mls(ArmReg rd, ArmReg rn, ArmReg rm, ArmReg ra)
        {
            Emit32(0xFB000010u | ((uint)rn << 16) | ((uint)ra << 12) | ((uint)rd << 8) | (uint)rm);
        }

        public void Smull(ArmReg rdLo, ArmReg rdHi, ArmReg rn, ArmReg rm)
        {
            Emit32(0xFB800000u | ((uint)rn << 16) | ((uint)rdLo << 12) | ((uint)rdHi << 8) | (uint)rm);
        }

        // ---------- Shifts (immediate & register) ----------

        public void LslImm(ArmReg rd, ArmReg rm, int amt)
        {
            amt &= 31;
            if (amt == 0) { Mov(rd, rm); return; }
            EmitAluReg(0xEA4F0000u, false, rd, ArmReg.PC, rm, ArmShift.LSL, amt);
        }

        public void LsrImm(ArmReg rd, ArmReg rm, int amt)
        {
            amt &= 31;
            if (amt == 0) { Mov(rd, rm); return; }
            EmitAluReg(0xEA4F0000u, false, rd, ArmReg.PC, rm, ArmShift.LSR, amt);
        }

        public void AsrImm(ArmReg rd, ArmReg rm, int amt)
        {
            amt &= 31;
            if (amt == 0) { Mov(rd, rm); return; }
            EmitAluReg(0xEA4F0000u, false, rd, ArmReg.PC, rm, ArmShift.ASR, amt);
        }

        public void Lsl(ArmReg rd, ArmReg rn, ArmReg rm)
        {
            Emit32(0xFA00F000u | ((uint)rn << 16) | ((uint)rd << 8) | (uint)rm);
        }

        public void Lsr(ArmReg rd, ArmReg rn, ArmReg rm)
        {
            Emit32(0xFA20F000u | ((uint)rn << 16) | ((uint)rd << 8) | (uint)rm);
        }

        public void Asr(ArmReg rd, ArmReg rn, ArmReg rm)
        {
            Emit32(0xFA40F000u | ((uint)rn << 16) | ((uint)rd << 8) | (uint)rm);
        }

        public void Ror(ArmReg rd, ArmReg rn, ArmReg rm)
        {
            Emit32(0xFA60F000u | ((uint)rn << 16) | ((uint)rd << 8) | (uint)rm);
        }

        // ---------- Sign / zero extend ----------

        public void Sxtb(ArmReg rd, ArmReg rm) { Emit32(0xFA4FF080u | ((uint)rd << 8) | (uint)rm); }
        public void Sxth(ArmReg rd, ArmReg rm) { Emit32(0xFA0FF080u | ((uint)rd << 8) | (uint)rm); }
        public void Uxtb(ArmReg rd, ArmReg rm) { Emit32(0xFA5FF080u | ((uint)rd << 8) | (uint)rm); }
        public void Uxth(ArmReg rd, ArmReg rm) { Emit32(0xFA1FF080u | ((uint)rd << 8) | (uint)rm); }

        // ---------- Memory (Word / Doubleword / Half / Byte) ----------

        public void Ldr(ArmReg rt, ArmReg rn, int offset = 0, ArmReg scratch = ArmReg.R12)
        {
            if (offset >= 0 && offset <= 4095)
            {
                Emit32(0xF8D00000u | ((uint)rn << 16) | ((uint)rt << 12) | (uint)offset);
            }
            else if (offset < 0 && offset >= -255)
            {
                Emit32(0xF8500C00u | ((uint)rn << 16) | ((uint)rt << 12) | (uint)(-offset));
            }
            else
            {
                if (scratch == rn) throw new ArgumentException("scratch cannot alias rn");
                MovImm32(scratch, offset);
                LdrReg(rt, rn, scratch, 0);
            }
        }

        public void Str(ArmReg rt, ArmReg rn, int offset = 0, ArmReg scratch = ArmReg.R12)
        {
            if (offset >= 0 && offset <= 4095)
            {
                Emit32(0xF8C00000u | ((uint)rn << 16) | ((uint)rt << 12) | (uint)offset);
            }
            else if (offset < 0 && offset >= -255)
            {
                Emit32(0xF8400C00u | ((uint)rn << 16) | ((uint)rt << 12) | (uint)(-offset));
            }
            else
            {
                if (scratch == rn || scratch == rt) throw new ArgumentException("scratch cannot alias rn or rt");
                MovImm32(scratch, offset);
                StrReg(rt, rn, scratch, 0);
            }
        }

        public void LdrReg(ArmReg rt, ArmReg rn, ArmReg rm, int lsl = 0)
        {
            Emit32(0xF8500000u | ((uint)rn << 16) | ((uint)rt << 12) | ((uint)(lsl & 3) << 4) | (uint)rm);
        }

        public void StrReg(ArmReg rt, ArmReg rn, ArmReg rm, int lsl = 0)
        {
            Emit32(0xF8400000u | ((uint)rn << 16) | ((uint)rt << 12) | ((uint)(lsl & 3) << 4) | (uint)rm);
        }

        public void Ldrd(ArmReg rt, ArmReg rt2, ArmReg rn, int offset)
        {
            if ((offset & 3) != 0 || offset <= -1024 || offset >= 1024)
                throw new ArgumentOutOfRangeException("offset");
            uint u = offset >= 0 ? 1u : 0u;
            uint imm8 = (uint)(Math.Abs(offset) >> 2);
            Emit32(0xE9500000u | (u << 23) | ((uint)rn << 16) | ((uint)rt << 12) | ((uint)rt2 << 8) | imm8);
        }

        public void Strd(ArmReg rt, ArmReg rt2, ArmReg rn, int offset)
        {
            if ((offset & 3) != 0 || offset <= -1024 || offset >= 1024)
                throw new ArgumentOutOfRangeException("offset");
            uint u = offset >= 0 ? 1u : 0u;
            uint imm8 = (uint)(Math.Abs(offset) >> 2);
            Emit32(0xE9400000u | (u << 23) | ((uint)rn << 16) | ((uint)rt << 12) | ((uint)rt2 << 8) | imm8);
        }

        // Conditional move via IT + MOV (pure Thumb-2)
        public void CMov(ArmCond cond, ArmReg rd, ArmReg rm)
        {
            It(cond);
            Mov(rd, rm);
        }
    }
}
