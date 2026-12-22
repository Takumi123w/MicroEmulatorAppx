#include "interp/thumb2_assembler.hpp"

#include <algorithm>
#include <climits>
#include <cstddef>
#include <stdexcept>
#include <string>

namespace microemu::interp {

namespace {

constexpr std::uint32_t reg_num(arm_reg r) noexcept {
    return static_cast<std::uint32_t>(r);
}

constexpr std::uint32_t cond_num(arm_cond c) noexcept {
    return static_cast<std::uint32_t>(c);
}

constexpr std::uint32_t shift_num(arm_shift s) noexcept {
    return static_cast<std::uint32_t>(s);
}

void require_label(const thumb2_label_ptr& label) {
    if (!label) throw std::invalid_argument("Thumb2Label is null");
}

void require_no_alias(arm_reg scratch, arm_reg other, const char* message) {
    if (scratch == other) throw std::invalid_argument(message);
}

}  // namespace

thumb2_assembler::thumb2_assembler(int initial_capacity) {
    const std::size_t cap = static_cast<std::size_t>(std::max(64, initial_capacity));
    buf_.assign(cap, 0);
    pos_ = 0;
}

thumb2_label_ptr thumb2_assembler::create_label() const {
    return std::make_shared<thumb2_label>();
}

void thumb2_assembler::ensure_capacity(int extra) {
    const std::size_t need = static_cast<std::size_t>(pos_) + static_cast<std::size_t>(extra);
    if (need <= buf_.size()) return;
    std::size_t new_cap = buf_.size() * 2;
    while (new_cap < need) new_cap *= 2;
    buf_.resize(new_cap, 0);  // bytes at and beyond pos_ are always zero, as in the C# original
}

void thumb2_assembler::emit16(std::uint16_t hw) {
    ensure_capacity(2);
    buf_[static_cast<std::size_t>(pos_)] = static_cast<std::uint8_t>(hw & 0xFFu);
    buf_[static_cast<std::size_t>(pos_) + 1] = static_cast<std::uint8_t>((hw >> 8) & 0xFFu);
    pos_ += 2;
}

// Thumb-2 32-bit instruction encoding: high halfword first in memory.
void thumb2_assembler::emit32(std::uint32_t insn) {
    emit16(static_cast<std::uint16_t>(insn >> 16));
    emit16(static_cast<std::uint16_t>(insn & 0xFFFFu));
}

void thumb2_assembler::patch32_at(int offset, std::uint32_t insn) {
    const auto hw1 = static_cast<std::uint16_t>(insn >> 16);
    const auto hw2 = static_cast<std::uint16_t>(insn & 0xFFFFu);
    const auto o = static_cast<std::size_t>(offset);
    buf_[o] = static_cast<std::uint8_t>(hw1 & 0xFFu);
    buf_[o + 1] = static_cast<std::uint8_t>((hw1 >> 8) & 0xFFu);
    buf_[o + 2] = static_cast<std::uint8_t>(hw2 & 0xFFu);
    buf_[o + 3] = static_cast<std::uint8_t>((hw2 >> 8) & 0xFFu);
}

void thumb2_assembler::emit_word_data(std::int32_t word) {
    ensure_capacity(4);
    const auto u = static_cast<std::uint32_t>(word);
    const auto p = static_cast<std::size_t>(pos_);
    buf_[p] = static_cast<std::uint8_t>(u & 0xFFu);
    buf_[p + 1] = static_cast<std::uint8_t>((u >> 8) & 0xFFu);
    buf_[p + 2] = static_cast<std::uint8_t>((u >> 16) & 0xFFu);
    buf_[p + 3] = static_cast<std::uint8_t>((u >> 24) & 0xFFu);
    pos_ += 4;
}

void thumb2_assembler::align4() {
    if ((pos_ & 3) != 0) nop();
}

std::vector<std::uint8_t> thumb2_assembler::to_array() {
    flush_literals();
    const auto n = static_cast<std::size_t>(pos_);
    return std::vector<std::uint8_t>(buf_.begin(), buf_.begin() + static_cast<std::ptrdiff_t>(n));
}

// ---------- Label binding and fixups ----------

void thumb2_assembler::bind(const thumb2_label_ptr& label) {
    require_label(label);
    if (label->is_bound()) throw std::runtime_error("Thumb2Label already bound");
    label->position_ = pos_;
    for (const auto& fx : label->fixups_) {
        if (fx.is_lit_ldr)
            patch_literal_load(fx.offset, static_cast<arm_reg>(fx.rt), label->position_);
        else
            patch_branch(fx.offset, fx.cond, label->position_);
    }
    label->fixups_.clear();
}

void thumb2_assembler::patch_branch(int instr_off, arm_cond cond, int target_off) {
    // Thumb PC during branch execution is instr_off + 4.
    const int rel = target_off - (instr_off + 4);
    if ((rel & 1) != 0) throw std::runtime_error("Unaligned Thumb-2 branch target");
    if (cond == arm_cond::al)
        patch32_at(instr_off, encode_branch_t4(rel));
    else
        patch32_at(instr_off, encode_cond_branch_t3(cond, rel));
}

void thumb2_assembler::patch_literal_load(int instr_off, arm_reg rt, int lit_off) {
    // Thumb PC aligned down to 4 bytes: Align(instr_off + 4, 4).
    const int pc = (instr_off + 4) & ~3;
    const int rel = lit_off - pc;
    if (rel <= -4096 || rel >= 4096)
        throw std::runtime_error("Thumb-2 literal pool out of range: " + std::to_string(rel));
    const std::uint32_t u = rel >= 0 ? 1u : 0u;
    const auto imm12 = static_cast<std::uint32_t>(rel >= 0 ? rel : -rel);
    const std::uint32_t insn = 0xF85F0000u | (u << 23) | (reg_num(rt) << 12) | imm12;
    patch32_at(instr_off, insn);
}

// B.W encoding T4 (unconditional, +/-16 MB range)
std::uint32_t thumb2_assembler::encode_branch_t4(int rel) {
    if (rel < -16777216 || rel > 16777214)
        throw std::runtime_error("Thumb-2 B.W out of range: " + std::to_string(rel));
    const auto u = static_cast<std::uint32_t>(rel);
    const std::uint32_t s = (u >> 24) & 1u;
    const std::uint32_t i1 = (~((u >> 23) ^ s)) & 1u;
    const std::uint32_t i2 = (~((u >> 22) ^ s)) & 1u;
    const std::uint32_t imm10 = (u >> 12) & 0x3FFu;
    const std::uint32_t imm11 = (u >> 1) & 0x7FFu;
    const std::uint32_t hw1 = 0xF000u | (s << 10) | imm10;
    const std::uint32_t hw2 = 0x9000u | (i1 << 13) | (i2 << 11) | imm11;
    return (hw1 << 16) | hw2;
}

// B<cond>.W encoding T3 (conditional, +/-1 MB range)
// Note: T3 uses J1/J2 directly (NOT inverted like T4):
// imm32 = SignExtend(S:J2:J1:imm6:imm11:'0', 32)
std::uint32_t thumb2_assembler::encode_cond_branch_t3(arm_cond cond, int rel) {
    if (rel < -1048576 || rel > 1048574)
        throw std::runtime_error("Thumb-2 B<cond>.W out of range: " + std::to_string(rel));
    const auto u = static_cast<std::uint32_t>(rel);
    const std::uint32_t s = (u >> 20) & 1u;
    const std::uint32_t j2 = (u >> 19) & 1u;
    const std::uint32_t j1 = (u >> 18) & 1u;
    const std::uint32_t imm6 = (u >> 12) & 0x3Fu;
    const std::uint32_t imm11 = (u >> 1) & 0x7FFu;
    const std::uint32_t hw1 = 0xF000u | (s << 10) | (cond_num(cond) << 6) | imm6;
    const std::uint32_t hw2 = 0x8000u | (j1 << 13) | (j2 << 11) | imm11;
    return (hw1 << 16) | hw2;
}

// ---------- Literal pool (explicitly avoids ldr_address(0) gp-table bug) ----------

void thumb2_assembler::ldr_literal(arm_reg rt, std::int32_t imm32) {
    if (imm32 == 0) {
        // Explicitly emit MOVW #0 per J2ME-for-WP ISSUES.md fix.
        movw(rt, 0);
        return;
    }
    thumb2_label_ptr label;
    auto it = literal_map_.find(imm32);
    if (it == literal_map_.end()) {
        label = create_label();
        literal_map_[imm32] = label;
        pending_literals_.push_back(detail::literal_entry{imm32, label});
    } else {
        label = it->second;
    }
    const int instr_off = pos_;
    emit32(0xF8DF0000u | (reg_num(rt) << 12));  // placeholder LDR.W rt, [pc, #0]
    if (label->is_bound()) {
        patch_literal_load(instr_off, rt, label->position_);
    } else {
        detail::branch_fixup fx;
        fx.offset = instr_off;
        fx.is_lit_ldr = true;
        fx.rt = static_cast<std::uint8_t>(rt);
        label->fixups_.push_back(fx);
    }
}

void thumb2_assembler::flush_literals() {
    if (pending_literals_.empty()) return;
    align4();
    for (const auto& entry : pending_literals_) {
        bind(entry.label);
        emit_word_data(entry.value);
    }
    pending_literals_.clear();
    literal_map_.clear();
}

void thumb2_assembler::maybe_flush_literals() {
    if (pending_literals_.empty()) return;
    const int first_off = !pending_literals_[0].label->fixups_.empty()
                              ? pending_literals_[0].label->fixups_[0].offset
                              : pos_;
    if (pos_ - first_off > 2048 || pending_literals_.size() >= 64) {
        const thumb2_label_ptr skip = create_label();
        b(skip);
        flush_literals();
        bind(skip);
    }
}

// ---------- Modified immediate encoder (ThumbExpandImm) ----------

bool thumb2_assembler::try_encode_mod_imm(std::uint32_t imm, std::uint32_t& encoded) {
    // Case 1: 0x000000XY
    if ((imm & 0xFFFFFF00u) == 0) {
        encoded = imm;
        return true;
    }
    // Case 2: 0x00XY00XY
    const std::uint32_t b0 = imm & 0xFFu;
    if (imm == ((b0 << 16) | b0)) {
        encoded = (1u << 8) | b0;
        return true;
    }
    // Case 3: 0xXY00XY00
    const std::uint32_t b1 = (imm >> 8) & 0xFFu;
    if (imm == ((b1 << 24) | (b1 << 8))) {
        encoded = (2u << 8) | b1;
        return true;
    }
    // Case 4: 0xXYXYXYXY
    if (imm == (b0 | (b0 << 8) | (b0 << 16) | (b0 << 24))) {
        encoded = (3u << 8) | b0;
        return true;
    }
    // Case 5: rotated 8-bit value 1xxxxxxx (r is always in 8..31, so both shifts are in range)
    for (int r = 8; r < 32; ++r) {
        const std::uint32_t ur = static_cast<std::uint32_t>(r);
        const std::uint32_t rot = (imm << ur) | (imm >> (32u - ur));
        if ((rot & 0xFFFFFF00u) == 0 && (rot & 0x80u) != 0) {
            encoded = (ur << 7) | (rot & 0x7Fu);
            return true;
        }
    }
    encoded = 0;
    return false;
}

void thumb2_assembler::emit_mod_imm(std::uint32_t op_base, bool set_flags, arm_reg rn, arm_reg rd,
                                    std::uint32_t imm12_enc) {
    const std::uint32_t i = (imm12_enc >> 11) & 1u;
    const std::uint32_t imm3 = (imm12_enc >> 8) & 7u;
    const std::uint32_t imm8 = imm12_enc & 0xFFu;
    const std::uint32_t insn = op_base | (i << 26) | (set_flags ? (1u << 20) : 0u) | (reg_num(rn) << 16) |
                               (imm3 << 12) | (reg_num(rd) << 8) | imm8;
    emit32(insn);
}

// ---------- Misc / System / Stack ----------

void thumb2_assembler::nop() { emit16(0xBF00); }

void thumb2_assembler::push(std::uint16_t reg_mask) { emit32(0xE92D0000u | reg_mask); }

void thumb2_assembler::pop(std::uint16_t reg_mask) { emit32(0xE8BD0000u | reg_mask); }

std::uint16_t thumb2_assembler::reg_bit(arm_reg r) noexcept {
    return static_cast<std::uint16_t>(1u << reg_num(r));
}

void thumb2_assembler::it(arm_cond cond, std::uint8_t mask) {
    emit16(static_cast<std::uint16_t>(0xBF00u | (cond_num(cond) << 4) | (static_cast<std::uint32_t>(mask) & 0xFu)));
}

void thumb2_assembler::bx(arm_reg rm) { emit16(static_cast<std::uint16_t>(0x4700u | (reg_num(rm) << 3))); }

void thumb2_assembler::blx(arm_reg rm) { emit16(static_cast<std::uint16_t>(0x4780u | (reg_num(rm) << 3))); }

// ---------- Branches ----------

void thumb2_assembler::b(const thumb2_label_ptr& label) { b(arm_cond::al, label); }

void thumb2_assembler::b(arm_cond cond, const thumb2_label_ptr& label) {
    require_label(label);
    const int instr_off = pos_;
    if (label->is_bound()) {
        const int rel = label->position_ - (instr_off + 4);
        emit32(cond == arm_cond::al ? encode_branch_t4(rel) : encode_cond_branch_t3(cond, rel));
    } else {
        emit32(cond == arm_cond::al ? 0xF0009000u : (0xF0008000u | (cond_num(cond) << 22)));
        detail::branch_fixup fx;
        fx.offset = instr_off;
        fx.cond = cond;
        fx.is_lit_ldr = false;
        label->fixups_.push_back(fx);
    }
}

// ---------- Move / Immediate building ----------

void thumb2_assembler::mov(arm_reg rd, arm_reg rm) {
    if (rd == rm) return;
    emit16(static_cast<std::uint16_t>(0x4600u | ((reg_num(rd) & 8u) << 4) | (reg_num(rm) << 3) | (reg_num(rd) & 7u)));
}

// MOVW Rd, #imm16 (T3) — zero-extends to 32 bits, never modifies flags.
void thumb2_assembler::movw(arm_reg rd, std::uint16_t imm16) {
    const std::uint32_t v = imm16;
    const std::uint32_t imm4 = (v >> 12) & 0xFu;
    const std::uint32_t i = (v >> 11) & 1u;
    const std::uint32_t imm3 = (v >> 8) & 7u;
    const std::uint32_t imm8 = v & 0xFFu;
    const std::uint32_t hw1 = 0xF240u | (i << 10) | imm4;
    const std::uint32_t hw2 = (imm3 << 12) | (reg_num(rd) << 8) | imm8;
    emit32((hw1 << 16) | hw2);
}

// MOVT Rd, #imm16 (T1) — sets top 16 bits, preserves low 16 bits.
void thumb2_assembler::movt(arm_reg rd, std::uint16_t imm16) {
    const std::uint32_t v = imm16;
    const std::uint32_t imm4 = (v >> 12) & 0xFu;
    const std::uint32_t i = (v >> 11) & 1u;
    const std::uint32_t imm3 = (v >> 8) & 7u;
    const std::uint32_t imm8 = v & 0xFFu;
    const std::uint32_t hw1 = 0xF2C0u | (i << 10) | imm4;
    const std::uint32_t hw2 = (imm3 << 12) | (reg_num(rd) << 8) | imm8;
    emit32((hw1 << 16) | hw2);
}

void thumb2_assembler::mov_imm32(arm_reg rd, std::int32_t value) {
    const auto u = static_cast<std::uint32_t>(value);
    if ((u & 0xFFFF0000u) == 0) {
        movw(rd, static_cast<std::uint16_t>(u));
        return;
    }
    std::uint32_t enc = 0;
    if (try_encode_mod_imm(u, enc)) {
        emit_mod_imm(0xF04F0000u, false, static_cast<arm_reg>(15), rd, enc);  // MOV.W rd, #imm
        return;
    }
    if (try_encode_mod_imm(~u, enc)) {
        emit_mod_imm(0xF06F0000u, false, static_cast<arm_reg>(15), rd, enc);  // MVN.W rd, #~imm
        return;
    }
    movw(rd, static_cast<std::uint16_t>(u & 0xFFFFu));
    movt(rd, static_cast<std::uint16_t>(u >> 16));
}

// ---------- ALU (register) ----------

void thumb2_assembler::emit_alu_reg(std::uint32_t op_base, bool set_flags, arm_reg rd, arm_reg rn, arm_reg rm,
                                    arm_shift shift, int shift_amt) {
    const auto amt = static_cast<std::uint32_t>(shift_amt);
    const std::uint32_t imm3 = (amt >> 2) & 7u;
    const std::uint32_t imm2 = amt & 3u;
    const std::uint32_t insn = op_base | (set_flags ? (1u << 20) : 0u) | (reg_num(rn) << 16) | (imm3 << 12) |
                               (reg_num(rd) << 8) | (imm2 << 6) | (shift_num(shift) << 4) | reg_num(rm);
    emit32(insn);
}

void thumb2_assembler::add(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEB000000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::adc(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEB400000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::sub(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEBA00000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::sbc(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEB600000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::rsb(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEBC00000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::and_(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEA000000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::bic(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEA200000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::orr(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEA400000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::eor(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags) {
    emit_alu_reg(0xEA800000u, set_flags, rd, rn, rm);
}
void thumb2_assembler::mvn(arm_reg rd, arm_reg rm) {
    emit_alu_reg(0xEA600000u, false, rd, arm_reg::pc, rm);
}

void thumb2_assembler::add_shifted(arm_reg rd, arm_reg rn, arm_reg rm, arm_shift shift, int amt) {
    emit_alu_reg(0xEB000000u, false, rd, rn, rm, shift, amt);
}
void thumb2_assembler::sub_shifted(arm_reg rd, arm_reg rn, arm_reg rm, arm_shift shift, int amt) {
    emit_alu_reg(0xEBA00000u, false, rd, rn, rm, shift, amt);
}

void thumb2_assembler::neg(arm_reg rd, arm_reg rn, bool set_flags) {
    emit_mod_imm(0xF1C00000u, set_flags, rn, rd, 0);  // RSB rd, rn, #0
}

void thumb2_assembler::cmp(arm_reg rn, arm_reg rm) { emit_alu_reg(0xEBA00000u, true, arm_reg::pc, rn, rm); }
void thumb2_assembler::cmn(arm_reg rn, arm_reg rm) { emit_alu_reg(0xEB000000u, true, arm_reg::pc, rn, rm); }
void thumb2_assembler::tst(arm_reg rn, arm_reg rm) { emit_alu_reg(0xEA000000u, true, arm_reg::pc, rn, rm); }

// ---------- ALU (immediate) ----------

void thumb2_assembler::add_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch) {
    if (imm == 0) {
        mov(rd, rn);
        return;
    }
    if (imm > 0 && imm <= 4095) {
        const auto u = static_cast<std::uint32_t>(imm);
        const std::uint32_t i = (u >> 11) & 1u;
        const std::uint32_t imm3 = (u >> 8) & 7u;
        const std::uint32_t imm8 = u & 0xFFu;
        emit32(0xF2000000u | (i << 26) | (reg_num(rn) << 16) | (imm3 << 12) | (reg_num(rd) << 8) | imm8);  // ADDW
        return;
    }
    if (imm < 0 && imm >= -4095) {
        const auto u = static_cast<std::uint32_t>(-imm);
        const std::uint32_t i = (u >> 11) & 1u;
        const std::uint32_t imm3 = (u >> 8) & 7u;
        const std::uint32_t imm8 = u & 0xFFu;
        emit32(0xF2A00000u | (i << 26) | (reg_num(rn) << 16) | (imm3 << 12) | (reg_num(rd) << 8) | imm8);  // SUBW
        return;
    }
    std::uint32_t enc = 0;
    if (try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc)) {
        emit_mod_imm(0xF1000000u, false, rn, rd, enc);
        return;
    }
    if (try_encode_mod_imm(static_cast<std::uint32_t>(-static_cast<std::int64_t>(imm)), enc) && imm != INT_MIN) {
        emit_mod_imm(0xF1A00000u, false, rn, rd, enc);
        return;
    }
    require_no_alias(scratch, rn, "scratch cannot alias rn");
    mov_imm32(scratch, imm);
    add(rd, rn, scratch);
}

void thumb2_assembler::sub_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch) {
    if (imm == INT_MIN) {
        require_no_alias(scratch, rn, "scratch cannot alias rn");
        mov_imm32(scratch, imm);
        sub(rd, rn, scratch);
        return;
    }
    add_imm(rd, rn, -imm, scratch);
}

void thumb2_assembler::and_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch) {
    std::uint32_t enc = 0;
    if (try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc)) {
        emit_mod_imm(0xF0000000u, false, rn, rd, enc);
        return;
    }
    if (try_encode_mod_imm(~static_cast<std::uint32_t>(imm), enc)) {
        emit_mod_imm(0xF0200000u, false, rn, rd, enc);  // BIC
        return;
    }
    require_no_alias(scratch, rn, "scratch cannot alias rn");
    mov_imm32(scratch, imm);
    and_(rd, rn, scratch);
}

void thumb2_assembler::orr_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch) {
    std::uint32_t enc = 0;
    if (try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc)) {
        emit_mod_imm(0xF0400000u, false, rn, rd, enc);
        return;
    }
    require_no_alias(scratch, rn, "scratch cannot alias rn");
    mov_imm32(scratch, imm);
    orr(rd, rn, scratch);
}

void thumb2_assembler::eor_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch) {
    std::uint32_t enc = 0;
    if (try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc)) {
        emit_mod_imm(0xF0800000u, false, rn, rd, enc);
        return;
    }
    require_no_alias(scratch, rn, "scratch cannot alias rn");
    mov_imm32(scratch, imm);
    eor(rd, rn, scratch);
}

void thumb2_assembler::cmp_imm(arm_reg rn, int imm, arm_reg scratch) {
    std::uint32_t enc = 0;
    if (try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc)) {
        emit_mod_imm(0xF1B00000u, false, rn, arm_reg::pc, enc);  // CMP.W (S already set in F1B0)
        return;
    }
    if (imm != INT_MIN && try_encode_mod_imm(static_cast<std::uint32_t>(-imm), enc)) {
        emit_mod_imm(0xF1100000u, false, rn, arm_reg::pc, enc);  // CMN.W
        return;
    }
    require_no_alias(scratch, rn, "scratch cannot alias rn");
    mov_imm32(scratch, imm);
    cmp(rn, scratch);
}

void thumb2_assembler::tst_imm(arm_reg rn, int imm, arm_reg scratch) {
    std::uint32_t enc = 0;
    if (try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc)) {
        emit_mod_imm(0xF0100000u, false, rn, arm_reg::pc, enc);  // TST.W
        return;
    }
    require_no_alias(scratch, rn, "scratch cannot alias rn");
    mov_imm32(scratch, imm);
    tst(rn, scratch);
}

void thumb2_assembler::rsb_imm(arm_reg rd, arm_reg rn, int imm, bool set_flags) {
    std::uint32_t enc = 0;
    if (!try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc))
        throw std::invalid_argument("imm");
    emit_mod_imm(0xF1C00000u, set_flags, rn, rd, enc);
}

void thumb2_assembler::adc_imm(arm_reg rd, arm_reg rn, int imm, bool set_flags) {
    std::uint32_t enc = 0;
    if (!try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc))
        throw std::invalid_argument("imm");
    emit_mod_imm(0xF1400000u, set_flags, rn, rd, enc);
}

void thumb2_assembler::sbc_imm(arm_reg rd, arm_reg rn, int imm, bool set_flags) {
    std::uint32_t enc = 0;
    if (!try_encode_mod_imm(static_cast<std::uint32_t>(imm), enc))
        throw std::invalid_argument("imm");
    emit_mod_imm(0xF1600000u, set_flags, rn, rd, enc);
}

// ---------- Multiply ----------

void thumb2_assembler::mul(arm_reg rd, arm_reg rn, arm_reg rm) {
    emit32(0xFB00F000u | (reg_num(rn) << 16) | (reg_num(rd) << 8) | reg_num(rm));
}

void thumb2_assembler::mla(arm_reg rd, arm_reg rn, arm_reg rm, arm_reg ra) {
    emit32(0xFB000000u | (reg_num(rn) << 16) | (reg_num(ra) << 12) | (reg_num(rd) << 8) | reg_num(rm));
}

void thumb2_assembler::mls(arm_reg rd, arm_reg rn, arm_reg rm, arm_reg ra) {
    emit32(0xFB000010u | (reg_num(rn) << 16) | (reg_num(ra) << 12) | (reg_num(rd) << 8) | reg_num(rm));
}

void thumb2_assembler::smull(arm_reg rd_lo, arm_reg rd_hi, arm_reg rn, arm_reg rm) {
    emit32(0xFB800000u | (reg_num(rn) << 16) | (reg_num(rd_lo) << 12) | (reg_num(rd_hi) << 8) | reg_num(rm));
}

// ---------- Shifts (immediate & register) ----------

void thumb2_assembler::lsl_imm(arm_reg rd, arm_reg rm, int amt) {
    amt &= 31;
    if (amt == 0) {
        mov(rd, rm);
        return;
    }
    emit_alu_reg(0xEA4F0000u, false, rd, arm_reg::pc, rm, arm_shift::lsl, amt);
}

void thumb2_assembler::lsr_imm(arm_reg rd, arm_reg rm, int amt) {
    amt &= 31;
    if (amt == 0) {
        mov(rd, rm);
        return;
    }
    emit_alu_reg(0xEA4F0000u, false, rd, arm_reg::pc, rm, arm_shift::lsr, amt);
}

void thumb2_assembler::asr_imm(arm_reg rd, arm_reg rm, int amt) {
    amt &= 31;
    if (amt == 0) {
        mov(rd, rm);
        return;
    }
    emit_alu_reg(0xEA4F0000u, false, rd, arm_reg::pc, rm, arm_shift::asr, amt);
}

void thumb2_assembler::lsl(arm_reg rd, arm_reg rn, arm_reg rm) {
    emit32(0xFA00F000u | (reg_num(rn) << 16) | (reg_num(rd) << 8) | reg_num(rm));
}

void thumb2_assembler::lsr(arm_reg rd, arm_reg rn, arm_reg rm) {
    emit32(0xFA20F000u | (reg_num(rn) << 16) | (reg_num(rd) << 8) | reg_num(rm));
}

void thumb2_assembler::asr(arm_reg rd, arm_reg rn, arm_reg rm) {
    emit32(0xFA40F000u | (reg_num(rn) << 16) | (reg_num(rd) << 8) | reg_num(rm));
}

void thumb2_assembler::ror(arm_reg rd, arm_reg rn, arm_reg rm) {
    emit32(0xFA60F000u | (reg_num(rn) << 16) | (reg_num(rd) << 8) | reg_num(rm));
}

// ---------- Sign / zero extend ----------

void thumb2_assembler::sxtb(arm_reg rd, arm_reg rm) { emit32(0xFA4FF080u | (reg_num(rd) << 8) | reg_num(rm)); }
void thumb2_assembler::sxth(arm_reg rd, arm_reg rm) { emit32(0xFA0FF080u | (reg_num(rd) << 8) | reg_num(rm)); }
void thumb2_assembler::uxtb(arm_reg rd, arm_reg rm) { emit32(0xFA5FF080u | (reg_num(rd) << 8) | reg_num(rm)); }
void thumb2_assembler::uxth(arm_reg rd, arm_reg rm) { emit32(0xFA1FF080u | (reg_num(rd) << 8) | reg_num(rm)); }

// ---------- Memory (Word / Doubleword / Half / Byte) ----------

void thumb2_assembler::ldr(arm_reg rt, arm_reg rn, int offset, arm_reg scratch) {
    if (offset >= 0 && offset <= 4095) {
        emit32(0xF8D00000u | (reg_num(rn) << 16) | (reg_num(rt) << 12) | static_cast<std::uint32_t>(offset));
    } else if (offset < 0 && offset >= -255) {
        emit32(0xF8500C00u | (reg_num(rn) << 16) | (reg_num(rt) << 12) | static_cast<std::uint32_t>(-offset));
    } else {
        require_no_alias(scratch, rn, "scratch cannot alias rn");
        mov_imm32(scratch, offset);
        ldr_reg(rt, rn, scratch, 0);
    }
}

void thumb2_assembler::str(arm_reg rt, arm_reg rn, int offset, arm_reg scratch) {
    if (offset >= 0 && offset <= 4095) {
        emit32(0xF8C00000u | (reg_num(rn) << 16) | (reg_num(rt) << 12) | static_cast<std::uint32_t>(offset));
    } else if (offset < 0 && offset >= -255) {
        emit32(0xF8400C00u | (reg_num(rn) << 16) | (reg_num(rt) << 12) | static_cast<std::uint32_t>(-offset));
    } else {
        if (scratch == rn || scratch == rt) throw std::invalid_argument("scratch cannot alias rn or rt");
        mov_imm32(scratch, offset);
        str_reg(rt, rn, scratch, 0);
    }
}

void thumb2_assembler::ldr_reg(arm_reg rt, arm_reg rn, arm_reg rm, int lsl_amt) {
    emit32(0xF8500000u | (reg_num(rn) << 16) | (reg_num(rt) << 12) |
           ((static_cast<std::uint32_t>(lsl_amt) & 3u) << 4) | reg_num(rm));
}

void thumb2_assembler::str_reg(arm_reg rt, arm_reg rn, arm_reg rm, int lsl_amt) {
    emit32(0xF8400000u | (reg_num(rn) << 16) | (reg_num(rt) << 12) |
           ((static_cast<std::uint32_t>(lsl_amt) & 3u) << 4) | reg_num(rm));
}

void thumb2_assembler::ldrd(arm_reg rt, arm_reg rt2, arm_reg rn, int offset) {
    if ((offset & 3) != 0 || offset <= -1024 || offset >= 1024)
        throw std::invalid_argument("offset");
    const std::uint32_t u = offset >= 0 ? 1u : 0u;
    const auto imm8 = static_cast<std::uint32_t>((offset < 0 ? -offset : offset) >> 2);
    emit32(0xE9500000u | (u << 23) | (reg_num(rn) << 16) | (reg_num(rt) << 12) | (reg_num(rt2) << 8) | imm8);
}

void thumb2_assembler::strd(arm_reg rt, arm_reg rt2, arm_reg rn, int offset) {
    if ((offset & 3) != 0 || offset <= -1024 || offset >= 1024)
        throw std::invalid_argument("offset");
    const std::uint32_t u = offset >= 0 ? 1u : 0u;
    const auto imm8 = static_cast<std::uint32_t>((offset < 0 ? -offset : offset) >> 2);
    emit32(0xE9400000u | (u << 23) | (reg_num(rn) << 16) | (reg_num(rt) << 12) | (reg_num(rt2) << 8) | imm8);
}

// Conditional move via IT + MOV (pure Thumb-2)
void thumb2_assembler::cmov(arm_cond cond, arm_reg rd, arm_reg rm) {
    it(cond);
    mov(rd, rm);
}

}  // namespace microemu::interp
