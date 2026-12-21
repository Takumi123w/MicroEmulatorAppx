#include "microemu_cxx.hpp"

#include <unordered_map>

namespace microemu::cxx {

namespace {
std::unordered_map<std::string, std::vector<std::uint8_t>>& rms_table() {
    static std::unordered_map<std::string, std::vector<std::uint8_t>> table;
    return table;
}
}  // namespace

bool EmulatorEngine::rms_put(const std::string& store, const std::string& key, const std::vector<std::uint8_t>& data) {
    rms_table()[store + "::" + key] = data;
    return true;
}

bool EmulatorEngine::rms_get(const std::string& store, const std::string& key, std::vector<std::uint8_t>& out) const {
    const auto& table = rms_table();
    const auto it = table.find(store + "::" + key);
    if (it == table.end()) {
        return false;
    }
    out = it->second;
    return true;
}

}  // namespace microemu::cxx
