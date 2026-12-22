// Checks for the recent-JAR index port (uwp-template/MainPage.xaml.cs).
#include <cstdio>
#include <string>
#include <vector>

#include "shell/recent_jars.hpp"

using namespace microemu::shell;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

int main() {
    // Parsing: trimmed fields, optional version, display name fallback.
    {
        auto e = parse_recent_line(u"  game.jar \t Game \t game_1.jar \t 1.2 ");
        CHECK(e && e->file_name == u"game.jar" && e->display_name == u"Game");
        CHECK(e && e->stored_file == u"game_1.jar" && e->version == u"1.2");

        auto no_version = parse_recent_line(u"a.jar\tA\tstore.jar");
        CHECK(no_version && no_version->version.empty());

        auto fallback = parse_recent_line(u"b.jar\t\tb_store.jar");
        CHECK(fallback && fallback->display_name == u"b.jar");

        CHECK(!parse_recent_line(u""));
        CHECK(!parse_recent_line(u"   \t  "));
        CHECK(!parse_recent_line(u"only\ttwo"));
    }

    // Formatting replaces tabs in text fields, keeps the stored file as is.
    {
        RecentJarEntry e{u"a\tb.jar", u"Dis\tplay", u"a_store.jar", u"1\t0"};
        CHECK(format_recent_line(e) == u"a b.jar\tDis play\ta_store.jar\t1 0");
    }

    // Round trip through format and parse.
    {
        RecentJarEntry e{u"x.jar", u"X", u"x_1.jar", u"2.0"};
        auto back = parse_recent_line(format_recent_line(e));
        CHECK(back && back->file_name == e.file_name && back->display_name == e.display_name);
        CHECK(back && back->stored_file == e.stored_file && back->version == e.version);
    }

    // Load rules: blank lines skipped, duplicates skipped case-insensitively,
    // missing stored files skipped, first occurrence wins.
    {
        std::vector<std::u16string> lines = {
            u"A.jar\tAlpha\ta1.jar\t1.0",
            u"",
            u"a.jar\tAlpha again\ta2.jar",
            u"gone.jar\tGone\tmissing.jar",
            u"b.jar\tBeta\tb1.jar",
            u"bad line",
        };
        auto present = [](const std::u16string& f) { return f != u"missing.jar"; };
        auto entries = load_recent_entries(lines, present);
        CHECK(entries.size() == 2);
        CHECK(entries.size() == 2 && entries[0].file_name == u"A.jar");
        CHECK(entries.size() == 2 && entries[0].stored_file == u"a1.jar");
        CHECK(entries.size() == 2 && entries[1].file_name == u"b.jar");

        // With no existence check every well-formed, unique entry is kept.
        auto all = load_recent_entries(lines, nullptr);
        CHECK(all.size() == 3);
    }

    if (failures == 0) {
        std::printf("shell_recent_jars_test: all checks passed\n");
        return 0;
    }
    std::printf("shell_recent_jars_test: %d failure(s)\n", failures);
    return 1;
}
