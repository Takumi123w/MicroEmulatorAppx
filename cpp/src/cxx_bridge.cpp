#include "microemu_cxx.hpp"

extern "C" {

void* microemu_cxx_create(int width, int height) {
    return new microemu::cxx::EmulatorEngine(width, height);
}

void microemu_cxx_destroy(void* handle) {
    delete static_cast<microemu::cxx::EmulatorEngine*>(handle);
}

void microemu_cxx_clear(void* handle, std::uint32_t argb) {
    if (!handle) {
        return;
    }
    static_cast<microemu::cxx::EmulatorEngine*>(handle)->clear(argb);
}

std::uint64_t microemu_cxx_step(void* handle, const std::uint8_t* code, std::size_t len, std::uint64_t max_steps) {
    if (!handle || !code || len == 0) {
        return 0;
    }
    std::vector<std::uint8_t> buf(code, code + len);
    return static_cast<microemu::cxx::EmulatorEngine*>(handle)->step_bytecode(buf, max_steps);
}

int microemu_cxx_abi_version(void* handle) {
    if (!handle) {
        return 0;
    }
    return static_cast<microemu::cxx::EmulatorEngine*>(handle)->status().abi_version;
}

}  // extern "C"
