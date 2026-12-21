#pragma once

#include <cstdint>
#include <string>
#include <vector>

namespace microemu::cxx {

struct BridgeStatus {
    int abi_version;
    bool android_template_removed;
    std::uint64_t vm_steps_executed;
    std::size_t loaded_entries;
    bool csharp_removed;
};

struct Framebuffer {
    int width;
    int height;
    std::vector<std::uint32_t> argb;
};

struct M3gVertex {
    float x, y, z;
    float u, v;
    std::uint32_t rgba;
};

struct AudioSampleSpec {
    int sample_rate;
    int channels;
    int bits_per_sample;
};

struct MidletManifest {
    std::string name;
    std::string vendor;
    std::string version;
    std::string main_class;
    int midlet_width{240};
    int midlet_height{320};
};

struct UwpAppConfig {
    std::string package_family_name{"MicroEmulator.Cxx_1.0.0.0_arm__local"};
    int frameskip{0};
    bool jit_enabled{false};
    bool telemetry_overlay{true};
    int cpu_throttle_mhz{0};
};

struct HttpResponse {
    int status_code{0};
    std::string content_type;
    std::vector<std::uint8_t> body;
};

class EmulatorEngine {
public:
    EmulatorEngine(int width, int height);

    void clear(std::uint32_t argb);
    void fill_rect(int x, int y, int w, int h, std::uint32_t argb);
    void draw_line(int x0, int y0, int x1, int y1, std::uint32_t argb);
    void draw_text_glyph_box(int x, int y, const std::string& text, std::uint32_t argb);

    bool load_jar_bytes(const std::vector<std::uint8_t>& jar_bytes);
    std::size_t entry_count() const noexcept;

    bool rms_put(const std::string& store, const std::string& key, const std::vector<std::uint8_t>& data);
    bool rms_get(const std::string& store, const std::string& key, std::vector<std::uint8_t>& out) const;

    std::uint64_t step_bytecode(const std::vector<std::uint8_t>& code, std::uint64_t max_steps);
    std::uint64_t jit_compile_stub(std::uint32_t method_id, const std::vector<std::uint8_t>& code);

    // M3G software pipeline
    void m3g_clear_depth(float depth = 1.0f);
    void m3g_render_triangles(const std::vector<M3gVertex>& verts, const std::vector<std::uint32_t>& indices);

    // Media / audio synthesis & PCM mixer
    void media_set_spec(AudioSampleSpec spec);
    void media_mix_tone(double freq_hz, double duration_sec, float gain);
    const std::vector<std::int16_t>& media_pcm() const noexcept { return pcm_; }

    // Input & key mapping
    void key_press(int key_code);
    void key_release(int key_code);
    bool is_key_down(int key_code) const noexcept;

    // MIDlet lifecycle, JAD/manifest parsing, UWP shell config & IO connector
    bool parse_jad(const std::string& jad_text);
    const MidletManifest& manifest() const noexcept { return manifest_; }
    void midlet_start();
    void midlet_pause();
    void midlet_destroy();
    const std::string& midlet_state() const noexcept { return midlet_state_; }

    void set_uwp_config(const UwpAppConfig& cfg);
    const UwpAppConfig& uwp_config() const noexcept { return uwp_cfg_; }

    HttpResponse connector_open_stub(const std::string& url) const;

    BridgeStatus status() const noexcept;
    const Framebuffer& framebuffer() const noexcept { return fb_; }

private:
    Framebuffer fb_;
    std::vector<float> depth_;
    std::vector<std::string> entries_;
    std::vector<std::int16_t> pcm_;
    AudioSampleSpec audio_spec_{44100, 1, 16};
    MidletManifest manifest_{"MIDlet", "MicroEmulator", "1.0.0", "Main", 240, 320};
    UwpAppConfig uwp_cfg_{};
    std::string midlet_state_{"paused"};
    std::uint64_t steps_{0};
    std::uint64_t jit_blocks_{0};
    std::uint32_t active_keys_{0};
};

}  // namespace microemu::cxx
