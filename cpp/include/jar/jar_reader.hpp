// Port of uwp-template/Jar/JarReader.cs: reads a MIDlet .jar (zip) and its META-INF/MANIFEST.MF.
// Strings are UTF-8 std::string (the C# uses UTF-16 string). Missing C# nulls become std::nullopt.
#pragma once

#include <cstddef>
#include <cstdint>
#include <map>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

namespace microemu::jar {

struct MidletEntry {
    std::string name;
    std::string icon;
    std::string class_name;
};

// Manifest keys compare ASCII case-insensitively, as the C# StringComparer.OrdinalIgnoreCase does.
struct IgnoreCaseLess {
    bool operator()(const std::string& a, const std::string& b) const noexcept;
};

using Manifest = std::map<std::string, std::string, IgnoreCaseLess>;

struct JarInfo {
    std::optional<std::string> name;
    std::optional<std::string> vendor;
    std::optional<std::string> version;
    std::optional<std::string> midlet_main_class;
    std::vector<MidletEntry> midlets;
    std::vector<std::string> entries;
    std::map<std::string, std::string> attributes;

    // Human-readable summary. Lines end with '\n' (the C# uses the platform newline).
    std::string describe(const std::string& file_name) const;
};

// Reads the central directory and manifest. Throws std::runtime_error for malformed archives,
// unsupported compression methods, and zip64 archives.
JarInfo read_jar(const std::uint8_t* data, std::size_t size);
JarInfo read_jar(const std::vector<std::uint8_t>& bytes);

// Returns the uncompressed contents of one entry, or std::nullopt if no entry has that name.
std::optional<std::vector<std::uint8_t>> read_entry(const std::uint8_t* data, std::size_t size,
                                                    std::string_view name);
inline std::optional<std::vector<std::uint8_t>> read_entry(const std::vector<std::uint8_t>& bytes,
                                                           std::string_view name) {
    return read_entry(bytes.data(), bytes.size(), name);
}

// Names of all entries in central-directory order.
std::vector<std::string> entry_names(const std::uint8_t* data, std::size_t size);
inline std::vector<std::string> entry_names(const std::vector<std::uint8_t>& bytes) {
    return entry_names(bytes.data(), bytes.size());
}

// Manifest lines are "Key: value". A line starting with a space continues the previous value.
Manifest parse_manifest(std::string_view text);

}  // namespace microemu::jar
