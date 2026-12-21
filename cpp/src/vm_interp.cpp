#include "microemu_cxx.hpp"

namespace microemu::cxx {

std::uint64_t EmulatorEngine::step_bytecode(const std::vector<std::uint8_t>& code, std::uint64_t max_steps) {
    std::uint64_t executed = 0;
    std::size_t pc = 0;
    while (pc < code.size() && executed < max_steps) {
        const std::uint8_t op = code[pc];
        ++executed;
        ++steps_;
        if (op == 0xB1) {  // return
            break;
        }
        ++pc;
    }
    return executed;
}

std::uint64_t EmulatorEngine::jit_compile_stub(std::uint32_t method_id, const std::vector<std::uint8_t>& code) {
    if (code.empty()) {
        return 0;
    }
    ++jit_blocks_;
    return (static_cast<std::uint64_t>(method_id) << 32) | static_cast<std::uint64_t>(code.size());
}

}  // namespace microemu::cxx
