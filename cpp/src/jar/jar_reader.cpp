#include "jar/jar_reader.hpp"

#include <algorithm>
#include <cstring>
#include <stdexcept>

#include "jar/inflate.hpp"

namespace microemu::jar {
namespace {

constexpr std::uint32_t kEocdSig = 0x06054b50u;
constexpr std::uint32_t kCentralSig = 0x02014b50u;
constexpr std::uint32_t kLocalSig = 0x04034b50u;
constexpr std::size_t kEocdMinSize = 22;
constexpr std::size_t kEocdMaxComment = 65535;
constexpr std::string_view kManifestName = "META-INF/MANIFEST.MF";

std::uint16_t u16(const std::uint8_t* p) {
    return static_cast<std::uint16_t>(p[0] | (p[1] << 8));
}

std::uint32_t u32(const std::uint8_t* p) {
    return static_cast<std::uint32_t>(p[0]) | (static_cast<std::uint32_t>(p[1]) << 8) |
           (static_cast<std::uint32_t>(p[2]) << 16) | (static_cast<std::uint32_t>(p[3]) << 24);
}

void need(std::size_t size, std::size_t offset, std::size_t count) {
    if (offset > size || count > size - offset) throw std::runtime_error("jar: truncated zip structure");
}

char ascii_lower(char c) {
    return (c >= 'A' && c <= 'Z') ? static_cast<char>(c + ('a' - 'A')) : c;
}

bool equals_ignore_case(std::string_view a, std::string_view b) {
    return a.size() == b.size() &&
           std::equal(a.begin(), a.end(), b.begin(), [](char x, char y) { return ascii_lower(x) == ascii_lower(y); });
}

bool is_space(char c) {
    return c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\f' || c == '\v';
}

std::string_view trim(std::string_view s) {
    while (!s.empty() && is_space(s.front())) s.remove_prefix(1);
    while (!s.empty() && is_space(s.back())) s.remove_suffix(1);
    return s;
}

// Always returns at least one part, like C# String.Split.
std::vector<std::string_view> split(std::string_view s, char sep) {
    std::vector<std::string_view> parts;
    std::size_t start = 0;
    for (;;) {
        const std::size_t at = s.find(sep, start);
        if (at == std::string_view::npos) {
            parts.push_back(s.substr(start));
            break;
        }
        parts.push_back(s.substr(start, at - start));
        start = at + 1;
    }
    return parts;
}

struct CentralEntry {
    std::string name;
    std::uint16_t method;
    std::uint32_t compressed_size;
    std::uint32_t uncompressed_size;
    std::uint32_t local_offset;
};

std::vector<CentralEntry> read_central_directory(const std::uint8_t* data, std::size_t size) {
    if (size < kEocdMinSize) throw std::runtime_error("jar: not a zip archive");
    const std::size_t lowest = size > kEocdMinSize + kEocdMaxComment ? size - kEocdMinSize - kEocdMaxComment : 0;
    std::size_t eocd = std::string_view::npos;
    for (std::size_t p = size - kEocdMinSize + 1; p-- > lowest;) {
        if (u32(data + p) == kEocdSig) {
            eocd = p;
            break;
        }
    }
    if (eocd == std::string_view::npos) throw std::runtime_error("jar: end of central directory not found");

    const std::uint16_t count = u16(data + eocd + 10);
    const std::uint32_t cd_size = u32(data + eocd + 12);
    const std::uint32_t cd_offset = u32(data + eocd + 16);
    if (count == 0xFFFF || cd_size == 0xFFFFFFFFu || cd_offset == 0xFFFFFFFFu)
        throw std::runtime_error("jar: zip64 archives are not supported");
    need(size, cd_offset, cd_size);

    std::vector<CentralEntry> entries;
    entries.reserve(count);
    std::size_t p = cd_offset;
    for (std::uint16_t i = 0; i < count; ++i) {
        need(size, p, 46);
        if (u32(data + p) != kCentralSig) throw std::runtime_error("jar: bad central directory entry");
        const std::uint16_t name_len = u16(data + p + 28);
        const std::uint16_t extra_len = u16(data + p + 30);
        const std::uint16_t comment_len = u16(data + p + 32);
        need(size, p + 46, name_len);
        CentralEntry e;
        e.method = u16(data + p + 10);
        e.compressed_size = u32(data + p + 20);
        e.uncompressed_size = u32(data + p + 24);
        e.local_offset = u32(data + p + 42);
        e.name.assign(reinterpret_cast<const char*>(data + p + 46), name_len);
        entries.push_back(std::move(e));
        p += 46u + name_len + extra_len + comment_len;
    }
    return entries;
}

std::vector<std::uint8_t> extract(const std::uint8_t* data, std::size_t size, const CentralEntry& e) {
    if (e.compressed_size == 0xFFFFFFFFu || e.uncompressed_size == 0xFFFFFFFFu || e.local_offset == 0xFFFFFFFFu)
        throw std::runtime_error("jar: zip64 archives are not supported");
    const std::size_t local = e.local_offset;
    need(size, local, 30);
    if (u32(data + local) != kLocalSig) throw std::runtime_error("jar: bad local header");
    const std::uint16_t name_len = u16(data + local + 26);
    const std::uint16_t extra_len = u16(data + local + 28);
    const std::size_t start = local + 30u + name_len + extra_len;
    need(size, start, e.compressed_size);
    const std::uint8_t* raw = data + start;

    std::vector<std::uint8_t> out;
    if (e.method == 0) {
        out.assign(raw, raw + e.compressed_size);
    } else if (e.method == 8) {
        out = inflate_raw(raw, e.compressed_size, e.uncompressed_size);
    } else {
        throw std::runtime_error("jar: unsupported compression method");
    }
    if (out.size() != e.uncompressed_size) throw std::runtime_error("jar: entry size mismatch");
    return out;
}

void fill(JarInfo& info, const Manifest& manifest) {
    for (const auto& [key, value] : manifest) info.attributes[key] = value;
    if (auto it = manifest.find("MIDlet-Name"); it != manifest.end()) info.name = it->second;
    if (auto it = manifest.find("MIDlet-Vendor"); it != manifest.end()) info.vendor = it->second;
    if (auto it = manifest.find("MIDlet-Version"); it != manifest.end()) info.version = it->second;
    if (auto it = manifest.find("MIDlet-Main-Class"); it != manifest.end()) info.midlet_main_class = it->second;

    for (int i = 1; i < 100; ++i) {
        const auto it = manifest.find("MIDlet-" + std::to_string(i));
        if (it == manifest.end()) continue;
        const auto parts = split(it->second, ',');
        MidletEntry m;
        m.name = parts.size() > 0 ? std::string(trim(parts[0])) : "";
        m.icon = parts.size() > 1 ? std::string(trim(parts[1])) : "";
        m.class_name = parts.size() > 2 ? std::string(trim(parts[2])) : "";
        info.midlets.push_back(std::move(m));
    }
}

}  // namespace

bool IgnoreCaseLess::operator()(const std::string& a, const std::string& b) const noexcept {
    return std::lexicographical_compare(a.begin(), a.end(), b.begin(), b.end(),
                                        [](char x, char y) { return ascii_lower(x) < ascii_lower(y); });
}

std::string JarInfo::describe(const std::string& file_name) const {
    std::string s;
    s += "File: " + file_name + "\n";
    s += "MIDlet-Name: " + name.value_or("(none)") + "\n";
    s += "Vendor: " + vendor.value_or("(none)") + "\n";
    s += "MIDlet-Version: " + version.value_or("(none)") + "\n";
    s += "Entries in jar: " + std::to_string(entries.size()) + "\n";
    s += "\n";
    if (midlets.empty()) s += "No MIDlet-1 entry found in the manifest.\n";
    for (const auto& m : midlets) s += "MIDlet: " + m.name + "  class " + m.class_name + "\n";
    return s;
}

JarInfo read_jar(const std::uint8_t* data, std::size_t size) {
    JarInfo info;
    const auto central = read_central_directory(data, size);
    const CentralEntry* manifest = nullptr;
    for (const auto& e : central) {
        info.entries.push_back(e.name);
        // Like the C# loop, a later match replaces an earlier one.
        if (equals_ignore_case(e.name, kManifestName)) manifest = &e;
    }
    if (manifest != nullptr) {
        std::vector<std::uint8_t> bytes = extract(data, size, *manifest);
        std::size_t begin = 0;
        if (bytes.size() >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) begin = 3;  // UTF-8 BOM
        const std::string text(reinterpret_cast<const char*>(bytes.data()) + begin, bytes.size() - begin);
        fill(info, parse_manifest(text));
    }
    return info;
}

JarInfo read_jar(const std::vector<std::uint8_t>& bytes) {
    return read_jar(bytes.data(), bytes.size());
}

std::optional<std::vector<std::uint8_t>> read_entry(const std::uint8_t* data, std::size_t size, std::string_view name) {
    const auto central = read_central_directory(data, size);
    for (const auto& e : central) {
        if (e.name == name) return extract(data, size, e);
    }
    return std::nullopt;
}

std::vector<std::string> entry_names(const std::uint8_t* data, std::size_t size) {
    std::vector<std::string> names;
    for (const auto& e : read_central_directory(data, size)) names.push_back(e.name);
    return names;
}

Manifest parse_manifest(std::string_view text) {
    // Normalise CRLF and lone CR to LF.
    std::string norm;
    norm.reserve(text.size());
    for (std::size_t i = 0; i < text.size(); ++i) {
        if (text[i] == '\r') {
            norm.push_back('\n');
            if (i + 1 < text.size() && text[i + 1] == '\n') ++i;
        } else {
            norm.push_back(text[i]);
        }
    }

    Manifest result;
    std::optional<std::string> current;
    for (const std::string_view raw : split(norm, '\n')) {
        if (raw.empty()) {
            current.reset();
            continue;
        }
        if (raw[0] == ' ' && current) {
            result[*current] += std::string(raw.substr(1));
            continue;
        }
        const std::size_t colon = raw.find(':');
        if (colon == std::string_view::npos || colon == 0) continue;
        current = std::string(trim(raw.substr(0, colon)));
        std::string_view value = raw.substr(colon + 1);
        while (!value.empty() && value.front() == ' ') value.remove_prefix(1);
        result[*current] = std::string(value);
    }
    return result;
}

}  // namespace microemu::jar
