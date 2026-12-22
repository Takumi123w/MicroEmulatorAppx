// Per-JAR launch settings and the record-store scope name. Port of the logic in
// uwp-template/MainPage.xaml.cs (JarLaunchSettings, LoadJarSettings, SaveJarSettings, ComputeRmsScope,
// SafeRecentFileName). The file-system and UI parts stay in the Windows view.
#pragma once

#include <cstdint>
#include <functional>
#include <string>
#include <vector>

namespace microemu::shell {

struct JarLaunchSettings {
    int midlet_index = 0;
    int width = 240;
    int height = 320;
    double scale = 1.0;
    std::string keypad = "keep";  // "show", "hide" or "keep"
    bool dual_core = true;        // false restores the single-thread interpreter lock
};

// Reads the "key=value" lines of a settings file. Invalid values keep the default, as in the C#:
// width 96..1080, height 96..1920, scale 0.5..4.0, midlet index clamped to 0 or more.
JarLaunchSettings parse_jar_settings(const std::vector<std::string>& lines);

// The lines written to the settings file, in the same order as the C#.
std::vector<std::string> format_jar_settings(const JarLaunchSettings& s);

// FNV-1a over UTF-16 code units, as the C# code hashes strings.
std::uint32_t fnv1a32(const std::u16string& raw);
// The hash as 8 lowercase hex digits ("x8").
std::string hash_hex(const std::u16string& raw);

// Predicate deciding which characters are kept as they are. The C# uses char.IsLetterOrDigit;
// the default here accepts ASCII letters and digits only.
using CharPredicate = std::function<bool(char16_t)>;
bool ascii_letter_or_digit(char16_t c);

// Replaces each character that fails `keep` with '_'. Returns "app" for an empty result.
std::u16string sanitize_segment(const std::u16string& s, const CharPredicate& keep = ascii_letter_or_digit);

// The record-store scope of a JAR: a sanitized, 24-character prefix of its name (or the fallback
// name), then '_' and the hash of name|vendor|midlet class|fallback. Name and vendor are empty
// when the JAR has no manifest.
std::u16string rms_scope(const std::u16string& name, const std::u16string& vendor,
                         const std::u16string& midlet_class, const std::u16string& fallback_name,
                         const CharPredicate& keep = ascii_letter_or_digit);

// File name for a recent JAR: keeps letters, digits, '.', '-' and '_' (others become '_'), and
// ends with ".jar".
std::u16string safe_recent_file_name(const std::u16string& file_name,
                                     const CharPredicate& keep = ascii_letter_or_digit);

}  // namespace microemu::shell
