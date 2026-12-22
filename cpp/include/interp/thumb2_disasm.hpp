#pragma once

// Minimal ARM Thumb-2 disassembler for verifying and debugging emitted JIT code.
// C++20 port of uwp-template/Interp/Thumb2Disasm.cs (MicroEmu.Interp).

#include <cstdint>
#include <string>
#include <vector>

namespace microemu::interp {

class thumb2_disasm {
public:
    thumb2_disasm() = delete;

    static bool is_32bit(std::uint16_t hw1) noexcept;
    static std::uint32_t expand_mod_imm(std::uint32_t imm12) noexcept;

    // Disassembles up to max_bytes bytes (all bytes when max_bytes < 0).
    // One line per instruction: "OFFSET: HW1 [HW2]  text\n", offsets and halfwords in uppercase hex.
    static std::string disassemble(const std::vector<std::uint8_t>& code, int max_bytes = -1);

private:
    static std::string decode16(std::uint16_t hw);
    static std::string decode32(std::uint32_t insn, int off);
    static std::string reg_list(std::uint16_t mask);
    static std::int32_t sign_extend(std::uint32_t v, int bits) noexcept;
};

}  // namespace microemu::interp
