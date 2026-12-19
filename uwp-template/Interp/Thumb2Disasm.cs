// Minimal ARM Thumb-2 disassembler for verifying and debugging emitted JIT code.
using System;
using System.Text;

namespace MicroEmu.Interp
{
    public static class Thumb2Disasm
    {
        private static readonly string[] RegNames =
        {
            "r0", "r1", "r2", "r3", "r4", "r5", "r6", "r7",
            "r8", "r9", "r10", "r11", "r12", "sp", "lr", "pc"
        };

        private static readonly string[] CondNames =
        {
            "eq", "ne", "cs", "cc", "mi", "pl", "vs", "vc",
            "hi", "ls", "ge", "lt", "gt", "le", "al", "nv"
        };

        private static readonly string[] ShiftNames = { "lsl", "lsr", "asr", "ror" };

        public static bool Is32Bit(ushort hw1)
        {
            uint top5 = (uint)hw1 >> 11;
            return top5 == 0x1D || top5 == 0x1E || top5 == 0x1F;
        }

        public static uint ExpandModImm(uint imm12)
        {
            uint sel = (imm12 >> 10) & 3u;
            if (sel == 0)
            {
                uint sub = (imm12 >> 8) & 3u;
                uint abc = imm12 & 0xFFu;
                switch (sub)
                {
                    case 0: return abc;
                    case 1: return (abc << 16) | abc;
                    case 2: return (abc << 24) | (abc << 8);
                    default: return abc | (abc << 8) | (abc << 16) | (abc << 24);
                }
            }
            uint unrot = 0x80u | (imm12 & 0x7Fu);
            int rot = (int)((imm12 >> 7) & 0x1Fu);
            return (unrot >> rot) | (unrot << (32 - rot));
        }

        public static string Disassemble(byte[] code, int maxBytes = -1)
        {
            var sb = new StringBuilder();
            int end = maxBytes >= 0 ? Math.Min(code.Length, maxBytes) : code.Length;
            int off = 0;
            while (off + 1 < end)
            {
                ushort hw1 = (ushort)(code[off] | (code[off + 1] << 8));
                if (Is32Bit(hw1) && off + 3 < end)
                {
                    ushort hw2 = (ushort)(code[off + 2] | (code[off + 3] << 8));
                    uint insn = ((uint)hw1 << 16) | hw2;
                    sb.AppendFormat("{0:X4}: {1:X4} {2:X4}  {3}\n", off, hw1, hw2, Decode32(insn, off));
                    off += 4;
                }
                else
                {
                    sb.AppendFormat("{0:X4}: {1:X4}       {2}\n", off, hw1, Decode16(hw1));
                    off += 2;
                }
            }
            return sb.ToString();
        }

        private static string Decode16(ushort hw)
        {
            if (hw == 0xBF00) return "nop";
            if ((hw & 0xFF00) == 0xBF00)
                return "it " + CondNames[(hw >> 4) & 0xF];
            if ((hw & 0xFF87) == 0x4700)
                return "bx " + RegNames[(hw >> 3) & 0xF];
            if ((hw & 0xFF87) == 0x4780)
                return "blx " + RegNames[(hw >> 3) & 0xF];
            if ((hw & 0xFF00) == 0x4600)
            {
                int rd = (hw & 7) | ((hw >> 4) & 8);
                int rm = (hw >> 3) & 0xF;
                return "mov " + RegNames[rd] + ", " + RegNames[rm];
            }
            return string.Format(".short 0x{0:X4}", hw);
        }

        private static string RegList(ushort mask)
        {
            var sb = new StringBuilder("{");
            bool first = true;
            for (int i = 0; i < 16; i++)
            {
                if ((mask & (1 << i)) != 0)
                {
                    if (!first) sb.Append(", ");
                    sb.Append(RegNames[i]);
                    first = false;
                }
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static int SignExtend(uint v, int bits)
        {
            int shift = 32 - bits;
            return (int)(v << shift) >> shift;
        }

        private static string Decode32(uint insn, int off)
        {
            if ((insn & 0xFFFF0000u) == 0xE92D0000u)
                return "push.w " + RegList((ushort)insn);
            if ((insn & 0xFFFF0000u) == 0xE8BD0000u)
                return "pop.w " + RegList((ushort)insn);

            // B.W (T4)
            if ((insn & 0xF800D000u) == 0xF0009000u)
            {
                uint s = (insn >> 26) & 1u;
                uint imm10 = (insn >> 16) & 0x3FFu;
                uint i1 = (insn >> 13) & 1u;
                uint i2 = (insn >> 11) & 1u;
                uint imm11 = insn & 0x7FFu;
                uint j1 = (~(i1 ^ s)) & 1u;
                uint j2 = (~(i2 ^ s)) & 1u;
                uint raw = (s << 24) | (j1 << 23) | (j2 << 22) | (imm10 << 12) | (imm11 << 1);
                int rel = SignExtend(raw, 25);
                return string.Format("b.w 0x{0:X4}", off + 4 + rel);
            }

            // B<cond>.W (T3)
            if ((insn & 0xF800D000u) == 0xF0008000u)
            {
                uint s = (insn >> 26) & 1u;
                uint cond = (insn >> 22) & 0xFu;
                uint imm6 = (insn >> 16) & 0x3Fu;
                uint j1 = (insn >> 13) & 1u;
                uint j2 = (insn >> 11) & 1u;
                uint imm11 = insn & 0x7FFu;
                uint raw = (s << 20) | (j2 << 19) | (j1 << 18) | (imm6 << 12) | (imm11 << 1);
                int rel = SignExtend(raw, 21);
                return string.Format("b{0}.w 0x{1:X4}", CondNames[cond], off + 4 + rel);
            }

            // MOVW / MOVT
            if ((insn & 0xFBF08000u) == 0xF2400000u || (insn & 0xFBF08000u) == 0xF2C00000u)
            {
                bool isTop = (insn & 0x00800000u) != 0;
                uint i = (insn >> 26) & 1u;
                uint imm4 = (insn >> 16) & 0xFu;
                uint imm3 = (insn >> 12) & 7u;
                uint rd = (insn >> 8) & 0xFu;
                uint imm8 = insn & 0xFFu;
                uint imm16 = (imm4 << 12) | (i << 11) | (imm3 << 8) | imm8;
                return string.Format("{0} {1}, #0x{2:X4}", isTop ? "movt" : "movw", RegNames[rd], imm16);
            }

            // ADDW / SUBW (imm12 plain)
            if ((insn & 0xFBF08000u) == 0xF2000000u || (insn & 0xFBF08000u) == 0xF2A00000u)
            {
                bool isSub = (insn & 0x00A00000u) == 0x00A00000u;
                uint i = (insn >> 26) & 1u;
                uint rn = (insn >> 16) & 0xFu;
                uint imm3 = (insn >> 12) & 7u;
                uint rd = (insn >> 8) & 0xFu;
                uint imm8 = insn & 0xFFu;
                uint imm12 = (i << 11) | (imm3 << 8) | imm8;
                return string.Format("{0}w {1}, {2}, #{3}", isSub ? "sub" : "add", RegNames[rd], RegNames[rn], imm12);
            }

            // Data processing (modified immediate)
            if ((insn & 0xFA008000u) == 0xF0000000u)
            {
                uint op = (insn >> 21) & 0xFu;
                uint s = (insn >> 20) & 1u;
                uint rn = (insn >> 16) & 0xFu;
                uint rd = (insn >> 8) & 0xFu;
                uint imm12 = (((insn >> 26) & 1u) << 11) | (((insn >> 12) & 7u) << 8) | (insn & 0xFFu);
                uint imm = ExpandModImm(imm12);
                if (op == 0 && rd == 15 && s == 1) return string.Format("tst.w {0}, #0x{1:X}", RegNames[rn], imm);
                if (op == 8 && rd == 15 && s == 1) return string.Format("cmn.w {0}, #0x{1:X}", RegNames[rn], imm);
                if (op == 13 && rd == 15 && s == 1) return string.Format("cmp.w {0}, #0x{1:X}", RegNames[rn], imm);
                if (op == 2 && rn == 15) return string.Format("mov.w {0}, #0x{1:X}", RegNames[rd], imm);
                if (op == 3 && rn == 15) return string.Format("mvn.w {0}, #0x{1:X}", RegNames[rd], imm);
                string[] ops = { "and", "bic", "orr", "orn", "eor", "?", "?", "?", "add", "?", "adc", "sbc", "?", "sub", "rsb", "?" };
                return string.Format("{0}{1}.w {2}, {3}, #0x{4:X}", ops[op], s == 1 ? "s" : "", RegNames[rd], RegNames[rn], imm);
            }

            // Data processing (shifted register)
            if ((insn & 0xFE008000u) == 0xEA000000u)
            {
                uint op = (insn >> 21) & 0xFu;
                uint s = (insn >> 20) & 1u;
                uint rn = (insn >> 16) & 0xFu;
                uint rd = (insn >> 8) & 0xFu;
                uint rm = insn & 0xFu;
                uint sh = (((insn >> 12) & 7u) << 2) | ((insn >> 6) & 3u);
                uint st = (insn >> 4) & 3u;
                if (op == 2 && rn == 15 && sh != 0)
                    return string.Format("{0}.w {1}, {2}, #{3}", ShiftNames[st], RegNames[rd], RegNames[rm], sh);
                if (op == 0 && rd == 15 && s == 1) return "tst.w " + RegNames[rn] + ", " + RegNames[rm];
                if (op == 8 && rd == 15 && s == 1) return "cmn.w " + RegNames[rn] + ", " + RegNames[rm];
                if (op == 13 && rd == 15 && s == 1) return "cmp.w " + RegNames[rn] + ", " + RegNames[rm];
                string[] ops = { "and", "bic", "orr", "mvn", "eor", "?", "?", "?", "add", "?", "adc", "sbc", "?", "sub", "rsb", "?" };
                string tail = sh != 0 ? (", " + ShiftNames[st] + " #" + sh) : "";
                return string.Format("{0}{1}.w {2}, {3}, {4}{5}", ops[op], s == 1 ? "s" : "", RegNames[rd], RegNames[rn], RegNames[rm], tail);
            }

            // LDR literal
            if ((insn & 0xFF7F0000u) == 0xF85F0000u)
            {
                bool up = (insn & 0x00800000u) != 0;
                uint rt = (insn >> 12) & 0xFu;
                int imm12 = (int)(insn & 0xFFFu);
                int pc = (off + 4) & ~3;
                int target = up ? pc + imm12 : pc - imm12;
                return string.Format("ldr.w {0}, [pc, #{1}{2}] ; @0x{3:X4}", RegNames[rt], up ? "" : "-", imm12, target);
            }

            // LDR/STR imm12
            if ((insn & 0xFFE00000u) == 0xF8C00000u)
            {
                bool isLdr = (insn & 0x00100000u) != 0;
                uint rn = (insn >> 16) & 0xFu;
                uint rt = (insn >> 12) & 0xFu;
                uint imm12 = insn & 0xFFFu;
                return string.Format("{0}.w {1}, [{2}, #{3}]", isLdr ? "ldr" : "str", RegNames[rt], RegNames[rn], imm12);
            }

            // LDR/STR negative imm8 (T4)
            if ((insn & 0xFFE00F00u) == 0xF8400C00u)
            {
                bool isLdr = (insn & 0x00100000u) != 0;
                uint rn = (insn >> 16) & 0xFu;
                uint rt = (insn >> 12) & 0xFu;
                uint imm8 = insn & 0xFFu;
                return string.Format("{0}.w {1}, [{2}, #-{3}]", isLdr ? "ldr" : "str", RegNames[rt], RegNames[rn], imm8);
            }

            // LDR/STR register shifted
            if ((insn & 0xFFE00FC0u) == 0xF8400000u)
            {
                bool isLdr = (insn & 0x00100000u) != 0;
                uint rn = (insn >> 16) & 0xFu;
                uint rt = (insn >> 12) & 0xFu;
                uint lsl = (insn >> 4) & 3u;
                uint rm = insn & 0xFu;
                return string.Format("{0}.w {1}, [{2}, {3}, lsl #{4}]", isLdr ? "ldr" : "str", RegNames[rt], RegNames[rn], RegNames[rm], lsl);
            }

            // LDRD / STRD
            if ((insn & 0xFF600000u) == 0xE9400000u)
            {
                bool up = (insn & 0x00800000u) != 0;
                bool isLdr = (insn & 0x00100000u) != 0;
                uint rn = (insn >> 16) & 0xFu;
                uint rt = (insn >> 12) & 0xFu;
                uint rt2 = (insn >> 8) & 0xFu;
                int disp = (int)(insn & 0xFFu) * 4;
                return string.Format("{0}d {1}, {2}, [{3}, #{4}{5}]", isLdr ? "ldr" : "str", RegNames[rt], RegNames[rt2], RegNames[rn], up ? "" : "-", disp);
            }

            // MUL / MLA / MLS
            if ((insn & 0xFFF0F0F0u) == 0xFB00F000u)
                return string.Format("mul {0}, {1}, {2}", RegNames[(insn >> 8) & 0xF], RegNames[(insn >> 16) & 0xF], RegNames[insn & 0xF]);
            if ((insn & 0xFFF000F0u) == 0xFB000000u)
                return string.Format("mla {0}, {1}, {2}, {3}", RegNames[(insn >> 8) & 0xF], RegNames[(insn >> 16) & 0xF], RegNames[insn & 0xF], RegNames[(insn >> 12) & 0xF]);
            if ((insn & 0xFFF000F0u) == 0xFB000010u)
                return string.Format("mls {0}, {1}, {2}, {3}", RegNames[(insn >> 8) & 0xF], RegNames[(insn >> 16) & 0xF], RegNames[insn & 0xF], RegNames[(insn >> 12) & 0xF]);
            if ((insn & 0xFFF000F0u) == 0xFB800000u)
                return string.Format("smull {0}, {1}, {2}, {3}", RegNames[(insn >> 12) & 0xF], RegNames[(insn >> 8) & 0xF], RegNames[(insn >> 16) & 0xF], RegNames[insn & 0xF]);

            // LSL/LSR/ASR/ROR register
            if ((insn & 0xFF90F0F0u) == 0xFA00F000u)
            {
                uint op = (insn >> 21) & 3u;
                return string.Format("{0}.w {1}, {2}, {3}", ShiftNames[op], RegNames[(insn >> 8) & 0xF], RegNames[(insn >> 16) & 0xF], RegNames[insn & 0xF]);
            }

            // SXTB/SXTH/UXTB/UXTH
            if ((insn & 0xFFFFF0F0u) == 0xFA4FF080u) return "sxtb.w " + RegNames[(insn >> 8) & 0xF] + ", " + RegNames[insn & 0xF];
            if ((insn & 0xFFFFF0F0u) == 0xFA0FF080u) return "sxth.w " + RegNames[(insn >> 8) & 0xF] + ", " + RegNames[insn & 0xF];
            if ((insn & 0xFFFFF0F0u) == 0xFA5FF080u) return "uxtb.w " + RegNames[(insn >> 8) & 0xF] + ", " + RegNames[insn & 0xF];
            if ((insn & 0xFFFFF0F0u) == 0xFA1FF080u) return "uxth.w " + RegNames[(insn >> 8) & 0xF] + ", " + RegNames[insn & 0xF];

            return string.Format(".word 0x{0:X8}", insn);
        }
    }
}
