#include "shell/recent_jars.hpp"

#include <cctype>
#include <set>

namespace microemu::shell {
namespace {

bool is_blank(char16_t c) {
    return c == u' ' || c == u'\t' || c == u'\r' || c == u'\n';
}

std::u16string trim(const std::u16string& s) {
    std::size_t b = 0, e = s.size();
    while (b < e && is_blank(s[b])) ++b;
    while (e > b && is_blank(s[e - 1])) --e;
    return s.substr(b, e - b);
}

std::u16string replace_tabs(const std::u16string& s) {
    std::u16string out = s;
    for (char16_t& c : out) {
        if (c == u'\t') c = u' ';
    }
    return out;
}

std::u16string fold_ascii_lower(const std::u16string& s) {
    std::u16string out = s;
    for (char16_t& c : out) {
        if (c >= u'A' && c <= u'Z') c = static_cast<char16_t>(c + 32);
    }
    return out;
}

}  // namespace

std::optional<RecentJarEntry> parse_recent_line(const std::u16string& line) {
    if (trim(line).empty()) return std::nullopt;

    std::vector<std::u16string> parts;
    std::size_t start = 0;
    while (true) {
        std::size_t tab = line.find(u'\t', start);
        if (tab == std::u16string::npos) {
            parts.push_back(line.substr(start));
            break;
        }
        parts.push_back(line.substr(start, tab - start));
        start = tab + 1;
    }
    if (parts.size() < 3) return std::nullopt;

    RecentJarEntry e;
    e.file_name = trim(parts[0]);
    e.display_name = trim(parts[1]);
    e.stored_file = trim(parts[2]);
    e.version = parts.size() >= 4 ? trim(parts[3]) : u"";
    if (e.display_name.empty()) e.display_name = e.file_name;
    return e;
}

std::u16string format_recent_line(const RecentJarEntry& entry) {
    return replace_tabs(entry.file_name) + u"\t" + replace_tabs(entry.display_name) + u"\t" +
           entry.stored_file + u"\t" + replace_tabs(entry.version);
}

std::vector<RecentJarEntry> load_recent_entries(
    const std::vector<std::u16string>& lines,
    const std::function<bool(const std::u16string& stored_file)>& stored_exists) {
    std::vector<RecentJarEntry> out;
    std::set<std::u16string> seen;
    for (const auto& line : lines) {
        auto parsed = parse_recent_line(line);
        if (!parsed) continue;
        RecentJarEntry& e = *parsed;
        if (e.file_name.empty()) continue;
        if (!seen.insert(fold_ascii_lower(e.file_name)).second) continue;
        if (stored_exists && !stored_exists(e.stored_file)) continue;
        out.push_back(std::move(e));
    }
    return out;
}

}  // namespace microemu::shell
