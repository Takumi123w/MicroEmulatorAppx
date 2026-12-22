#pragma once
// Port of the recent-JAR index handling in uwp-template/MainPage.xaml.cs
// (LoadRecentJars / SaveRecentJars). File access stays in the view; this
// model owns the index format and the load rules.

#include <functional>
#include <optional>
#include <string>
#include <vector>

namespace microemu::shell {

struct RecentJarEntry {
    std::u16string file_name;
    std::u16string display_name;
    std::u16string stored_file;
    std::u16string version;
};

// Parses one tab-separated index line: fileName, displayName, storedFile and
// an optional version. Returns nullopt for blank lines or fewer than three
// fields. Fields are trimmed; the display name falls back to the file name.
std::optional<RecentJarEntry> parse_recent_line(const std::u16string& line);

// Formats one entry as an index line. Tabs inside the first, second and
// fourth fields become spaces, as in SaveRecentJars.
std::u16string format_recent_line(const RecentJarEntry& entry);

// Applies the LoadRecentJars rules to index lines. Entries with an empty or
// already-seen file name (case-insensitive) are skipped, and so are entries
// whose stored file is missing according to stored_exists.
std::vector<RecentJarEntry> load_recent_entries(
    const std::vector<std::u16string>& lines,
    const std::function<bool(const std::u16string& stored_file)>& stored_exists);

}  // namespace microemu::shell
