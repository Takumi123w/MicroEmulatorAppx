#include "microemu_cxx.hpp"

#include <cassert>
#include <iostream>

extern "C" {
void* microemu_cxx_create(int width, int height);
void microemu_cxx_destroy(void* handle);
void microemu_cxx_clear(void* handle, std::uint32_t argb);
void microemu_cxx_fill_rect(void* handle, int x, int y, int w, int h, std::uint32_t argb);
std::uint64_t microemu_cxx_step(void* handle, const std::uint8_t* code, std::size_t len, std::uint64_t max_steps);
std::uint64_t microemu_cxx_jit_compile(void* handle, std::uint32_t method_id, const std::uint8_t* code, std::size_t len);
void microemu_cxx_key_event(void* handle, int key_code, int pressed);
void microemu_cxx_mix_tone(void* handle, double freq_hz, double duration_sec, float gain);
int microemu_cxx_parse_jad(void* handle, const char* jad_text);
void microemu_cxx_midlet_start(void* handle);
void microemu_cxx_set_frameskip(void* handle, int frameskip);
int microemu_cxx_connector_status(void* handle, const char* url);
int microemu_cxx_abi_version(void* handle);
}

int main() {
    microemu::cxx::EmulatorEngine engine(128, 160);
    engine.clear(0xFF112233u);
    engine.fill_rect(10, 10, 20, 20, 0xFFFF0000u);
    engine.draw_line(0, 0, 127, 159, 0xFFFFFFFFu);
    engine.draw_text_glyph_box(4, 4, "ME", 0xFF00FF00u);
    assert(engine.framebuffer().argb[0] == 0xFFFFFFFFu);
    assert(engine.framebuffer().argb[10 * 128 + 10] == 0xFFFF0000u);

    engine.m3g_clear_depth(1.0f);
    const std::vector<microemu::cxx::M3gVertex> tris = {
        {-0.5f, -0.5f, 0.2f, 0.0f, 0.0f, 0xFF3366FFu},
        {0.5f, -0.5f, 0.2f, 1.0f, 0.0f, 0xFF3366FFu},
        {0.0f, 0.5f, 0.2f, 0.5f, 1.0f, 0xFF3366FFu},
    };
    const std::vector<std::uint32_t> idx = {0, 1, 2};
    engine.m3g_render_triangles(tris, idx);

    engine.media_set_spec({44100, 1, 16});
    engine.media_mix_tone(440.0, 0.05, 0.5f);
    assert(!engine.media_pcm().empty());

    assert(engine.parse_jad("MIDlet-Name: TestGame\nMIDlet-Version: 1.2.0\nMIDlet-1: Game, , com.test.Game\n"));
    assert(engine.manifest().name == "TestGame");
    assert(engine.manifest().main_class == "com.test.Game");
    engine.midlet_start();
    assert(engine.midlet_state() == "active");
    engine.midlet_pause();
    assert(engine.midlet_state() == "paused");
    engine.midlet_destroy();
    assert(engine.midlet_state() == "destroyed");
    assert(engine.connector_open_stub("https://example.com").status_code == 200);
    assert(engine.connector_open_stub("bad://scheme").status_code == 400);

    const std::vector<std::uint8_t> payload = {0x00, 0x00, 0xB1};
    const auto steps = engine.step_bytecode(payload, 10);
    assert(steps == 3);
    assert(engine.jit_compile_stub(7, payload) == ((7ULL << 32) | 3ULL));
    assert(engine.status().android_template_removed);
    assert(engine.status().csharp_removed);

    assert(engine.rms_put("save", "slot0", {1, 2, 3}));
    std::vector<std::uint8_t> out;
    assert(engine.rms_get("save", "slot0", out) && out.size() == 3);

    void* h = microemu_cxx_create(240, 320);
    assert(h != nullptr);
    assert(microemu_cxx_abi_version(h) == 2);
    assert(microemu_cxx_parse_jad(h, "MIDlet-Name: BridgeApp\n") == 1);
    microemu_cxx_midlet_start(h);
    microemu_cxx_set_frameskip(h, 2);
    assert(microemu_cxx_connector_status(h, "file:///app.jar") == 200);
    microemu_cxx_clear(h, 0xFF00FF00u);
    microemu_cxx_fill_rect(h, 0, 0, 16, 16, 0xFFAA00FFu);
    microemu_cxx_key_event(h, 5, 1);
    microemu_cxx_mix_tone(h, 880.0, 0.02, 0.25f);
    assert(microemu_cxx_jit_compile(h, 1, payload.data(), payload.size()) == ((1ULL << 32) | 3ULL));
    assert(microemu_cxx_step(h, payload.data(), payload.size(), 5) == 3);
    microemu_cxx_destroy(h);

    std::cout << "microemu_tests: OK\n";
    return 0;
}
