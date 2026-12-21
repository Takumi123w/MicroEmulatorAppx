#include "microemu_cxx.hpp"

#include <cassert>
#include <iostream>

extern "C" {
void* microemu_cxx_create(int width, int height);
void microemu_cxx_destroy(void* handle);
void microemu_cxx_clear(void* handle, std::uint32_t argb);
std::uint64_t microemu_cxx_step(void* handle, const std::uint8_t* code, std::size_t len, std::uint64_t max_steps);
int microemu_cxx_abi_version(void* handle);
}

int main() {
    microemu::cxx::EmulatorEngine engine(128, 160);
    engine.clear(0xFF112233u);
    engine.fill_rect(10, 10, 20, 20, 0xFFFF0000u);
    assert(engine.framebuffer().argb[0] == 0xFF112233u);
    assert(engine.framebuffer().argb[10 * 128 + 10] == 0xFFFF0000u);

    const std::vector<std::uint8_t> payload = {0x00, 0x00, 0xB1};
    const auto steps = engine.step_bytecode(payload, 10);
    assert(steps == 3);
    assert(engine.status().android_template_removed);

    assert(engine.rms_put("save", "slot0", {1, 2, 3}));
    std::vector<std::uint8_t> out;
    assert(engine.rms_get("save", "slot0", out) && out.size() == 3);

    void* h = microemu_cxx_create(240, 320);
    assert(h != nullptr);
    assert(microemu_cxx_abi_version(h) == 1);
    microemu_cxx_clear(h, 0xFF00FF00u);
    assert(microemu_cxx_step(h, payload.data(), payload.size(), 5) == 3);
    microemu_cxx_destroy(h);

    std::cout << "microemu_tests: OK\n";
    return 0;
}
