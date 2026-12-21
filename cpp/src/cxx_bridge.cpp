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

void microemu_cxx_fill_rect(void* handle, int x, int y, int w, int h, std::uint32_t argb) {
    if (!handle) {
        return;
    }
    static_cast<microemu::cxx::EmulatorEngine*>(handle)->fill_rect(x, y, w, h, argb);
}

std::uint64_t microemu_cxx_step(void* handle, const std::uint8_t* code, std::size_t len, std::uint64_t max_steps) {
    if (!handle || !code || len == 0) {
        return 0;
    }
    std::vector<std::uint8_t> buf(code, code + len);
    return static_cast<microemu::cxx::EmulatorEngine*>(handle)->step_bytecode(buf, max_steps);
}

std::uint64_t microemu_cxx_jit_compile(void* handle, std::uint32_t method_id, const std::uint8_t* code, std::size_t len) {
    if (!handle || !code || len == 0) {
        return 0;
    }
    std::vector<std::uint8_t> buf(code, code + len);
    return static_cast<microemu::cxx::EmulatorEngine*>(handle)->jit_compile_stub(method_id, buf);
}

void microemu_cxx_key_event(void* handle, int key_code, int pressed) {
    if (!handle) {
        return;
    }
    auto* eng = static_cast<microemu::cxx::EmulatorEngine*>(handle);
    if (pressed != 0) {
        eng->key_press(key_code);
    } else {
        eng->key_release(key_code);
    }
}

void microemu_cxx_mix_tone(void* handle, double freq_hz, double duration_sec, float gain) {
    if (!handle) {
        return;
    }
    static_cast<microemu::cxx::EmulatorEngine*>(handle)->media_mix_tone(freq_hz, duration_sec, gain);
}

int microemu_cxx_parse_jad(void* handle, const char* jad_text) {
    if (!handle || !jad_text) {
        return 0;
    }
    return static_cast<microemu::cxx::EmulatorEngine*>(handle)->parse_jad(jad_text) ? 1 : 0;
}

void microemu_cxx_midlet_start(void* handle) {
    if (!handle) {
        return;
    }
    static_cast<microemu::cxx::EmulatorEngine*>(handle)->midlet_start();
}

void microemu_cxx_set_frameskip(void* handle, int frameskip) {
    if (!handle) {
        return;
    }
    auto* eng = static_cast<microemu::cxx::EmulatorEngine*>(handle);
    auto cfg = eng->uwp_config();
    cfg.frameskip = frameskip;
    eng->set_uwp_config(cfg);
}

int microemu_cxx_connector_status(void* handle, const char* url) {
    if (!handle || !url) {
        return 0;
    }
    return static_cast<microemu::cxx::EmulatorEngine*>(handle)->connector_open_stub(url).status_code;
}

int microemu_cxx_abi_version(void* handle) {
    if (!handle) {
        return 0;
    }
    return static_cast<microemu::cxx::EmulatorEngine*>(handle)->status().abi_version;
}

}  // extern "C"
