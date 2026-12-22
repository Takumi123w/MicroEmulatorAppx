// Behavioural checks for the JAR reader and inflater (port of JarReader.cs).
// Fixtures in jar_fixtures.hpp were generated with Python zlib/zipfile.
#include <cstdio>
#include <stdexcept>
#include <string>
#include <vector>

#include "jar/inflate.hpp"
#include "jar/jar_reader.hpp"
#include "jar_fixtures.hpp"

using namespace microemu::jar;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

static std::string as_string(const std::vector<std::uint8_t>& v) {
    return std::string(v.begin(), v.end());
}

static void test_inflate_stored() {
    const auto out = inflate_raw(fixtures::kRawStored, sizeof fixtures::kRawStored, 17);
    CHECK(as_string(out) == "stored block text");
}

static void test_inflate_fixed() {
    const auto out = inflate_raw(fixtures::kRawFixed, sizeof fixtures::kRawFixed, 24);
    CHECK(as_string(out) == "hello hello hello hello");
}

static void test_inflate_dynamic_manifest() {
    const auto out = inflate_raw(fixtures::kRawDynamic, sizeof fixtures::kRawDynamic, 0);
    CHECK(out.size() > 400);
    CHECK(as_string(out).rfind("Manifest-Version: 1.0\r\n", 0) == 0);
}

static void test_inflate_rejects_truncated() {
    bool threw = false;
    try {
        (void)inflate_raw(fixtures::kRawFixed, 4, 24);
    } catch (const std::runtime_error&) {
        threw = true;
    }
    CHECK(threw);
}

static void test_read_jar_metadata() {
    const JarInfo info = read_jar(fixtures::kJar, sizeof fixtures::kJar);
    CHECK(info.entries.size() == 2);
    CHECK(info.entries[0] == "META-INF/MANIFEST.MF");
    CHECK(info.entries[1] == "res/a.txt");
    CHECK(info.name.value_or("") == "Demo");
    CHECK(info.vendor.value_or("") == "Acme");
    CHECK(info.version.value_or("") == "1.2.3");
    CHECK(!info.midlet_main_class.has_value());
    CHECK(info.midlets.size() == 2);
    if (info.midlets.size() == 2) {
        CHECK(info.midlets[0].name == "Demo App");
        CHECK(info.midlets[0].icon == "icon.png");
        CHECK(info.midlets[0].class_name == "com.acme.Demo");
        CHECK(info.midlets[1].name == "Second");
        CHECK(info.midlets[1].icon.empty());
        CHECK(info.midlets[1].class_name == "com.acme.Second");
    }
    // Continuation line: "X-Long: abc" followed by " def".
    CHECK(info.attributes.count("X-Long") == 1 && info.attributes.at("X-Long") == "abcdef");
}

static void test_read_jar_describe() {
    const JarInfo info = read_jar(fixtures::kJar, sizeof fixtures::kJar);
    const std::string text = info.describe("demo.jar");
    CHECK(text.find("File: demo.jar\n") == 0);
    CHECK(text.find("MIDlet-Name: Demo\n") != std::string::npos);
    CHECK(text.find("Entries in jar: 2\n") != std::string::npos);
    CHECK(text.find("MIDlet: Demo App  class com.acme.Demo\n") != std::string::npos);
}

static void test_read_entry_stored_and_deflated() {
    const auto a = read_entry(fixtures::kJar, sizeof fixtures::kJar, "res/a.txt");
    CHECK(a.has_value() && as_string(*a) == "hello");
    const auto m = read_entry(fixtures::kJar, sizeof fixtures::kJar, "META-INF/MANIFEST.MF");
    CHECK(m.has_value() && m->size() > 400);
    CHECK(!read_entry(fixtures::kJar, sizeof fixtures::kJar, "missing").has_value());
}

static void test_manifest_rules() {
    const Manifest m = parse_manifest("midlet-name: Lower\r\nNo colon here\n: bad\nKey:   spaced value  \n\nAfter: x");
    CHECK(m.count("MIDlet-Name") == 1 && m.at("MIDlet-Name") == "Lower");  // case-insensitive lookup
    CHECK(m.at("Key") == "spaced value  ");                                // only leading spaces trimmed
    CHECK(m.count("No colon here") == 0);
    CHECK(m.count("After") == 1 && m.at("After") == "x");                 // blank line resets continuation
}

static void test_manifest_continuation_without_key_is_ignored() {
    const Manifest m = parse_manifest(" orphan line\nA: 1");
    CHECK(m.size() == 1 && m.at("A") == "1");
}

static void test_rejects_non_zip() {
    const std::vector<std::uint8_t> junk(64, 0x41);
    bool threw = false;
    try {
        (void)read_jar(junk);
    } catch (const std::runtime_error&) {
        threw = true;
    }
    CHECK(threw);
}

int main() {
    test_inflate_stored();
    test_inflate_fixed();
    test_inflate_dynamic_manifest();
    test_inflate_rejects_truncated();
    test_read_jar_metadata();
    test_read_jar_describe();
    test_read_entry_stored_and_deflated();
    test_manifest_rules();
    test_manifest_continuation_without_key_is_ignored();
    test_rejects_non_zip();
    if (failures == 0) std::printf("jar_reader_test: all checks passed\n");
    return failures == 0 ? 0 : 1;
}
