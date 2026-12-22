#pragma once

// Pure ARM Thumb-2 (ARMv6T2 / ARMv7-A, zero ThumbEE) binary assembler.
// C++20 port of uwp-template/Interp/Thumb2Assembler.cs (MicroEmu.Interp).
// Encodings and algorithms are kept identical to the C# original.

#include <cstdint>
#include <map>
#include <memory>
#include <vector>

namespace microemu::interp {

enum class arm_reg : std::uint8_t {
    r0 = 0,
    r1 = 1,
    r2 = 2,
    r3 = 3,
    r4 = 4,
    r5 = 5,
    r6 = 6,
    r7 = 7,
    r8 = 8,
    r9 = 9,
    r10 = 10,
    r11 = 11,
    r12 = 12,
    sp = 13,
    lr = 14,
    pc = 15
};

enum class arm_cond : std::uint8_t {
    eq = 0,  // Equal (Z == 1)
    ne = 1,  // Not equal (Z == 0)
    cs = 2,  // Carry set / unsigned >= (C == 1)
    cc = 3,  // Carry clear / unsigned < (C == 0)
    mi = 4,  // Negative (N == 1)
    pl = 5,  // Positive or zero (N == 0)
    vs = 6,  // Overflow (V == 1)
    vc = 7,  // No overflow (V == 0)
    hi = 8,  // Unsigned > (C == 1 && Z == 0)
    ls = 9,  // Unsigned <= (C == 0 || Z == 1)
    ge = 10, // Signed >= (N == V)
    lt = 11, // Signed < (N != V)
    gt = 12, // Signed > (Z == 0 && N == V)
    le = 13, // Signed <= (Z == 1 || N != V)
    al = 14  // Always
};

enum class arm_shift : std::uint8_t {
    lsl = 0,
    lsr = 1,
    asr = 2,
    ror = 3
};

namespace detail {

// Pending branch / literal-load fixup, resolved when its label is bound.
struct branch_fixup {
    int offset = 0;                       // byte offset of the branch instruction
    arm_cond cond = arm_cond::eq;         // al = unconditional B.W (T4), else B<cond>.W (T3)
    bool is_lit_ldr = false;              // true = LDR.W Rt, [PC, #offset] literal fixup
    std::uint8_t rt = 0;                  // target register for literal fixup
};

}  // namespace detail

class thumb2_label {
public:
    thumb2_label() = default;
    thumb2_label(const thumb2_label&) = delete;
    thumb2_label& operator=(const thumb2_label&) = delete;

    bool is_bound() const noexcept { return position_ >= 0; }

private:
    friend class thumb2_assembler;

    int position_ = -1;  // >= 0 when bound
    std::vector<detail::branch_fixup> fixups_;
};

using thumb2_label_ptr = std::shared_ptr<thumb2_label>;

namespace detail {

struct literal_entry {
    std::int32_t value = 0;
    thumb2_label_ptr label;
};

}  // namespace detail

class thumb2_assembler {
public:
    explicit thumb2_assembler(int initial_capacity = 512);

    int position() const noexcept { return pos_; }

    thumb2_label_ptr create_label() const;

    // Raw emission. Thumb-2 32-bit instructions are stored high halfword first.
    void emit16(std::uint16_t hw);
    void emit32(std::uint32_t insn);
    void emit_word_data(std::int32_t word);
    void align4();

    // Flushes pending literals and returns the assembled bytes (little-endian).
    std::vector<std::uint8_t> to_array();

    // ---------- Label binding and fixups ----------
    void bind(const thumb2_label_ptr& label);

    // ---------- Literal pool ----------
    void ldr_literal(arm_reg rt, std::int32_t imm32);
    void flush_literals();
    // Flush literals inline when code gets large enough to threaten the +/-4095 PC-rel limit.
    void maybe_flush_literals();

    // ---------- Modified immediate encoder (ThumbExpandImm) ----------
    static bool try_encode_mod_imm(std::uint32_t imm, std::uint32_t& encoded);

    // ---------- Misc / System / Stack ----------
    void nop();
    void push(std::uint16_t reg_mask);
    void pop(std::uint16_t reg_mask);
    static std::uint16_t reg_bit(arm_reg r) noexcept;
    void it(arm_cond cond, std::uint8_t mask = 0x8);
    void bx(arm_reg rm);
    void blx(arm_reg rm);

    // ---------- Branches ----------
    void b(const thumb2_label_ptr& label);
    void b(arm_cond cond, const thumb2_label_ptr& label);

    // ---------- Move / Immediate building ----------
    void mov(arm_reg rd, arm_reg rm);
    void movw(arm_reg rd, std::uint16_t imm16);  // MOVW T3, zero-extends, never modifies flags
    void movt(arm_reg rd, std::uint16_t imm16);  // MOVT T1, sets top 16 bits
    void mov_imm32(arm_reg rd, std::int32_t value);

    // ---------- ALU (register) ----------
    void add(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    void adc(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    void sub(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    void sbc(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    void rsb(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    // "And" is spelled and_ because `and` is a C++ alternative token.
    void and_(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    void bic(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    void orr(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    void eor(arm_reg rd, arm_reg rn, arm_reg rm, bool set_flags = false);
    void mvn(arm_reg rd, arm_reg rm);

    void add_shifted(arm_reg rd, arm_reg rn, arm_reg rm, arm_shift shift, int amt);
    void sub_shifted(arm_reg rd, arm_reg rn, arm_reg rm, arm_shift shift, int amt);

    void neg(arm_reg rd, arm_reg rn, bool set_flags = false);

    void cmp(arm_reg rn, arm_reg rm);
    void cmn(arm_reg rn, arm_reg rm);
    void tst(arm_reg rn, arm_reg rm);

    // ---------- ALU (immediate) ----------
    void add_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch = arm_reg::r12);
    void sub_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch = arm_reg::r12);
    void and_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch = arm_reg::r12);
    void orr_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch = arm_reg::r12);
    void eor_imm(arm_reg rd, arm_reg rn, int imm, arm_reg scratch = arm_reg::r12);
    void cmp_imm(arm_reg rn, int imm, arm_reg scratch = arm_reg::r12);
    void tst_imm(arm_reg rn, int imm, arm_reg scratch = arm_reg::r12);
    void rsb_imm(arm_reg rd, arm_reg rn, int imm, bool set_flags = false);
    void adc_imm(arm_reg rd, arm_reg rn, int imm, bool set_flags = false);
    void sbc_imm(arm_reg rd, arm_reg rn, int imm, bool set_flags = false);

    // ---------- Multiply ----------
    void mul(arm_reg rd, arm_reg rn, arm_reg rm);
    void mla(arm_reg rd, arm_reg rn, arm_reg rm, arm_reg ra);
    void mls(arm_reg rd, arm_reg rn, arm_reg rm, arm_reg ra);
    void smull(arm_reg rd_lo, arm_reg rd_hi, arm_reg rn, arm_reg rm);

    // ---------- Shifts (immediate & register) ----------
    void lsl_imm(arm_reg rd, arm_reg rm, int amt);
    void lsr_imm(arm_reg rd, arm_reg rm, int amt);
    void asr_imm(arm_reg rd, arm_reg rm, int amt);
    void lsl(arm_reg rd, arm_reg rn, arm_reg rm);
    void lsr(arm_reg rd, arm_reg rn, arm_reg rm);
    void asr(arm_reg rd, arm_reg rn, arm_reg rm);
    void ror(arm_reg rd, arm_reg rn, arm_reg rm);

    // ---------- Sign / zero extend ----------
    void sxtb(arm_reg rd, arm_reg rm);
    void sxth(arm_reg rd, arm_reg rm);
    void uxtb(arm_reg rd, arm_reg rm);
    void uxth(arm_reg rd, arm_reg rm);

    // ---------- Memory (Word / Doubleword / Half / Byte) ----------
    void ldr(arm_reg rt, arm_reg rn, int offset = 0, arm_reg scratch = arm_reg::r12);
    void str(arm_reg rt, arm_reg rn, int offset = 0, arm_reg scratch = arm_reg::r12);
    void ldr_reg(arm_reg rt, arm_reg rn, arm_reg rm, int lsl = 0);
    void str_reg(arm_reg rt, arm_reg rn, arm_reg rm, int lsl = 0);
    void ldrd(arm_reg rt, arm_reg rt2, arm_reg rn, int offset);
    void strd(arm_reg rt, arm_reg rt2, arm_reg rn, int offset);

    // Conditional move via IT + MOV (pure Thumb-2)
    void cmov(arm_cond cond, arm_reg rd, arm_reg rm);

private:
    void ensure_capacity(int extra);
    void patch32_at(int offset, std::uint32_t insn);
    void patch_branch(int instr_off, arm_cond cond, int target_off);
    void patch_literal_load(int instr_off, arm_reg rt, int lit_off);
    static std::uint32_t encode_branch_t4(int rel);
    static std::uint32_t encode_cond_branch_t3(arm_cond cond, int rel);
    void emit_mod_imm(std::uint32_t op_base, bool set_flags, arm_reg rn, arm_reg rd, std::uint32_t imm12_enc);
    void emit_alu_reg(std::uint32_t op_base, bool set_flags, arm_reg rd, arm_reg rn, arm_reg rm,
                      arm_shift shift = arm_shift::lsl, int shift_amt = 0);

    std::vector<std::uint8_t> buf_;
    int pos_ = 0;
    std::vector<detail::literal_entry> pending_literals_;
    std::map<std::int32_t, thumb2_label_ptr> literal_map_;
};

}  // namespace microemu::interp
