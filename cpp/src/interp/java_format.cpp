#include "interp/java_format.hpp"

#include <algorithm>
#include <charconv>
#include <cmath>
#include <cstdint>
#include <limits>
#include <optional>
#include <stdexcept>
#include <string>

#include "interp/java_throw.hpp"

namespace microemu::interp::java_format {
namespace {

[[noreturn]] void number_format(const std::string& message) {
    throw JavaThrow("java/lang/NumberFormatException", message);
}

std::string utf8_of_ascii(std::u16string_view s) {
    std::string out;
    out.reserve(s.size());
    for (char16_t c : s) out.push_back(c < 0x80 ? static_cast<char>(c) : '?');
    return out;
}

int digit_value(char16_t c) {
    if (c >= u'0' && c <= u'9') return c - u'0';
    if (c >= u'a' && c <= u'z') return c - u'a' + 10;
    if (c >= u'A' && c <= u'Z') return c - u'A' + 10;
    return -1;
}

// Accumulates magnitude with overflow checks against the allowed range for the sign.
std::int64_t parse_integral(std::u16string_view s, int radix, std::int64_t min, std::int64_t max) {
    if (radix < 2 || radix > 36) number_format("radix " + std::to_string(radix) + " out of range");
    const std::string shown = "For input string: \"" + utf8_of_ascii(s) + "\"";
    std::size_t i = 0;
    bool neg = false;
    if (!s.empty() && (s[0] == u'-' || s[0] == u'+')) {
        neg = s[0] == u'-';
        i = 1;
    }
    if (i >= s.size()) number_format(shown);

    // Largest magnitude allowed: max for positive, -min for negative (one more than max).
    const std::uint64_t limit = neg ? static_cast<std::uint64_t>(-(min + 1)) + 1u : static_cast<std::uint64_t>(max);
    std::uint64_t acc = 0;
    for (; i < s.size(); ++i) {
        const int d = digit_value(s[i]);
        if (d < 0 || d >= radix) number_format(shown);
        const auto r = static_cast<std::uint64_t>(radix);
        const auto ud = static_cast<std::uint64_t>(d);
        if (acc > (limit - ud) / r) number_format(shown);
        acc = acc * r + ud;
    }
    if (neg) {
        if (acc == static_cast<std::uint64_t>(-(min + 1)) + 1u) return min;
        return -static_cast<std::int64_t>(acc);
    }
    return static_cast<std::int64_t>(acc);
}

// Turns a shortest round-trip scientific form such as "1.2345e+02" into Java's layout.
std::string format_scientific(std::string_view text, bool negative, bool plain_range) {
    const std::size_t e = text.find('e');
    int exp10 = 0;
    std::string mant(text);
    if (e != std::string_view::npos) {
        std::string_view ex = text.substr(e + 1);
        if (!ex.empty() && ex.front() == '+') ex.remove_prefix(1);
        const auto r = std::from_chars(ex.data(), ex.data() + ex.size(), exp10);
        if (r.ec != std::errc()) throw std::logic_error("java_format: bad exponent");
        mant = std::string(text.substr(0, e));
    }
    const std::size_t dot = mant.find('.');
    std::string digits = dot != std::string::npos ? mant.substr(0, dot) + mant.substr(dot + 1) : mant;
    std::int64_t point_pos = static_cast<std::int64_t>(dot != std::string::npos ? dot : mant.size()) + exp10;

    std::size_t lead = 0;
    while (lead + 1 < digits.size() && digits[lead] == '0') ++lead;
    digits.erase(0, lead);
    point_pos -= static_cast<std::int64_t>(lead);
    while (digits.size() > 1 && digits.back() == '0') digits.pop_back();
    if (digits.empty()) digits = "0";

    const std::int64_t sci_exp = point_pos - 1;
    std::string out;
    if (negative) out.push_back('-');
    if (plain_range) {
        if (sci_exp >= 0) {
            const auto int_len = static_cast<std::size_t>(sci_exp + 1);
            std::string int_part = digits.size() > int_len ? digits.substr(0, int_len) : digits;
            if (int_part.size() < int_len) int_part.append(int_len - int_part.size(), '0');
            const std::string frac = digits.size() > int_len ? digits.substr(int_len) : "0";
            out += int_part + "." + frac;
        } else {
            out += "0.";
            out.append(static_cast<std::size_t>(-sci_exp - 1), '0');
            out += digits;
        }
    } else {
        const std::string frac = digits.size() > 1 ? digits.substr(1) : "0";
        out += digits[0];
        out += "." + frac + "E" + std::to_string(sci_exp);
    }
    return out;
}

// Shared body for Double.toString and Float.toString, given the shortest scientific text of |x|.
template <typename Float>
std::string java_float_string(Float x) {
    if (std::isnan(x)) return "NaN";
    if (std::isinf(x)) return x > 0 ? "Infinity" : "-Infinity";
    if (x == 0) return std::signbit(x) ? "-0.0" : "0.0";
    char buf[64];
    const auto r = std::to_chars(buf, buf + sizeof buf, std::fabs(x), std::chars_format::scientific);
    if (r.ec != std::errc()) throw std::logic_error("java_format: to_chars failed");
    const std::string_view text(buf, static_cast<std::size_t>(r.ptr - buf));
    // Plain notation for 1e-3 <= |x| < 1e7 corresponds to scientific exponents -3..6.
    const std::size_t e = text.find('e');
    int exp10 = 0;
    std::string_view ex = text.substr(e + 1);
    if (!ex.empty() && ex.front() == '+') ex.remove_prefix(1);
    std::from_chars(ex.data(), ex.data() + ex.size(), exp10);
    const bool plain = exp10 >= -3 && exp10 < 7;
    return format_scientific(text, x < 0, plain);
}

}  // namespace

std::int32_t parse_int(std::u16string_view s, int radix) {
    return static_cast<std::int32_t>(parse_integral(s, radix, std::numeric_limits<std::int32_t>::min(),
                                                    std::numeric_limits<std::int32_t>::max()));
}

std::int64_t parse_long(std::u16string_view s, int radix) {
    return parse_integral(s, radix, std::numeric_limits<std::int64_t>::min(), std::numeric_limits<std::int64_t>::max());
}

std::string to_string(double d) {
    return java_float_string(d);
}

std::string to_string_float(float f) {
    return java_float_string(f);
}

int compare_to(std::u16string_view a, std::u16string_view b) {
    const std::size_t n = std::min(a.size(), b.size());
    for (std::size_t i = 0; i < n; ++i) {
        if (a[i] != b[i]) return static_cast<int>(a[i]) - static_cast<int>(b[i]);
    }
    return static_cast<int>(a.size()) - static_cast<int>(b.size());
}

namespace {
char16_t to_upper(char16_t c) {
    if (c >= u'a' && c <= u'z') return static_cast<char16_t>(c - 32);
    if (c >= 0xE0 && c <= 0xFE && c != 0xF7) return static_cast<char16_t>(c - 32);
    if (c == 0xFF) return 0x178;
    return c;
}
char16_t to_lower(char16_t c) {
    if (c >= u'A' && c <= u'Z') return static_cast<char16_t>(c + 32);
    if (c >= 0xC0 && c <= 0xDE && c != 0xD7) return static_cast<char16_t>(c + 32);
    if (c == 0x178) return 0xFF;
    return c;
}
}  // namespace

std::u16string fold_case(std::u16string_view s) {
    std::u16string out(s);
    for (char16_t& c : out) c = to_lower(to_upper(c));
    return out;
}

std::int32_t string_hash(std::u16string_view s) {
    std::uint32_t h = 0;
    for (char16_t c : s) h = 31u * h + static_cast<std::uint32_t>(c);
    return static_cast<std::int32_t>(h);
}

std::string to_utf8(std::u16string_view s) {
    std::string out;
    out.reserve(s.size());
    for (std::size_t i = 0; i < s.size(); ++i) {
        std::uint32_t cp = s[i];
        if (cp >= 0xD800 && cp <= 0xDBFF && i + 1 < s.size()) {
            std::uint32_t lo = s[i + 1];
            if (lo >= 0xDC00 && lo <= 0xDFFF) {
                cp = 0x10000u + ((cp - 0xD800u) << 10) + (lo - 0xDC00u);
                ++i;
            }
        }
        if (cp < 0x80) {
            out.push_back(static_cast<char>(cp));
        } else if (cp < 0x800) {
            out.push_back(static_cast<char>(0xC0u | (cp >> 6)));
            out.push_back(static_cast<char>(0x80u | (cp & 0x3Fu)));
        } else if (cp < 0x10000) {
            out.push_back(static_cast<char>(0xE0u | (cp >> 12)));
            out.push_back(static_cast<char>(0x80u | ((cp >> 6) & 0x3Fu)));
            out.push_back(static_cast<char>(0x80u | (cp & 0x3Fu)));
        } else {
            out.push_back(static_cast<char>(0xF0u | (cp >> 18)));
            out.push_back(static_cast<char>(0x80u | ((cp >> 12) & 0x3Fu)));
            out.push_back(static_cast<char>(0x80u | ((cp >> 6) & 0x3Fu)));
            out.push_back(static_cast<char>(0x80u | (cp & 0x3Fu)));
        }
    }
    return out;
}

std::u16string from_utf8(std::string_view s) {
    std::u16string out;
    out.reserve(s.size());
    std::size_t i = 0;
    while (i < s.size()) {
        auto b0 = static_cast<unsigned char>(s[i]);
        std::uint32_t cp = 0;
        std::size_t extra = 0;
        if (b0 < 0x80) {
            cp = b0;
        } else if ((b0 & 0xE0) == 0xC0 && i + 1 < s.size()) {
            cp = b0 & 0x1Fu;
            extra = 1;
        } else if ((b0 & 0xF0) == 0xE0 && i + 2 < s.size()) {
            cp = b0 & 0x0Fu;
            extra = 2;
        } else if ((b0 & 0xF8) == 0xF0 && i + 3 < s.size()) {
            cp = b0 & 0x07u;
            extra = 3;
        } else {
            out.push_back(static_cast<char16_t>(b0));
            ++i;
            continue;
        }
        bool ok = true;
        for (std::size_t k = 1; k <= extra; ++k) {
            auto bk = static_cast<unsigned char>(s[i + k]);
            if ((bk & 0xC0) != 0x80) { ok = false; break; }
            cp = (cp << 6) | (bk & 0x3Fu);
        }
        if (!ok) {
            out.push_back(static_cast<char16_t>(b0));
            ++i;
            continue;
        }
        i += extra + 1;
        if (cp <= 0xFFFF) {
            out.push_back(static_cast<char16_t>(cp));
        } else {
            cp -= 0x10000u;
            out.push_back(static_cast<char16_t>(0xD800u + (cp >> 10)));
            out.push_back(static_cast<char16_t>(0xDC00u + (cp & 0x3FFu)));
        }
    }
    return out;
}

}  // namespace microemu::interp::java_format
