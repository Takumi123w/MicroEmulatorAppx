#include "interp/class_table.hpp"

#include <algorithm>
#include <cctype>
#include <cstdio>
#include <iomanip>
#include <mutex>
#include <sstream>
#include <stdexcept>

#include "interp/java_format.hpp"
#include "media/audio_format_scanner.hpp"

namespace microemu::interp {
namespace {

std::string ascii_lower(std::string_view s) {
    std::string out(s);
    for (char& c : out) c = static_cast<char>(std::tolower(static_cast<unsigned char>(c)));
    return out;
}

bool ends_with(std::string_view s, std::string_view suffix) {
    return s.size() >= suffix.size() && s.substr(s.size() - suffix.size()) == suffix;
}

std::string hex_header(const std::vector<std::uint8_t>& data, std::size_t max_bytes) {
    std::ostringstream oss;
    const std::size_t n = std::min(data.size(), max_bytes);
    for (std::size_t i = 0; i < n; ++i) {
        if (i) oss << '-';
        oss << std::uppercase << std::hex << std::setw(2) << std::setfill('0')
            << static_cast<int>(data[i]);
    }
    return oss.str();
}

}  // namespace

JClass* ClassTable::get(const std::string& internal_name) const {
    auto it = classes_.find(internal_name);
    return it == classes_.end() ? nullptr : it->second.get();
}

void ClassTable::add(const std::shared_ptr<JClass>& c) {
    if (c) classes_[c->name] = c;
}

void ClassTable::resolve_supers() {
    for (const auto& kv : classes_) {
        if (kv.second->super_name) {
            auto it = classes_.find(*kv.second->super_name);
            kv.second->super = it == classes_.end() ? nullptr : it->second;
        }
    }
}

void JarClassLoader::add_jar(ClassTable& table, const std::uint8_t* data, std::size_t size) {
    auto names = microemu::jar::entry_names(data, size);
    for (const auto& name : names) {
        std::string full = name;
        std::replace(full.begin(), full.end(), '\\', '/');
        if (!ends_with(full, ".class")) continue;
        std::string lower = ascii_lower(full);
        if (lower.rfind("meta-inf/", 0) == 0 || lower == "module-info.class") continue;
        auto bytes = microemu::jar::read_entry(data, size, name);
        if (!bytes) continue;
        table.add(ClassParser::parse(*bytes));
    }
    table.resolve_supers();
}

std::shared_ptr<ClassTable> JarClassLoader::load(const std::vector<std::uint8_t>* runtime_jar,
                                                 const std::uint8_t* jar_data, std::size_t size) {
    auto table = std::make_shared<ClassTable>();
    if (runtime_jar && !runtime_jar->empty()) add_jar(*table, *runtime_jar);
    add_jar(*table, jar_data, size);
    return table;
}

std::string JarClassLoader::loose_resource_key(std::string_view name) {
    std::string out;
    out.reserve(name.size());
    for (char c : name) {
        if (c == ' ' || c == '_' || c == '-') continue;
        out.push_back(static_cast<char>(std::tolower(static_cast<unsigned char>(c))));
    }
    return out;
}

std::function<std::optional<std::vector<std::uint8_t>>(std::string_view)>
JarClassLoader::resource_loader(const std::vector<std::uint8_t>& jar_bytes) {
    struct Index {
        std::map<std::string, std::vector<std::uint8_t>> exact;
        std::map<std::string, std::vector<std::uint8_t>> icase;
        std::map<std::string, std::vector<std::uint8_t>> loose;
    };
    auto index = std::make_shared<Index>();
    std::once_flag once;

    return [index, &once, &jar_bytes](std::string_view name) -> std::optional<std::vector<std::uint8_t>> {
        if (name.empty() || jar_bytes.empty()) return std::nullopt;
        std::call_once(once, [&] {
            for (const auto& entry : microemu::jar::entry_names(jar_bytes)) {
                if (entry.empty() || entry.back() == '/') continue;
                auto bytes = microemu::jar::read_entry(jar_bytes, entry);
                if (!bytes) continue;
                std::string key = entry;
                std::replace(key.begin(), key.end(), '\\', '/');
                index->exact[key] = *bytes;
                index->icase.emplace(ascii_lower(key), *bytes);
                index->loose.emplace(loose_resource_key(key), *bytes);
            }
        });
        std::string entry_name(name);
        std::replace(entry_name.begin(), entry_name.end(), '\\', '/');
        while (!entry_name.empty() && entry_name.front() == '/') entry_name.erase(entry_name.begin());
        if (auto it = index->exact.find(entry_name); it != index->exact.end()) return it->second;
        if (auto it = index->icase.find(ascii_lower(entry_name)); it != index->icase.end()) return it->second;
        if (auto it = index->loose.find(loose_resource_key(entry_name)); it != index->loose.end()) return it->second;
        return std::nullopt;
    };
}

void JarClassLoader::log_audio_resources(const std::vector<std::uint8_t>& jar_bytes,
                                         const std::function<void(const std::string&)>& log) {
    if (jar_bytes.empty() || !log) return;
    try {
        for (const auto& name : microemu::jar::entry_names(jar_bytes)) {
            if (name.empty() || name.back() == '/' || ends_with(name, "/")) continue;
            std::string lower = ascii_lower(name);
            bool audio_name = ends_with(lower, ".mid") || ends_with(lower, ".midi") ||
                              ends_with(lower, ".wav") || ends_with(lower, ".mp3") ||
                              ends_with(lower, ".ogg") || ends_with(lower, ".amr") ||
                              ends_with(lower, ".aac") || ends_with(lower, ".snd") ||
                              ends_with(lower, ".bin");
            if (!audio_name && lower.find("sound") == std::string::npos &&
                lower.find("music") == std::string::npos && lower.find("audio") == std::string::npos) {
                continue;
            }
            auto data = microemu::jar::read_entry(jar_bytes, name);
            if (!data || data->empty()) continue;
            auto scan = microemu::media::AudioFormatScanner::scan(*data, "");
            if (scan.kind == microemu::media::AudioKind::Unknown && !audio_name) continue;
            log("[Scan] " + name + " -> " + std::string(microemu::media::AudioFormatScanner::name(scan.kind)) +
                "@" + std::to_string(scan.offset) + " len=" + std::to_string(data->size()) +
                " hdr=" + hex_header(*data, 12));
        }
    } catch (const std::exception& ex) {
        log(std::string("[Scan] failed: ") + ex.what());
    }
}

}  // namespace microemu::interp
