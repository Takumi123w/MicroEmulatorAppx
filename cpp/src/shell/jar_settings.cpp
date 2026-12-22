#include "shell/jar_settings.hpp"

#include <cctype>
#include <charconv>
#include <cstdio>
#include <cstdlib>
#include <system_error>

namespace microemu::shell {
namespace {

std::string trim(const std::string& s) {
    const char* ws = " \t\r\n";
    const auto b = s.find_first_not_of(ws);
    if (b == std::string::npos) return "";
    const auto e = s.find_last_not_of(ws);
    return s.substr(b, e - b + 1);
}

// int.TryParse with the default NumberStyles.Integer: optional sign, then digits, no overflow.
bool parse_int(const std::string& v, int& out) {
    int value = 0;
    const char* first = v.data();
    const char* last = v.data() + v.size();
    if (first != last && *first == '+') ++first;  // from_chars does not accept a leading '+'
    auto [ptr, ec] = std::from_chars(first, last, value);
    if (ec != std::errc() || ptr != last || first == last) return false;
    out = value;
    return true;
}

// double.TryParse with NumberStyles.Float and the invariant culture: decimal digits, sign,
// decimal point and exponent only (no hex, inf or nan).
bool parse_double(const std::string& v, double& out) {
    if (v.empty()) return false;
    for (char c : v) {
        if (!((c >= '0' && c <= '9') || c == '+' || c == '-' || c == '.' || c == 'e' || c == 'E')) return false;
    }
    char* end = nullptr;
    const double value = std::strtod(v.c_str(), &end);
    if (end != v.c_str() + v.size()) return false;
    out = value;
    return true;
}

}  // namespace

JarLaunchSettings parse_jar_settings(const std::vector<std::string>& lines) {
    JarLaunchSettings s;
    for (const std::string& line : lines) {
        const auto eq = line.find('=');
        if (eq == std::string::npos || eq == 0) continue;
        const std::string k = trim(line.substr(0, eq));
        const std::string v = trim(line.substr(eq + 1));
        int iv = 0;
        double dv = 0;
        if (k == "midlet" && parse_int(v, iv)) {
            s.midlet_index = iv < 0 ? 0 : iv;
        } else if (k == "width" && parse_int(v, iv) && iv >= 96 && iv <= 1080) {
            s.width = iv;
        } else if (k == "height" && parse_int(v, iv) && iv >= 96 && iv <= 1920) {
            s.height = iv;
        } else if (k == "scale" && parse_double(v, dv) && dv >= 0.5 && dv <= 4.0) {
            s.scale = dv;
        } else if (k == "keypad") {
            s.keypad = v;
        } else if (k == "dualcore") {
            std::string lower = v;
            for (char& c : lower) c = static_cast<char>(std::tolower(static_cast<unsigned char>(c)));
            s.dual_core = lower != "false";
        }
    }
    return s;
}

std::vector<std::string> format_jar_settings(const JarLaunchSettings& s) {
    char buf[64];
    auto [end, ec] = std::to_chars(buf, buf + sizeof buf, s.scale);
    const std::string scale(buf, end);
    return {
        "midlet=" + std::to_string(s.midlet_index),
        "width=" + std::to_string(s.width),
        "height=" + std::to_string(s.height),
        "scale=" + scale,
        "keypad=" + (s.keypad.empty() ? std::string("keep") : s.keypad),
        std::string("dualcore=") + (s.dual_core ? "true" : "false"),
    };
}

std::uint32_t fnv1a32(const std::u16string& raw) {
    std::uint32_t hash = 2166136261u;
    for (char16_t ch : raw) {
        hash ^= ch;
        hash *= 16777619u;
    }
    return hash;
}

std::string hash_hex(const std::u16string& raw) {
    char buf[9];
    std::snprintf(buf, sizeof buf, "%08x", fnv1a32(raw));
    return buf;
}

bool ascii_letter_or_digit(char16_t c) {
    return (c >= u'0' && c <= u'9') || (c >= u'a' && c <= u'z') || (c >= u'A' && c <= u'Z');
}

std::u16string sanitize_segment(const std::u16string& s, const CharPredicate& keep) {
    std::u16string out;
    out.reserve(s.size());
    for (char16_t c : s) out.push_back(keep(c) ? c : u'_');
    return out.empty() ? u"app" : out;
}

std::u16string rms_scope(const std::u16string& name, const std::u16string& vendor,
                         const std::u16string& midlet_class, const std::u16string& fallback_name,
                         const CharPredicate& keep) {
    const std::u16string raw = name + u"|" + vendor + u"|" + midlet_class + u"|" + fallback_name;
    std::u16string prefix = sanitize_segment(name.empty() ? fallback_name : name, keep);
    if (prefix.size() > 24) prefix.resize(24);
    std::u16string hex;
    for (char c : hash_hex(raw)) hex.push_back(static_cast<char16_t>(c));
    return prefix + u"_" + hex;
}

std::u16string safe_recent_file_name(const std::u16string& file_name, const CharPredicate& keep) {
    std::u16string s;
    for (char16_t c : file_name) {
        s.push_back(keep(c) || c == u'.' || c == u'-' || c == u'_' ? c : u'_');
    }
    std::u16string lower;
    for (char16_t c : s) lower.push_back(c >= u'A' && c <= u'Z' ? static_cast<char16_t>(c + 32) : c);
    if (lower.size() < 4 || lower.compare(lower.size() - 4, 4, u".jar") != 0) s += u".jar";
    return s;
}

}  // namespace microemu::shell
