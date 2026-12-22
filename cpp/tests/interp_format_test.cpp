// Checks for JavaFormat (number/string text forms) and HostSig (host opcode lookup).
#include <cmath>
#include <cstdio>
#include <limits>
#include <stdexcept>
#include <string>

#include "interp/host_sig.hpp"
#include "interp/java_format.hpp"
#include "interp/java_throw.hpp"

using namespace microemu::interp;
using namespace microemu::interp::java_format;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

template <typename F>
static std::string nfe_message(F fn) {
    try {
        fn();
    } catch (const JavaThrow& t) {
        return t.class_name() == "java/lang/NumberFormatException" && t.message() ? *t.message() : "<other>";
    }
    return "<none>";
}

static void test_parse_int_long() {
    CHECK(parse_int(u"123", 10) == 123);
    CHECK(parse_int(u"-45", 10) == -45);
    CHECK(parse_int(u"+7", 10) == 7);
    CHECK(parse_int(u"ff", 16) == 255);
    CHECK(parse_int(u"-80000000", 16) == std::numeric_limits<std::int32_t>::min());
    CHECK(parse_int(u"2147483647", 10) == std::numeric_limits<std::int32_t>::max());
    CHECK(nfe_message([] { (void)parse_int(u"2147483648", 10); }) == "For input string: \"2147483648\"");
    CHECK(nfe_message([] { (void)parse_int(u"-2147483649", 10); }) == "For input string: \"-2147483649\"");
    CHECK(nfe_message([] { (void)parse_int(u"", 10); }) == "For input string: \"\"");
    CHECK(nfe_message([] { (void)parse_int(u"-", 10); }) == "For input string: \"-\"");
    CHECK(nfe_message([] { (void)parse_int(u"1 2", 10); }) == "For input string: \"1 2\"");
    CHECK(nfe_message([] { (void)parse_int(u"12", 1); }) == "radix 1 out of range");
    CHECK(parse_long(u"-9223372036854775808", 10) == std::numeric_limits<std::int64_t>::min());
    CHECK(nfe_message([] { (void)parse_long(u"9223372036854775808", 10); }) ==
          "For input string: \"9223372036854775808\"");
}

static void test_double_to_string() {
    CHECK(to_string(1.0) == "1.0");
    CHECK(to_string(100.0) == "100.0");
    CHECK(to_string(0.5) == "0.5");
    CHECK(to_string(0.001) == "0.001");
    CHECK(to_string(1234567.0) == "1234567.0");
    CHECK(to_string(9999999.0) == "9999999.0");
    CHECK(to_string(1e7) == "1.0E7");
    CHECK(to_string(12345678.9) == "1.23456789E7");
    CHECK(to_string(0.0001) == "1.0E-4");
    CHECK(to_string(-2.5) == "-2.5");
    CHECK(to_string(0.0) == "0.0");
    CHECK(to_string(-0.0) == "-0.0");
    CHECK(to_string(std::nan("")) == "NaN");
    CHECK(to_string(std::numeric_limits<double>::infinity()) == "Infinity");
    CHECK(to_string(-std::numeric_limits<double>::infinity()) == "-Infinity");
    CHECK(to_string(0.1 + 0.2) == "0.30000000000000004");
}

static void test_float_to_string() {
    CHECK(to_string_float(3.14f) == "3.14");
    CHECK(to_string_float(0.1f) == "0.1");
    CHECK(to_string_float(100.0f) == "100.0");
    CHECK(to_string_float(1.0e10f) == "1.0E10");
    CHECK(to_string_float(-0.0f) == "-0.0");
}

static void test_strings() {
    CHECK(compare_to(u"abc", u"abd") < 0);
    CHECK(compare_to(u"abc", u"ab") == 1);
    CHECK(compare_to(u"ab", u"abc") == -1);
    CHECK(compare_to(u"same", u"same") == 0);
    CHECK(fold_case(u"AbC\u00C9") == u"abc\u00E9");
    CHECK(string_hash(u"") == 0);
    CHECK(string_hash(u"hello") == 99162322);
    // Wrapping: a long string must not trap on overflow.
    const std::u16string big(200, u'z');
    (void)string_hash(big);
}

static void test_host_sig() {
    CHECK(resolve_host_op(HostFamily::graphics, "fillRect", "(IIII)V") == HostOp::g_fill_rect);
    CHECK(resolve_host_op(HostFamily::graphics, "setColor", "(I)V") == HostOp::g_set_color_i);
    CHECK(resolve_host_op(HostFamily::graphics, "setColor", "(III)V") == HostOp::g_set_color_iii);
    CHECK(resolve_host_op(HostFamily::image, "getWidth", "()I") == HostOp::img_get_width);
    CHECK(resolve_host_op(HostFamily::graphics, "getWidth", "()I") == HostOp::unknown);  // family separates
    CHECK(resolve_host_op(HostFamily::font, "charWidth", "(C)I") == HostOp::f_char_width);
    CHECK(resolve_host_op(HostFamily::font, "fillRect", "(IIII)V") == HostOp::unknown);
    CHECK(resolve_host_op(HostFamily::graphics, "fillRect", "(IIIJ)V") == HostOp::unknown);  // descriptor matters
}

int main() {
    test_parse_int_long();
    test_double_to_string();
    test_float_to_string();
    test_strings();
    test_host_sig();
    if (failures == 0) std::printf("interp_format_test: all checks passed\n");
    return failures == 0 ? 0 : 1;
}
