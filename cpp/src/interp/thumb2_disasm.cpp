#include "interp/thumb2_disasm.hpp"

#include <algorithm>
#include <cstddef>

namespace microemu::interp {

namespace {

constexpr const char* kRegNames[16] = {
    "r0", "r1", "r2", "r3", "r4", "r5", "r6", "r7",
    "r8", "r9", "r10", "r11", "r12", "sp", "lr", "pc"};

constexpr const char* kCondNames[16] = {
    "eq", "ne", "cs", "cc", "mi", "pl", "vs", "vc",
    "hi", "ls", "ge", "lt", "gt", "le", "al", "nv"};

constexpr const char* kShiftNames[4] = {"lsl", "lsr", "asr", "ror"};

// Uppercase hex, zero-padded to at least min_width digits (C# "X<n>" semantics).
std::string hex(std::uint32_t v, int min_width) {
    static constexpr char digits[] = "0123456789ABCDEF";
    std::string s;
    do {
        s.insert(s.begin(), digits[v & 0xFu]);
        v >>= 4;
    } while (v != 0);
    while (static_cast<int>(s.size()) < min_width) s.insert(s.begin(), '0');
    return s;
}

std::string dec(std::uint32_t v) { return std::to_string(v); }

std::string reg(std::uint32_t idx) { return kRegNames[idx & 0xFu]; }

std::string cond_name(std::uint32_t idx) { return kCondNames[idx & 0xFu]; }

std::string shift_name(std::uint32_t idx) { return kShiftNames[idx & 3u]; }

// Operand table indexed by the 4-bit opcode field; "?" entries are unassigned.
constexpr const char* kModImmOps[16] = {
    "and", "bic", "orr", "orn", "eor", "?", "?", "?", "add", "?", "adc", "sbc", "?", "sub", "rsb", "?"};

constexpr const char* kShiftedOps[16] = {
    "and", "bic", "orr", "mvn", "eor", "?", "?", "?", "add", "?", "adc", "sbc", "?", "sub", "rsb", "?"};

}  // namespace

bool thumb2_disasm::is_32bit(std::uint16_t hw1) noexcept {
    const std::uint32_t top5 = static_cast<std::uint32_t>(hw1) >> 11;
    return top5 == 0x1Du || top5 == 0x1Eu || top5 == 0x1Fu;
}

std::uint32_t thumb2_disasm::expand_mod_imm(std::uint32_t imm12) noexcept {
    const std::uint32_t sel = (imm12 >> 10) & 3u;
    if (sel == 0) {
        const std::uint32_t sub = (imm12 >> 8) & 3u;
        const std::uint32_t abc = imm12 & 0xFFu;
        switch (sub) {
            case 0: return abc;
            case 1: return (abc << 16) | abc;
            case 2: return (abc << 24) | (abc << 8);
            default: return abc | (abc << 8) | (abc << 16) | (abc << 24);
        }
    }
    // sel != 0 implies bit 11 or bit 10 is set, so rot is always in 8..31 and both shifts are in range.
    const std::uint32_t unrot = 0x80u | (imm12 & 0x7Fu);
    const std::uint32_t rot = (imm12 >> 7) & 0x1Fu;
    return (unrot >> rot) | (unrot << (32u - rot));
}

std::string thumb2_disasm::disassemble(const std::vector<std::uint8_t>& code, int max_bytes) {
    std::string out;
    const std::size_t end = max_bytes >= 0
                                ? std::min(code.size(), static_cast<std::size_t>(max_bytes))
                                : code.size();
    std::size_t off = 0;
    while (off + 1 < end) {
        const auto hw1 = static_cast<std::uint16_t>(code[off] | (code[off + 1] << 8));
        if (is_32bit(hw1) && off + 3 < end) {
            const auto hw2 = static_cast<std::uint16_t>(code[off + 2] | (code[off + 3] << 8));
            const std::uint32_t insn = (static_cast<std::uint32_t>(hw1) << 16) | hw2;
            out += hex(static_cast<std::uint32_t>(off), 4) + ": " + hex(hw1, 4) + " " + hex(hw2, 4) + "  " +
                   decode32(insn, static_cast<int>(off)) + "\n";
            off += 4;
        } else {
            out += hex(static_cast<std::uint32_t>(off), 4) + ": " + hex(hw1, 4) + "       " + decode16(hw1) + "\n";
            off += 2;
        }
    }
    return out;
}

std::string thumb2_disasm::decode16(std::uint16_t hw) {
    if (hw == 0xBF00) return "nop";
    if ((hw & 0xFF00) == 0xBF00) return "it " + cond_name((hw >> 4) & 0xFu);
    if ((hw & 0xFF87) == 0x4700) return "bx " + reg((hw >> 3) & 0xFu);
    if ((hw & 0xFF87) == 0x4780) return "blx " + reg((hw >> 3) & 0xFu);
    if ((hw & 0xFF00) == 0x4600) {
        const std::uint32_t rd = static_cast<std::uint32_t>(hw & 7) | ((static_cast<std::uint32_t>(hw) >> 4) & 8u);
        const std::uint32_t rm = (static_cast<std::uint32_t>(hw) >> 3) & 0xFu;
        return "mov " + reg(rd) + ", " + reg(rm);
    }
    return ".short 0x" + hex(hw, 4);
}

std::string thumb2_disasm::reg_list(std::uint16_t mask) {
    std::string s = "{";
    bool first = true;
    for (std::uint32_t i = 0; i < 16; ++i) {
        if ((static_cast<std::uint32_t>(mask) & (1u << i)) != 0) {
            if (!first) s += ", ";
            s += kRegNames[i];
            first = false;
        }
    }
    s += '}';
    return s;
}

std::int32_t thumb2_disasm::sign_extend(std::uint32_t v, int bits) noexcept {
    const int shift = 32 - bits;
    return static_cast<std::int32_t>(v << shift) >> shift;
}

std::string thumb2_disasm::decode32(std::uint32_t insn, int off) {
    if ((insn & 0xFFFF0000u) == 0xE92D0000u) return "push.w " + reg_list(static_cast<std::uint16_t>(insn));
    if ((insn & 0xFFFF0000u) == 0xE8BD0000u) return "pop.w " + reg_list(static_cast<std::uint16_t>(insn));

    // B.W (T4)
    if ((insn & 0xF800D000u) == 0xF0009000u) {
        const std::uint32_t s = (insn >> 26) & 1u;
        const std::uint32_t imm10 = (insn >> 16) & 0x3FFu;
        const std::uint32_t i1 = (insn >> 13) & 1u;
        const std::uint32_t i2 = (insn >> 11) & 1u;
        const std::uint32_t imm11 = insn & 0x7FFu;
        const std::uint32_t j1 = (~(i1 ^ s)) & 1u;
        const std::uint32_t j2 = (~(i2 ^ s)) & 1u;
        const std::uint32_t raw = (s << 24) | (j1 << 23) | (j2 << 22) | (imm10 << 12) | (imm11 << 1);
        const std::int32_t rel = sign_extend(raw, 25);
        return "b.w 0x" + hex(static_cast<std::uint32_t>(off + 4 + rel), 4);
    }

    // B<cond>.W (T3)
    if ((insn & 0xF800D000u) == 0xF0008000u) {
        const std::uint32_t s = (insn >> 26) & 1u;
        const std::uint32_t cond = (insn >> 22) & 0xFu;
        const std::uint32_t imm6 = (insn >> 16) & 0x3Fu;
        const std::uint32_t j1 = (insn >> 13) & 1u;
        const std::uint32_t j2 = (insn >> 11) & 1u;
        const std::uint32_t imm11 = insn & 0x7FFu;
        const std::uint32_t raw = (s << 20) | (j2 << 19) | (j1 << 18) | (imm6 << 12) | (imm11 << 1);
        const std::int32_t rel = sign_extend(raw, 21);
        return "b" + cond_name(cond) + ".w 0x" + hex(static_cast<std::uint32_t>(off + 4 + rel), 4);
    }

    // MOVW / MOVT
    if ((insn & 0xFBF08000u) == 0xF2400000u || (insn & 0xFBF08000u) == 0xF2C00000u) {
        const bool is_top = (insn & 0x00800000u) != 0;
        const std::uint32_t i = (insn >> 26) & 1u;
        const std::uint32_t imm4 = (insn >> 16) & 0xFu;
        const std::uint32_t imm3 = (insn >> 12) & 7u;
        const std::uint32_t rd = (insn >> 8) & 0xFu;
        const std::uint32_t imm8 = insn & 0xFFu;
        const std::uint32_t imm16 = (imm4 << 12) | (i << 11) | (imm3 << 8) | imm8;
        return std::string(is_top ? "movt" : "movw") + " " + reg(rd) + ", #0x" + hex(imm16, 4);
    }

    // ADDW / SUBW (imm12 plain)
    if ((insn & 0xFBF08000u) == 0xF2000000u || (insn & 0xFBF08000u) == 0xF2A00000u) {
        const bool is_sub = (insn & 0x00A00000u) == 0x00A00000u;
        const std::uint32_t i = (insn >> 26) & 1u;
        const std::uint32_t rn = (insn >> 16) & 0xFu;
        const std::uint32_t imm3 = (insn >> 12) & 7u;
        const std::uint32_t rd = (insn >> 8) & 0xFu;
        const std::uint32_t imm8 = insn & 0xFFu;
        const std::uint32_t imm12 = (i << 11) | (imm3 << 8) | imm8;
        return std::string(is_sub ? "sub" : "add") + "w " + reg(rd) + ", " + reg(rn) + ", #" + dec(imm12);
    }

    // Data processing (modified immediate)
    if ((insn & 0xFA008000u) == 0xF0000000u) {
        const std::uint32_t op = (insn >> 21) & 0xFu;
        const std::uint32_t s = (insn >> 20) & 1u;
        const std::uint32_t rn = (insn >> 16) & 0xFu;
        const std::uint32_t rd = (insn >> 8) & 0xFu;
        const std::uint32_t imm12 = (((insn >> 26) & 1u) << 11) | (((insn >> 12) & 7u) << 8) | (insn & 0xFFu);
        const std::uint32_t imm = expand_mod_imm(imm12);
        if (op == 0 && rd == 15 && s == 1) return "tst.w " + reg(rn) + ", #0x" + hex(imm, 1);
        if (op == 8 && rd == 15 && s == 1) return "cmn.w " + reg(rn) + ", #0x" + hex(imm, 1);
        if (op == 13 && rd == 15 && s == 1) return "cmp.w " + reg(rn) + ", #0x" + hex(imm, 1);
        if (op == 2 && rn == 15) return "mov.w " + reg(rd) + ", #0x" + hex(imm, 1);
        if (op == 3 && rn == 15) return "mvn.w " + reg(rd) + ", #0x" + hex(imm, 1);
        return std::string(kModImmOps[op & 0xFu]) + (s == 1 ? "s" : "") + ".w " + reg(rd) + ", " + reg(rn) +
               ", #0x" + hex(imm, 4);
    }

    // Data processing (shifted register)
    if ((insn & 0xFE008000u) == 0xEA000000u) {
        const std::uint32_t op = (insn >> 21) & 0xFu;
        const std::uint32_t s = (insn >> 20) & 1u;
        const std::uint32_t rn = (insn >> 16) & 0xFu;
        const std::uint32_t rd = (insn >> 8) & 0xFu;
        const std::uint32_t rm = insn & 0xFu;
        const std::uint32_t sh = (((insn >> 12) & 7u) << 2) | ((insn >> 6) & 3u);
        const std::uint32_t st = (insn >> 4) & 3u;
        if (op == 2 && rn == 15 && sh != 0)
            return shift_name(st) + ".w " + reg(rd) + ", " + reg(rm) + ", #" + dec(sh);
        if (op == 0 && rd == 15 && s == 1) return "tst.w " + reg(rn) + ", " + reg(rm);
        if (op == 8 && rd == 15 && s == 1) return "cmn.w " + reg(rn) + ", " + reg(rm);
        if (op == 13 && rd == 15 && s == 1) return "cmp.w " + reg(rn) + ", " + reg(rm);
        const std::string tail = sh != 0 ? (", " + shift_name(st) + " #" + dec(sh)) : "";
        return std::string(kShiftedOps[op & 0xFu]) + (s == 1 ? "s" : "") + ".w " + reg(rd) + ", " + reg(rn) + ", " +
               reg(rm) + tail;
    }

    // LDR literal
    if ((insn & 0xFF7F0000u) == 0xF85F0000u) {
        const bool up = (insn & 0x00800000u) != 0;
        const std::uint32_t rt = (insn >> 12) & 0xFu;
        const auto imm12 = static_cast<std::int32_t>(insn & 0xFFFu);
        const std::int32_t pc = (off + 4) & ~3;
        const std::int32_t target = up ? pc + imm12 : pc - imm12;
        return "ldr.w " + reg(rt) + ", [pc, #" + (up ? "" : "-") + dec(static_cast<std::uint32_t>(imm12)) +
               "] ; @0x" + hex(static_cast<std::uint32_t>(target), 4);
    }

    // LDR/STR imm12
    if ((insn & 0xFFE00000u) == 0xF8C00000u) {
        const bool is_ldr = (insn & 0x00100000u) != 0;
        const std::uint32_t rn = (insn >> 16) & 0xFu;
        const std::uint32_t rt = (insn >> 12) & 0xFu;
        const std::uint32_t imm12 = insn & 0xFFFu;
        return std::string(is_ldr ? "ldr" : "str") + ".w " + reg(rt) + ", [" + reg(rn) + ", #" + dec(imm12) + "]";
    }

    // LDR/STR negative imm8 (T4)
    if ((insn & 0xFFE00F00u) == 0xF8400C00u) {
        const bool is_ldr = (insn & 0x00100000u) != 0;
        const std::uint32_t rn = (insn >> 16) & 0xFu;
        const std::uint32_t rt = (insn >> 12) & 0xFu;
        const std::uint32_t imm8 = insn & 0xFFu;
        return std::string(is_ldr ? "ldr" : "str") + ".w " + reg(rt) + ", [" + reg(rn) + ", #-" + dec(imm8) + "]";
    }

    // LDR/STR register shifted
    if ((insn & 0xFFE00FC0u) == 0xF8400000u) {
        const bool is_ldr = (insn & 0x00100000u) != 0;
        const std::uint32_t rn = (insn >> 16) & 0xFu;
        const std::uint32_t rt = (insn >> 12) & 0xFu;
        const std::uint32_t lsl = (insn >> 4) & 3u;
        const std::uint32_t rm = insn & 0xFu;
        return std::string(is_ldr ? "ldr" : "str") + ".w " + reg(rt) + ", [" + reg(rn) + ", " + reg(rm) +
               ", lsl #" + dec(lsl) + "]";
    }

    // LDRD / STRD
    if ((insn & 0xFF600000u) == 0xE9400000u) {
        const bool up = (insn & 0x00800000u) != 0;
        const bool is_ldr = (insn & 0x00100000u) != 0;
        const std::uint32_t rn = (insn >> 16) & 0xFu;
        const std::uint32_t rt = (insn >> 12) & 0xFu;
        const std::uint32_t rt2 = (insn >> 8) & 0xFu;
        const std::uint32_t disp = (insn & 0xFFu) * 4u;
        return std::string(is_ldr ? "ldr" : "str") + "d " + reg(rt) + ", " + reg(rt2) + ", [" + reg(rn) + ", #" +
               (up ? "" : "-") + dec(disp) + "]";
    }

    // MUL / MLA / MLS / SMULL
    if ((insn & 0xFFF0F0F0u) == 0xFB00F000u)
        return "mul " + reg((insn >> 8) & 0xFu) + ", " + reg((insn >> 16) & 0xFu) + ", " + reg(insn & 0xFu);
    if ((insn & 0xFFF000F0u) == 0xFB000000u)
        return "mla " + reg((insn >> 8) & 0xFu) + ", " + reg((insn >> 16) & 0xFu) + ", " + reg(insn & 0xFu) + ", " +
               reg((insn >> 12) & 0xFu);
    if ((insn & 0xFFF000F0u) == 0xFB000010u)
        return "mls " + reg((insn >> 8) & 0xFu) + ", " + reg((insn >> 16) & 0xFu) + ", " + reg(insn & 0xFu) + ", " +
               reg((insn >> 12) & 0xFu);
    if ((insn & 0xFFF000F0u) == 0xFB800000u)
        return "smull " + reg((insn >> 12) & 0xFu) + ", " + reg((insn >> 8) & 0xFu) + ", " + reg((insn >> 16) & 0xFu) +
               ", " + reg(insn & 0xFu);

    // LSL/LSR/ASR/ROR register
    if ((insn & 0xFF90F0F0u) == 0xFA00F000u) {
        const std::uint32_t op = (insn >> 21) & 3u;
        return shift_name(op) + ".w " + reg((insn >> 8) & 0xFu) + ", " + reg((insn >> 16) & 0xFu) + ", " +
               reg(insn & 0xFu);
    }

    // SXTB/SXTH/UXTB/UXTH
    if ((insn & 0xFFFFF0F0u) == 0xFA4FF080u) return "sxtb.w " + reg((insn >> 8) & 0xFu) + ", " + reg(insn & 0xFu);
    if ((insn & 0xFFFFF0F0u) == 0xFA0FF080u) return "sxth.w " + reg((insn >> 8) & 0xFu) + ", " + reg(insn & 0xFu);
    if ((insn & 0xFFFFF0F0u) == 0xFA5FF080u) return "uxtb.w " + reg((insn >> 8) & 0xFu) + ", " + reg(insn & 0xFu);
    if ((insn & 0xFFFFF0F0u) == 0xFA1FF080u) return "uxth.w " + reg((insn >> 8) & 0xFu) + ", " + reg(insn & 0xFu);

    return ".word 0x" + hex(insn, 8);
}

}  // namespace microemu::interp
