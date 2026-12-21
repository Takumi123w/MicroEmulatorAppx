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
};

struct Framebuffer {
    int width;
    int height;
    std::vector<std::uint32_t> argb;
};

class EmulatorEngine {
public:
    EmulatorEngine(int width, int height);

    void clear(std::uint32_t argb);
    void fill_rect(int x, int y, int w, int h, std::uint32_t argb);
    bool load_jar_bytes(const std::vector<std::uint8_t>& jar_bytes);
    std::size_t entry_count() const noexcept;

    bool rms_put(const std::string& store, const std::string& key, const std::vector<std::uint8_t>& data);
    bool rms_get(const std::string& store, const std::string& key, std::vector<std::uint8_t>& out) const;

    std::uint64_t step_bytecode(const std::vector<std::uint8_t>& code, std::uint64_t max_steps);
    BridgeStatus status() const noexcept;
    const Framebuffer& framebuffer() const noexcept { return fb_; }

private:
    Framebuffer fb_;
    std::vector<std::string> entries_;
    std::uint64_t steps_{0};
};

}  // namespace microemu::cxx
