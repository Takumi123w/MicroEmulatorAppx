#include "microemu_cxx.hpp"

#include <cstring>

namespace microemu::cxx {

namespace {
constexpr std::uint32_t kZipLocalHeaderSig = 0x04034B50u;

std::uint16_t read_u16_le(const std::uint8_t* p) {
    return static_cast<std::uint16_t>(p[0]) | (static_cast<std::uint16_t>(p[1]) << 8);
}

std::uint32_t read_u32_le(const std::uint8_t* p) {
    return static_cast<std::uint32_t>(p[0]) |
           (static_cast<std::uint32_t>(p[1]) << 8) |
           (static_cast<std::uint32_t>(p[2]) << 16) |
           (static_cast<std::uint32_t>(p[3]) << 24);
}
}  // namespace

bool EmulatorEngine::load_jar_bytes(const std::vector<std::uint8_t>& jar_bytes) {
    entries_.clear();
    std::size_t pos = 0;
    while (pos + 30 <= jar_bytes.size()) {
        const std::uint32_t sig = read_u32_le(jar_bytes.data() + pos);
        if (sig != kZipLocalHeaderSig) {
            break;
        }
        const std::uint16_t name_len = read_u16_le(jar_bytes.data() + pos + 26);
        const std::uint16_t extra_len = read_u16_le(jar_bytes.data() + pos + 28);
        const std::uint32_t comp_size = read_u32_le(jar_bytes.data() + pos + 18);
        const std::size_t name_start = pos + 30;
        if (name_start + name_len > jar_bytes.size()) {
            break;
        }
        entries_.emplace_back(reinterpret_cast<const char*>(jar_bytes.data() + name_start), name_len);
        const std::size_t next = name_start + name_len + extra_len + comp_size;
        if (next <= pos || next > jar_bytes.size()) {
            break;
        }
        pos = next;
    }
    return !entries_.empty();
}

}  // namespace microemu::cxx
