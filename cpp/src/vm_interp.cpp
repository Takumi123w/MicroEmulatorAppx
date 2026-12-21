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

}  // namespace microemu::cxx
