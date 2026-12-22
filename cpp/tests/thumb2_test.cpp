// Checks for the C++20 Thumb-2 assembler and disassembler port.
// Build/run: g++ -std=c++20 -Wall -Wextra -Wpedantic -Icpp/include cpp/tests/thumb2_test.cpp cpp/src/interp/thumb2_*.cpp -o /tmp/thumb2_test && /tmp/thumb2_test

#include <cstdint>
#include <cstdio>
#include <initializer_list>
#include <stdexcept>
#include <string>
#include <vector>

#include "interp/thumb2_assembler.hpp"
#include "interp/thumb2_disasm.hpp"

using microemu::interp::arm_cond;
using microemu::interp::arm_reg;
using microemu::interp::thumb2_assembler;
using microemu::interp::thumb2_disasm;

namespace {

int g_failures = 0;
int g_checks = 0;

#define CHECK(cond)                                                              \
    do {                                                                         \
        ++g_checks;                                                              \
        if (!(cond)) {                                                           \
            ++g_failures;                                                        \
            std::printf("FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond);          \
        }                                                                        \
    } while (0)

// Little-endian bytes of a sequence of halfwords, in the order they are emitted.
std::vector<std::uint8_t> bytes_of(std::initializer_list<std::uint16_t> hws) {
    std::vector<std::uint8_t> out;
    for (std::uint16_t hw : hws) {
        out.push_back(static_cast<std::uint8_t>(hw & 0xFFu));
        out.push_back(static_cast<std::uint8_t>(hw >> 8));
    }
    return out;
}

void expect_bytes(const char* name, const std::vector<std::uint8_t>& actual,
                  const std::vector<std::uint8_t>& expected) {
    ++g_checks;
    if (actual == expected) return;
    ++g_failures;
    std::printf("FAIL %s: encoding mismatch (got %zu bytes, expected %zu)\n", name, actual.size(),
                expected.size());
    for (std::uint8_t b : actual) std::printf(" %02X", b);
    std::printf("\n");
}

void expect_text(const char* name, const std::string& actual, const std::string& expected) {
    ++g_checks;
    if (actual == expected) return;
    ++g_failures;
    std::printf("FAIL %s:\n  got:      [%s]\n  expected: [%s]\n", name, actual.c_str(), expected.c_str());
}

// Assembles a single instruction with the given emitter and checks its bytes.
template <typename Emit>
void check_asm(const char* name, Emit emit, std::initializer_list<std::uint16_t> expected_hws) {
    thumb2_assembler a;
    emit(a);
    expect_bytes(name, a.to_array(), bytes_of(expected_hws));
}

// ---------- Assembler: exact encodings ----------

void test_assembler_encodings() {
    // BX LR = 0x4770
    check_asm("bx lr", [](thumb2_assembler& a) { a.bx(arm_reg::lr); }, {0x4770});
    // NOP = 0xBF00
    check_asm("nop", [](thumb2_assembler& a) { a.nop(); }, {0xBF00});
    // IT EQ (single-instruction block, mask 1000) = 0xBF08; IT NE = 0xBF18
    check_asm("it eq", [](thumb2_assembler& a) { a.it(arm_cond::eq); }, {0xBF08});
    check_asm("it ne", [](thumb2_assembler& a) { a.it(arm_cond::ne); }, {0xBF18});
    // MOV r8, r0 (T1, 16-bit) = 0x4680; MOV r0, r1 = 0x4608
    check_asm("mov r8, r0", [](thumb2_assembler& a) { a.mov(arm_reg::r8, arm_reg::r0); }, {0x4680});
    check_asm("mov r0, r1", [](thumb2_assembler& a) { a.mov(arm_reg::r0, arm_reg::r1); }, {0x4608});
    // MOV r0, r0 is elided
    check_asm("mov r0, r0 (elided)", [](thumb2_assembler& a) { a.mov(arm_reg::r0, arm_reg::r0); }, {});
    // MOVW r0, #0 = F240 0000
    check_asm("movw r0, #0", [](thumb2_assembler& a) { a.movw(arm_reg::r0, 0); }, {0xF240, 0x0000});
    // MOVW r1, #0x1234 = F241 2134 (imm4=1, i=0, imm3=2, imm8=0x34)
    check_asm("movw r1, #0x1234", [](thumb2_assembler& a) { a.movw(arm_reg::r1, 0x1234); }, {0xF241, 0x2134});
    // MOVT r0, #0xFFFF = F6CF 70FF (i=1, imm4=F, imm3=7, imm8=FF)
    check_asm("movt r0, #0xFFFF", [](thumb2_assembler& a) { a.movt(arm_reg::r0, 0xFFFF); }, {0xF6CF, 0x70FF});
    // ADDW r0, r1, #1 = F201 0001
    check_asm("addw r0, r1, #1", [](thumb2_assembler& a) { a.add_imm(arm_reg::r0, arm_reg::r1, 1); },
              {0xF201, 0x0001});
    // ADD.W r0, r1, r2 = EB01 0002
    check_asm("add.w r0, r1, r2", [](thumb2_assembler& a) { a.add(arm_reg::r0, arm_reg::r1, arm_reg::r2); },
              {0xEB01, 0x0002});
    // MUL r0, r1, r2 = FB01 F002
    check_asm("mul r0, r1, r2", [](thumb2_assembler& a) { a.mul(arm_reg::r0, arm_reg::r1, arm_reg::r2); },
              {0xFB01, 0xF002});
    // LDR.W r0, [r1, #4] = F8D1 0004
    check_asm("ldr.w r0, [r1, #4]", [](thumb2_assembler& a) { a.ldr(arm_reg::r0, arm_reg::r1, 4); },
              {0xF8D1, 0x0004});
    // STR.W r0, [r1, #4] = F8C1 0004
    check_asm("str.w r0, [r1, #4]", [](thumb2_assembler& a) { a.str(arm_reg::r0, arm_reg::r1, 4); },
              {0xF8C1, 0x0004});
    // PUSH.W {r4, lr} = E92D 4010; POP.W {r4, pc} = E8BD 8010
    check_asm("push {r4, lr}", [](thumb2_assembler& a) { a.push(0x4010); }, {0xE92D, 0x4010});
    check_asm("pop {r4, pc}", [](thumb2_assembler& a) { a.pop(0x8010); }, {0xE8BD, 0x8010});
    // mov_imm32 of a value that fits in 16 bits is a single MOVW: MOVW r0, #0 = F240 0000
    check_asm("mov_imm32 r0, 0", [](thumb2_assembler& a) { a.mov_imm32(arm_reg::r0, 0); }, {0xF240, 0x0000});
    // Shift by immediate: LSL.W r0, r1, #4 (sh=4 -> imm3=1, imm2=0; LSL = 0)
    check_asm("lsl r0, r1, #4", [](thumb2_assembler& a) { a.lsl_imm(arm_reg::r0, arm_reg::r1, 4); },
              {0xEA4F, 0x1001});
}

// ---------- Assembler: labels and literal pool ----------

void test_assembler_labels() {
    // Forward unconditional branch to a label bound 2 bytes past the instruction after the branch:
    // B.W at 0 targets 6: rel = 6 - (0 + 4) = 2 -> F000 B801.
    {
        thumb2_assembler a;
        auto label = a.create_label();
        a.b(label);
        a.nop();
        a.bind(label);
        expect_bytes("forward b.w to +6", a.to_array(), bytes_of({0xF000, 0xB801, 0xBF00}));
    }

    // LDR r0, [pc, #0] with its literal at offset 4: F8DF 0000, then the word 0x12345678 little-endian.
    {
        thumb2_assembler a;
        a.ldr_literal(arm_reg::r0, 0x12345678);
        std::vector<std::uint8_t> expected = bytes_of({0xF8DF, 0x0000});
        expected.insert(expected.end(), {0x78, 0x56, 0x34, 0x12});
        expect_bytes("ldr literal r0, 0x12345678", a.to_array(), expected);
    }

    // Binding a label twice is an error.
    {
        thumb2_assembler a;
        auto label = a.create_label();
        a.bind(label);
        bool threw = false;
        try {
            a.bind(label);
        } catch (const std::runtime_error&) {
            threw = true;
        }
        CHECK(threw);
    }

    // A non-encodable immediate with scratch aliasing rn is rejected.
    {
        thumb2_assembler a;
        bool threw = false;
        try {
            a.add_imm(arm_reg::r0, arm_reg::r1, 0x12345678, arm_reg::r1);
        } catch (const std::invalid_argument&) {
            threw = true;
        }
        CHECK(threw);
    }
}

// ---------- Modified immediate helpers ----------

void test_mod_imm() {
    std::uint32_t enc = 0;
    // 0x000000FF is a plain 8-bit value: encodes as itself.
    CHECK(thumb2_assembler::try_encode_mod_imm(0xFFu, enc) && enc == 0xFFu);
    // 0x00AB00AB is the "00XY00XY" pattern: encoded as (1<<8)|0xAB.
    CHECK(thumb2_assembler::try_encode_mod_imm(0x00AB00ABu, enc) && enc == 0x1ABu);
    // Round trip through the disassembler's expansion.
    CHECK(thumb2_disasm::expand_mod_imm(0x1ABu) == 0x00AB00ABu);
    CHECK(thumb2_disasm::expand_mod_imm(0x0FFu) == 0xFFu);
    // 0x12345678 is not encodable.
    CHECK(!thumb2_assembler::try_encode_mod_imm(0x12345678u, enc));
}

// ---------- Disassembler: exact text ----------

void test_disassembler_text() {
    expect_text("bx lr", thumb2_disasm::disassemble(bytes_of({0x4770})), "0000: 4770       bx lr\n");
    expect_text("nop", thumb2_disasm::disassemble(bytes_of({0xBF00})), "0000: BF00       nop\n");
    expect_text("it eq", thumb2_disasm::disassemble(bytes_of({0xBF08})), "0000: BF08       it eq\n");
    expect_text("mov r8, r0", thumb2_disasm::disassemble(bytes_of({0x4680})), "0000: 4680       mov r8, r0\n");
    expect_text("movw r0, #0", thumb2_disasm::disassemble(bytes_of({0xF240, 0x0000})),
                "0000: F240 0000  movw r0, #0x0000\n");
    expect_text("movw r1, #0x1234", thumb2_disasm::disassemble(bytes_of({0xF241, 0x2134})),
                "0000: F241 2134  movw r1, #0x1234\n");
    expect_text("movt r0, #0xFFFF", thumb2_disasm::disassemble(bytes_of({0xF6CF, 0x70FF})),
                "0000: F6CF 70FF  movt r0, #0xFFFF\n");
    expect_text("add.w r0, r1, r2", thumb2_disasm::disassemble(bytes_of({0xEB01, 0x0002})),
                "0000: EB01 0002  add.w r0, r1, r2\n");
    expect_text("mul r0, r1, r2", thumb2_disasm::disassemble(bytes_of({0xFB01, 0xF002})),
                "0000: FB01 F002  mul r0, r1, r2\n");
    expect_text("ldr.w r0, [r1, #4]", thumb2_disasm::disassemble(bytes_of({0xF8D1, 0x0004})),
                "0000: F8D1 0004  ldr.w r0, [r1, #4]\n");
    expect_text("str.w r0, [r1, #4]", thumb2_disasm::disassemble(bytes_of({0xF8C1, 0x0004})),
                "0000: F8C1 0004  str.w r0, [r1, #4]\n");
    expect_text("push.w {r4, lr}", thumb2_disasm::disassemble(bytes_of({0xE92D, 0x4010})),
                "0000: E92D 4010  push.w {r4, lr}\n");
    expect_text("pop.w {r4, pc}", thumb2_disasm::disassemble(bytes_of({0xE8BD, 0x8010})),
                "0000: E8BD 8010  pop.w {r4, pc}\n");
    expect_text("b.w 0x0006", thumb2_disasm::disassemble(bytes_of({0xF000, 0xB801})),
                "0000: F000 B801  b.w 0x0006\n");
    expect_text("ldr literal", thumb2_disasm::disassemble(bytes_of({0xF8DF, 0x0000})),
                "0000: F8DF 0000  ldr.w r0, [pc, #0] ; @0x0004\n");

    // A two-instruction stream, and a max_bytes cut that stops after the first halfword.
    expect_text("stream", thumb2_disasm::disassemble(bytes_of({0x4770, 0xBF00})),
                "0000: 4770       bx lr\n0002: BF00       nop\n");
    expect_text("max_bytes", thumb2_disasm::disassemble(bytes_of({0x4770, 0xBF00}), 2),
                "0000: 4770       bx lr\n");
}

// ---------- Disassembler: classification ----------

void test_disassembler_classification() {
    CHECK(thumb2_disasm::is_32bit(0xF240));
    CHECK(thumb2_disasm::is_32bit(0xE92D));
    CHECK(!thumb2_disasm::is_32bit(0x4770));
    CHECK(!thumb2_disasm::is_32bit(0xBF00));
}

}  // namespace

int main() {
    test_assembler_encodings();
    test_assembler_labels();
    test_mod_imm();
    test_disassembler_text();
    test_disassembler_classification();

    std::printf("%d checks, %d failures\n", g_checks, g_failures);
    return g_failures == 0 ? 0 : 1;
}
