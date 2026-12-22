// Port of uwp-template/Interp/JavaFormat.cs: Java's text forms of numbers and strings.
// Strings are UTF-16 (std::u16string) to match Java char semantics.
// Limitation: FoldCase maps ASCII and Latin-1 letters only; other code units are returned unchanged
// (the C# uses full Unicode invariant case mapping).
#pragma once

#include <cstdint>
#include <string>
#include <string_view>

namespace microemu::interp::java_format {

// Integer.parseInt / Long.parseLong: optional single sign, digits in the radix, no spaces, no overflow.
// Throws JavaThrow("java/lang/NumberFormatException", ...) on bad input.
std::int32_t parse_int(std::u16string_view s, int radix);
std::int64_t parse_long(std::u16string_view s, int radix);

// Double.toString / Float.toString (shortest round-trip digits, JDK layout).
std::string to_string(double d);
std::string to_string_float(float f);

// String.compareTo: first differing code unit's difference, else length difference.
int compare_to(std::u16string_view a, std::u16string_view b);

// compareToIgnoreCase folding: each unit goes to upper case, then lower case.
std::u16string fold_case(std::u16string_view s);

// String.hashCode, with 32-bit wrapping arithmetic.
std::int32_t string_hash(std::u16string_view s);

// UTF-16 <-> UTF-8 (including surrogate pairs) for host bridges and resource names.
std::string to_utf8(std::u16string_view s);
std::u16string from_utf8(std::string_view s);

}  // namespace microemu::interp::java_format
