// Checks for the JAR settings and RMS scope port (uwp-template/MainPage.xaml.cs).
#include <cstdio>
#include <string>
#include <vector>

#include "shell/jar_settings.hpp"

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
    // FNV-1a 32-bit reference vectors.
    CHECK(fnv1a32(u"") == 0x811c9dc5u);
    CHECK(fnv1a32(u"a") == 0xe40c292cu);
    CHECK(hash_hex(u"a") == "e40c292c");
    CHECK(hash_hex(u"") == "811c9dc5");

    // Defaults, and clamping of out-of-range values.
    {
        JarLaunchSettings d = parse_jar_settings({});
        CHECK(d.midlet_index == 0 && d.width == 240 && d.height == 320);
        CHECK(d.scale == 1.0 && d.keypad == "keep" && d.dual_core);

        JarLaunchSettings s = parse_jar_settings({
            "midlet=-2", "width=50", "height=2000", "scale=9", "keypad=show", "dualcore=FALSE",
        });
        CHECK(s.midlet_index == 0);
        CHECK(s.width == 240);   // 50 is below 96
        CHECK(s.height == 320);  // 2000 is above 1920
        CHECK(s.scale == 1.0);   // 9 is above 4.0
        CHECK(s.keypad == "show");
        CHECK(!s.dual_core);
    }
    {
        JarLaunchSettings s = parse_jar_settings({
            "  midlet = 3 ", "width=480", "height=800", "scale=1.5", "dualcore=yes", "garbage", "=x", "scale=0x2",
        });
        CHECK(s.midlet_index == 3);
        CHECK(s.width == 480 && s.height == 800);
        CHECK(s.scale == 1.5);    // the later "scale=0x2" is rejected, so 1.5 stays
        CHECK(s.dual_core);       // anything other than "false" is on
    }

    // Format, and the round trip through parse.
    {
        JarLaunchSettings s;
        s.midlet_index = 2;
        s.width = 176;
        s.height = 208;
        s.scale = 1.5;
        s.keypad = "hide";
        s.dual_core = false;
        auto lines = format_jar_settings(s);
        CHECK(lines.size() == 6);
        CHECK(lines[0] == "midlet=2");
        CHECK(lines[3] == "scale=1.5");
        CHECK(lines[5] == "dualcore=false");
        JarLaunchSettings back = parse_jar_settings(lines);
        CHECK(back.midlet_index == 2 && back.width == 176 && back.height == 208);
        CHECK(back.scale == 1.5 && back.keypad == "hide" && !back.dual_core);
    }

    // Record-store scope: sanitized, 24-character prefix, then the hash.
    {
        CHECK(sanitize_segment(u"My Game!") == u"My_Game_");
        CHECK(sanitize_segment(u"") == u"app");
        const std::u16string scope = rms_scope(u"My Game", u"Acme", u"com.acme.Main", u"fallback");
        CHECK(scope.compare(0, 7, u"My_Game") == 0);
        CHECK(scope.size() == 7 + 1 + 8);  // prefix, '_', eight hex digits
        // Without a name the fallback names the scope.
        const std::u16string fb = rms_scope(u"", u"", u"", u"fallback.jar");
        CHECK(fb.compare(0, 12, u"fallback_jar") == 0);
        // Long names are cut to 24 characters.
        const std::u16string longname(40, u'a');
        CHECK(rms_scope(longname, u"", u"", u"").size() == 24 + 1 + 8);
    }

    // Recent-JAR file names.
    CHECK(safe_recent_file_name(u"my game.JAR") == u"my_game.JAR");
    CHECK(safe_recent_file_name(u"game") == u"game.jar");
    CHECK(safe_recent_file_name(u"a-b_c.jar") == u"a-b_c.jar");

    if (failures == 0) {
        std::printf("shell_jar_settings_test: all checks passed\n");
        return 0;
    }
    std::printf("shell_jar_settings_test: %d failure(s)\n", failures);
    return 1;
}
