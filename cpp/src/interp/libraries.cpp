// Port of uwp-template/Interp/Libraries.cs.
#include "interp/libraries.hpp"

#include <algorithm>
#include <atomic>
#include <bit>
#include <chrono>
#include <cmath>
#include <cstring>
#include <limits>
#include <stdexcept>

#include "interp/class_model.hpp"
#include "interp/host_bridge.hpp"
#include "interp/java_collections.hpp"
#include "interp/java_format.hpp"
#include "interp/java_throw.hpp"
#include "interp/java_util.hpp"
#include "interp/object_model.hpp"
#include "interp/vm.hpp"

namespace microemu::interp {

namespace {

std::optional<Value> unhandled_value;

std::u16string from_ascii(std::string_view s) { return java_format::from_utf8(s); }
std::string to_ascii(const std::u16string& s) { return java_format::to_utf8(s); }

Value jstr(const std::u16string& s) { return make_jstring(s); }
Value jstr(std::string_view s) { return make_jstring(java_format::from_utf8(s)); }

std::int32_t bool_v(bool b) { return b ? 1 : 0; }
bool truthy(const Value& v) { return as_int(v) != 0; }

std::u16string u16_arg(const std::size_t i, const std::vector<Value>& args) {
    return i < args.size() ? jstring_value(args[i]) : std::u16string();
}

std::shared_ptr<CharArray> char_array(const std::u16string& s) {
    auto a = std::make_shared<CharArray>(s.size());
    for (std::size_t i = 0; i < s.size(); ++i) a->data[i] = static_cast<std::uint16_t>(s[i]);
    return a;
}

int any_array_length(const Value& v) {
    if (!v.is_ref() || !v.as_ref()) return -1;
    Object* p = v.as_ref().get();
    if (auto* a = dynamic_cast<ArrayObj*>(p)) return static_cast<int>(a->length());
    if (auto* a = dynamic_cast<ByteArray*>(p)) return static_cast<int>(a->data.size());
    if (auto* a = dynamic_cast<CharArray*>(p)) return static_cast<int>(a->data.size());
    if (auto* a = dynamic_cast<ShortArray*>(p)) return static_cast<int>(a->data.size());
    if (auto* a = dynamic_cast<IntArray*>(p)) return static_cast<int>(a->data.size());
    if (auto* a = dynamic_cast<LongArray*>(p)) return static_cast<int>(a->data.size());
    if (auto* a = dynamic_cast<FloatArray*>(p)) return static_cast<int>(a->data.size());
    if (auto* a = dynamic_cast<DoubleArray*>(p)) return static_cast<int>(a->data.size());
    if (auto* a = dynamic_cast<RefArray*>(p)) return static_cast<int>(a->data.size());
    return -1;
}

template <typename T>
void copy_prim_range(PrimArray<T>& src, int sp, PrimArray<T>& dst, int dp, int n) {
    if (&src == &dst && dp > sp) {
        for (int i = n - 1; i >= 0; --i) {
            dst.data[static_cast<std::size_t>(dp + i)] = src.data[static_cast<std::size_t>(sp + i)];
        }
    } else {
        for (int i = 0; i < n; ++i) {
            dst.data[static_cast<std::size_t>(dp + i)] = src.data[static_cast<std::size_t>(sp + i)];
        }
    }
}

void do_arraycopy(const Value& src_v, int sp, const Value& dst_v, int dp, int n) {
    if (!src_v.is_ref() || !src_v.as_ref() || !dst_v.is_ref() || !dst_v.as_ref()) {
        throw JavaThrow("java/lang/NullPointerException", "arraycopy");
    }
    const int src_len = any_array_length(src_v);
    const int dst_len = any_array_length(dst_v);
    if (src_len < 0 || dst_len < 0) {
        throw JavaThrow("java/lang/ArrayStoreException", "arraycopy");
    }
    if (sp < 0 || dp < 0 || n < 0 || sp > src_len - n || dp > dst_len - n) {
        throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "arraycopy");
    }
    if (n == 0) return;
    Object* s = src_v.as_ref().get();
    Object* d = dst_v.as_ref().get();
    if (auto* sa = dynamic_cast<ArrayObj*>(s)) {
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            if (sa == da && dp > sp) {
                for (int i = n - 1; i >= 0; --i) da->elements[static_cast<std::size_t>(dp + i)] = sa->elements[static_cast<std::size_t>(sp + i)];
            } else {
                for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = sa->elements[static_cast<std::size_t>(sp + i)];
            }
            return;
        }
        if (auto* da = dynamic_cast<ByteArray*>(d)) {
            for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = static_cast<std::int8_t>(as_int(sa->elements[static_cast<std::size_t>(sp + i)]));
            return;
        }
        if (auto* da = dynamic_cast<CharArray*>(d)) {
            for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = static_cast<std::uint16_t>(as_int(sa->elements[static_cast<std::size_t>(sp + i)]));
            return;
        }
        if (auto* da = dynamic_cast<ShortArray*>(d)) {
            for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = static_cast<std::int16_t>(as_int(sa->elements[static_cast<std::size_t>(sp + i)]));
            return;
        }
        if (auto* da = dynamic_cast<IntArray*>(d)) {
            for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = as_int(sa->elements[static_cast<std::size_t>(sp + i)]);
            return;
        }
        if (auto* da = dynamic_cast<LongArray*>(d)) {
            for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = as_long(sa->elements[static_cast<std::size_t>(sp + i)]);
            return;
        }
        if (auto* da = dynamic_cast<FloatArray*>(d)) {
            for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = as_float(sa->elements[static_cast<std::size_t>(sp + i)]);
            return;
        }
        if (auto* da = dynamic_cast<DoubleArray*>(d)) {
            for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = as_double(sa->elements[static_cast<std::size_t>(sp + i)]);
            return;
        }
        if (auto* da = dynamic_cast<RefArray*>(d)) {
            for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = sa->elements[static_cast<std::size_t>(sp + i)];
            return;
        }
    }
    if (auto* sa = dynamic_cast<ByteArray*>(s)) {
        if (auto* da = dynamic_cast<ByteArray*>(d)) { copy_prim_range(*sa, sp, *da, dp, n); return; }
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = Value(static_cast<std::int32_t>(sa->data[static_cast<std::size_t>(sp + i)]));
            return;
        }
    }
    if (auto* sa = dynamic_cast<CharArray*>(s)) {
        if (auto* da = dynamic_cast<CharArray*>(d)) { copy_prim_range(*sa, sp, *da, dp, n); return; }
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = Value(static_cast<std::int32_t>(sa->data[static_cast<std::size_t>(sp + i)]));
            return;
        }
    }
    if (auto* sa = dynamic_cast<ShortArray*>(s)) {
        if (auto* da = dynamic_cast<ShortArray*>(d)) { copy_prim_range(*sa, sp, *da, dp, n); return; }
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = Value(static_cast<std::int32_t>(sa->data[static_cast<std::size_t>(sp + i)]));
            return;
        }
    }
    if (auto* sa = dynamic_cast<IntArray*>(s)) {
        if (auto* da = dynamic_cast<IntArray*>(d)) { copy_prim_range(*sa, sp, *da, dp, n); return; }
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = Value(sa->data[static_cast<std::size_t>(sp + i)]);
            return;
        }
    }
    if (auto* sa = dynamic_cast<LongArray*>(s)) {
        if (auto* da = dynamic_cast<LongArray*>(d)) { copy_prim_range(*sa, sp, *da, dp, n); return; }
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = Value(sa->data[static_cast<std::size_t>(sp + i)]);
            return;
        }
    }
    if (auto* sa = dynamic_cast<FloatArray*>(s)) {
        if (auto* da = dynamic_cast<FloatArray*>(d)) { copy_prim_range(*sa, sp, *da, dp, n); return; }
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = Value(sa->data[static_cast<std::size_t>(sp + i)]);
            return;
        }
    }
    if (auto* sa = dynamic_cast<DoubleArray*>(s)) {
        if (auto* da = dynamic_cast<DoubleArray*>(d)) { copy_prim_range(*sa, sp, *da, dp, n); return; }
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = Value(sa->data[static_cast<std::size_t>(sp + i)]);
            return;
        }
    }
    if (auto* sa = dynamic_cast<RefArray*>(s)) {
        if (auto* da = dynamic_cast<RefArray*>(d)) {
            if (sa == da && dp > sp) {
                for (int i = n - 1; i >= 0; --i) da->data[static_cast<std::size_t>(dp + i)] = sa->data[static_cast<std::size_t>(sp + i)];
            } else {
                for (int i = 0; i < n; ++i) da->data[static_cast<std::size_t>(dp + i)] = sa->data[static_cast<std::size_t>(sp + i)];
            }
            return;
        }
        if (auto* da = dynamic_cast<ArrayObj*>(d)) {
            for (int i = 0; i < n; ++i) da->elements[static_cast<std::size_t>(dp + i)] = sa->data[static_cast<std::size_t>(sp + i)];
            return;
        }
    }
    throw JavaThrow("java/lang/ArrayStoreException", "arraycopy");
}

bool char_array_to_u16(const Value& v, std::u16string& out, int off, int len) {
    if (!v.is_ref() || !v.as_ref()) return false;
    if (auto* ca = dynamic_cast<CharArray*>(v.as_ref().get())) {
        int n = static_cast<int>(ca->data.size());
        if (off < 0 || len < 0 || off > n - len) {
            throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "offset " + std::to_string(off));
        }
        out.clear();
        out.reserve(static_cast<std::size_t>(len));
        for (int i = off; i < off + len; ++i) out.push_back(static_cast<char16_t>(ca->data[static_cast<std::size_t>(i)]));
        return true;
    }
    auto* a = dynamic_cast<ArrayObj*>(v.as_ref().get());
    if (!a || a->component != 'C') return false;
    int n = static_cast<int>(a->length());
    if (off < 0 || len < 0 || off > n - len) {
        throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "offset " + std::to_string(off));
    }
    out.clear();
    out.reserve(static_cast<std::size_t>(len));
    for (int i = off; i < off + len; ++i) out.push_back(static_cast<char16_t>(as_int(a->elements[static_cast<std::size_t>(i)])));
    return true;
}

bool byte_array_to_bytes(const Value& v, std::vector<std::uint8_t>& out, int off, int len) {
    if (!v.is_ref() || !v.as_ref()) return false;
    if (auto* ba = dynamic_cast<ByteArray*>(v.as_ref().get())) {
        int n = static_cast<int>(ba->data.size());
        if (off < 0 || len < 0 || off > n - len) {
            throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "offset " + std::to_string(off));
        }
        out.resize(static_cast<std::size_t>(len));
        for (int i = 0; i < len; ++i) out[static_cast<std::size_t>(i)] = static_cast<std::uint8_t>(ba->data[static_cast<std::size_t>(off + i)]);
        return true;
    }
    auto* a = dynamic_cast<ArrayObj*>(v.as_ref().get());
    if (!a || a->component != 'B') return false;
    int n = static_cast<int>(a->length());
    if (off < 0 || len < 0 || off > n - len) {
        throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "offset " + std::to_string(off));
    }
    out.resize(static_cast<std::size_t>(len));
    for (int i = 0; i < len; ++i) out[static_cast<std::size_t>(i)] = static_cast<std::uint8_t>(as_int(a->elements[static_cast<std::size_t>(off + i)]));
    return true;
}

Value bytes_to_byte_array(const std::vector<std::uint8_t>& data) {
    // byte[] is ByteArray in this VM (see object_model.hpp).
    auto a = std::make_shared<ByteArray>(data.size());
    for (std::size_t i = 0; i < data.size(); ++i) {
        a->data[i] = static_cast<std::int8_t>(data[i]);
    }
    return Value(Ref(a));
}

std::string name_of(const Value& v) {
    return v.is_ref() && v.as_ref() ? v.as_ref()->java_class_name() : "java/lang/Object";
}

bool is_string(const Value& v) {
    return v.is_ref() && dynamic_cast<StringObj*>(v.as_ref().get()) != nullptr;
}

bool is_array(const Value& v) {
    return v.is_ref() && dynamic_cast<ArrayObj*>(v.as_ref().get()) != nullptr;
}

void check_bounds(int idx, int len) {
    if (idx < 0 || idx >= len) {
        throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "index " + std::to_string(idx));
    }
}

// ---------- java.lang.Math / primitive wrappers ----------

bool math_call(const std::string& name, const std::vector<Value>& a, Value& result) {
    if (name == "abs" && a.size() == 1) {
        if (a[0].is_long()) { auto x = as_long(a[0]); result = Value(x < 0 ? -x : x); return true; }
        if (a[0].is_float()) { result = Value(std::fabs(as_float(a[0]))); return true; }
        if (a[0].is_double()) { result = Value(std::fabs(as_double(a[0]))); return true; }
        auto x = as_int(a[0]); result = Value(x < 0 ? -x : x); return true;
    }
    if (name == "min" && a.size() == 2) {
        if (a[0].is_long()) { result = Value(std::min(as_long(a[0]), as_long(a[1]))); return true; }
        if (a[0].is_float()) { result = Value(std::fmin(as_float(a[0]), as_float(a[1]))); return true; }
        if (a[0].is_double()) { result = Value(std::fmin(as_double(a[0]), as_double(a[1]))); return true; }
        result = Value(std::min(as_int(a[0]), as_int(a[1]))); return true;
    }
    if (name == "max" && a.size() == 2) {
        if (a[0].is_long()) { result = Value(std::max(as_long(a[0]), as_long(a[1]))); return true; }
        if (a[0].is_float()) { result = Value(std::fmax(as_float(a[0]), as_float(a[1]))); return true; }
        if (a[0].is_double()) { result = Value(std::fmax(as_double(a[0]), as_double(a[1]))); return true; }
        result = Value(std::max(as_int(a[0]), as_int(a[1]))); return true;
    }
    if (name == "sqrt" && a.size() == 1) { result = Value(std::sqrt(as_double(a[0]))); return true; }
    if (name == "sin" && a.size() == 1) { result = Value(std::sin(as_double(a[0]))); return true; }
    if (name == "cos" && a.size() == 1) { result = Value(std::cos(as_double(a[0]))); return true; }
    if (name == "tan" && a.size() == 1) { result = Value(std::tan(as_double(a[0]))); return true; }
    if (name == "asin" && a.size() == 1) { result = Value(std::asin(as_double(a[0]))); return true; }
    if (name == "acos" && a.size() == 1) { result = Value(std::acos(as_double(a[0]))); return true; }
    if (name == "atan" && a.size() == 1) { result = Value(std::atan(as_double(a[0]))); return true; }
    if (name == "atan2" && a.size() == 2) { result = Value(std::atan2(as_double(a[0]), as_double(a[1]))); return true; }
    if (name == "exp" && a.size() == 1) { result = Value(std::exp(as_double(a[0]))); return true; }
    if (name == "log" && a.size() == 1) { result = Value(std::log(as_double(a[0]))); return true; }
    if (name == "pow" && a.size() == 2) { result = Value(std::pow(as_double(a[0]), as_double(a[1]))); return true; }
    if (name == "ceil" && a.size() == 1) { result = Value(std::ceil(as_double(a[0]))); return true; }
    if (name == "floor" && a.size() == 1) { result = Value(std::floor(as_double(a[0]))); return true; }
    if (name == "round" && a.size() == 1) {
        if (a[0].is_float()) result = Value(static_cast<std::int32_t>(std::floor(static_cast<double>(as_float(a[0])) + 0.5)));
        else result = Value(static_cast<std::int64_t>(std::floor(as_double(a[0]) + 0.5)));
        return true;
    }
    if (name == "random") { result = Value(static_cast<double>(std::rand()) / (RAND_MAX + 1.0)); return true; }
    return false;
}

bool integer_call(const std::string& owner, const std::string& name, const std::vector<Value>& a,
                  Value& result) {
    if (owner == "java/lang/Short") {
        if (name == "parseShort") {
            const int radix = a.size() >= 2 ? as_int(a[1]) : 10;
            const std::int32_t v = java_format::parse_int(jstring_value(a.at(0)), radix);
            if (v < -32768 || v > 32767) throw JavaThrow("java/lang/NumberFormatException", "out of range");
            result = Value(static_cast<std::int32_t>(static_cast<std::int16_t>(v)));
            return true;
        }
        if (name == "valueOf" && !a.empty()) {
            if (is_string(a[0])) {
                const int radix = a.size() >= 2 ? as_int(a[1]) : 10;
                const std::int32_t v = java_format::parse_int(jstring_value(a[0]), radix);
                if (v < -32768 || v > 32767) throw JavaThrow("java/lang/NumberFormatException", "out of range");
                result = Value(std::make_shared<JBoxedObj>("short", static_cast<std::int16_t>(v)));
                return true;
            }
            result = Value(std::make_shared<JBoxedObj>("short", static_cast<std::int16_t>(as_int(a[0]))));
            return true;
        }
        if (name == "toString" && !a.empty()) {
            result = jstr(std::to_string(static_cast<std::int16_t>(as_int(a[0]))));
            return true;
        }
        if (name == "compare" && a.size() >= 2) {
            result = Value(static_cast<std::int32_t>(static_cast<std::int16_t>(as_int(a[0])) - static_cast<std::int16_t>(as_int(a[1]))));
            return true;
        }
    }
    if (owner == "java/lang/Byte") {
        if (name == "parseByte") {
            const int radix = a.size() >= 2 ? as_int(a[1]) : 10;
            const std::int32_t v = java_format::parse_int(jstring_value(a.at(0)), radix);
            if (v < -128 || v > 127) throw JavaThrow("java/lang/NumberFormatException", "out of range");
            result = Value(static_cast<std::int32_t>(static_cast<std::int8_t>(v)));
            return true;
        }
        if (name == "valueOf" && !a.empty()) {
            if (is_string(a[0])) {
                const int radix = a.size() >= 2 ? as_int(a[1]) : 10;
                const std::int32_t v = java_format::parse_int(jstring_value(a[0]), radix);
                if (v < -128 || v > 127) throw JavaThrow("java/lang/NumberFormatException", "out of range");
                result = Value(std::make_shared<JBoxedObj>("byte", static_cast<std::int8_t>(v)));
                return true;
            }
            result = Value(std::make_shared<JBoxedObj>("byte", static_cast<std::int8_t>(as_int(a[0]))));
            return true;
        }
        if (name == "toString" && !a.empty()) {
            result = jstr(std::to_string(static_cast<std::int8_t>(as_int(a[0]))));
            return true;
        }
        if (name == "compare" && a.size() >= 2) {
            result = Value(static_cast<std::int32_t>(static_cast<std::int8_t>(as_int(a[0])) - static_cast<std::int8_t>(as_int(a[1]))));
            return true;
        }
    }
    if (owner == "java/lang/Integer") {
        if (name == "parseInt") {
            if (a.size() == 1) { result = Value(java_format::parse_int(jstring_value(a[0]), 10)); return true; }
            if (a.size() == 2) { result = Value(java_format::parse_int(jstring_value(a[0]), as_int(a[1]))); return true; }
        }
        if (name == "valueOf") {
            if (!a.empty()) {
                if (is_string(a[0])) { result = Value(java_format::parse_int(jstring_value(a[0]), 10)); return true; }
                result = Value(as_int(a[0]));
                return true;
            }
        }
        if (name == "toString" && a.size() == 1) {
            result = jstr(std::to_string(as_int(a[0])));
            return true;
        }
        if (name == "toHexString" && a.size() == 1) {
            char buf[16];
            std::snprintf(buf, sizeof(buf), "%x", static_cast<std::uint32_t>(as_int(a[0])));
            result = jstr(buf);
            return true;
        }
        if (name == "toBinaryString" && a.size() == 1) {
            std::uint32_t v = static_cast<std::uint32_t>(as_int(a[0]));
            std::string s;
            for (int i = 31; i >= 0; --i) s.push_back((v >> i) & 1 ? '1' : '0');
            result = jstr(s);
            return true;
        }
    }
    if (owner == "java/lang/Long") {
        if (name == "parseLong") {
            if (a.size() == 1) { result = Value(java_format::parse_long(jstring_value(a[0]), 10)); return true; }
            if (a.size() == 2) { result = Value(java_format::parse_long(jstring_value(a[0]), as_int(a[1]))); return true; }
        }
        if (name == "valueOf" && !a.empty()) {
            result = Value(is_string(a[0]) ? java_format::parse_long(jstring_value(a[0]), 10) : as_long(a[0]));
            return true;
        }
        if (name == "toString" && a.size() == 1) { result = jstr(std::to_string(as_long(a[0]))); return true; }
    }
    if (owner == "java/lang/Double" || owner == "java/lang/Float") {
        double d = 0;
        if (name == "parseDouble" || name == "parseFloat") {
            std::string s = to_ascii(jstring_value(a.at(0)));
            char* end = nullptr;
            d = std::strtod(s.c_str(), &end);
            if (end == s.c_str()) throw JavaThrow("java/lang/NumberFormatException", s);
            result = Value(owner == "java/lang/Float" ? static_cast<float>(d) : d);
            return true;
        }
        if (name == "valueOf" && !a.empty()) {
            if (is_string(a[0])) {
                std::string s = to_ascii(jstring_value(a[0]));
                char* end = nullptr;
                d = std::strtod(s.c_str(), &end);
                if (end == s.c_str()) throw JavaThrow("java/lang/NumberFormatException", s);
            } else {
                d = as_double(a[0]);
            }
            result = Value(owner == "java/lang/Float" ? static_cast<float>(d) : d);
            return true;
        }
        if (name == "toString" && !a.empty()) {
            result = jstr(owner == "java/lang/Float" ? java_format::to_string_float(as_float(a[0]))
                                                     : java_format::to_string(as_double(a[0])));
            return true;
        }
        if (name == "isNaN" && !a.empty()) {
            result = Value(bool_v(owner == "java/lang/Float" ? std::isnan(as_float(a[0]))
                                                            : std::isnan(as_double(a[0]))));
            return true;
        }
        if (name == "isInfinite" && !a.empty()) {
            result = Value(bool_v(owner == "java/lang/Float" ? std::isinf(as_float(a[0]))
                                                             : std::isinf(as_double(a[0]))));
            return true;
        }
    }
    if (owner == "java/lang/Boolean") {
        if (name == "valueOf" && !a.empty()) {
            bool b = is_string(a[0]) ? to_ascii(jstring_value(a[0])) == "true"
                                     : (a[0].is_int() ? truthy(a[0]) : false);
            result = Value(std::make_shared<JBoxedObj>("Boolean", bool_v(b)));
            return true;
        }
        if (name == "parseBoolean" && !a.empty()) {
            result = Value(bool_v(to_ascii(jstring_value(a[0])) == "true"));
            return true;
        }
        if (name == "toString" && !a.empty()) {
            result = jstr(truthy(a[0]) ? "true" : "false");
            return true;
        }
    }
    if (owner == "java/lang/Character") {
        if (name == "valueOf" && !a.empty()) {
            result = Value(std::make_shared<JBoxedObj>("Character", as_int(a[0])));
            return true;
        }
        if (name == "isDigit" && !a.empty()) {
            result = Value(bool_v(as_int(a[0]) >= '0' && as_int(a[0]) <= '9'));
            return true;
        }
        if (name == "isLetter" && !a.empty()) {
            int c = as_int(a[0]);
            result = Value(bool_v((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')));
            return true;
        }
        if (name == "isWhitespace" && !a.empty()) {
            int c = as_int(a[0]);
            result = Value(bool_v(c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f'));
            return true;
        }
        if (name == "toUpperCase" && !a.empty()) {
            int c = as_int(a[0]);
            result = Value(c >= 'a' && c <= 'z' ? c - 32 : c);
            return true;
        }
        if (name == "toLowerCase" && !a.empty()) {
            int c = as_int(a[0]);
            result = Value(c >= 'A' && c <= 'Z' ? c + 32 : c);
            return true;
        }
        if (name == "toString" && !a.empty()) {
            result = jstr(std::u16string(1, static_cast<char16_t>(as_int(a[0]))));
            return true;
        }
    }
    return false;
}

std::u16string jstring_to_string(const std::u16string& s, const std::string& name,
                                 const std::vector<Value>& a, bool& handled) {
    handled = true;
    const int n = static_cast<int>(s.size());
    if (name == "length") return from_ascii(std::to_string(n));
    if (name == "isEmpty") return from_ascii(n == 0 ? "true" : "false");
    if (name == "charAt") {
        int i = as_int(a.at(0));
        check_bounds(i, n);
        return std::u16string(1, s[static_cast<std::size_t>(i)]);
    }
    if (name == "substring") {
        int start = as_int(a.at(0));
        int end = a.size() > 1 ? as_int(a.at(1)) : n;
        if (start < 0 || end < start || end > n) {
            throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "substring");
        }
        return s.substr(static_cast<std::size_t>(start), static_cast<std::size_t>(end - start));
    }
    if (name == "concat") return s + jstring_value(a.at(0));
    if (name == "toLowerCase") return java_format::fold_case(s);
    if (name == "toUpperCase") {
        std::u16string out = s;
        for (char16_t& c : out) if (c >= u'a' && c <= u'z') c = static_cast<char16_t>(c - 32);
        return out;
    }
    if (name == "trim") {
        std::size_t i = 0, j = s.size();
        while (i < j && s[i] <= u' ') ++i;
        while (j > i && s[j - 1] <= u' ') --j;
        return s.substr(i, j - i);
    }
    if (name == "replace") {
        if (a.size() >= 2 && is_string(a[0]) && is_string(a[1])) {
            std::u16string from = jstring_value(a[0]), to = jstring_value(a[1]);
            if (from.empty()) return s;
            std::u16string out;
            for (std::size_t i = 0; i < s.size();) {
                if (s.compare(i, from.size(), from) == 0) { out += to; i += from.size(); }
                else out.push_back(s[i++]);
            }
            return out;
        }
        if (a.size() >= 2 && a[0].is_int() && a[1].is_int()) {
            std::u16string out = s;
            char16_t from = static_cast<char16_t>(as_int(a[0])), to = static_cast<char16_t>(as_int(a[1]));
            for (char16_t& c : out) if (c == from) c = to;
            return out;
        }
    }
    if (name == "indexOf" || name == "lastIndexOf") {
        std::u16string needle;
        if (is_string(a.at(0))) needle = jstring_value(a[0]);
        else needle = std::u16string(1, static_cast<char16_t>(as_int(a[0])));
        std::size_t from = name == "indexOf" ? (a.size() > 1 ? static_cast<std::size_t>(std::max(0, as_int(a[1]))) : 0)
                                             : (a.size() > 1 ? static_cast<std::size_t>(std::min(n - 1, as_int(a[1]))) : s.size());
        std::size_t pos = name == "indexOf" ? s.find(needle, std::min(from, s.size()))
                                            : (from < s.size() ? s.rfind(needle, from) : s.rfind(needle));
        return from_ascii(std::to_string(pos == std::u16string::npos ? -1 : static_cast<int>(pos)));
    }
    if (name == "startsWith" || name == "endsWith") {
        std::u16string p = jstring_value(a.at(0));
        bool ok = name == "startsWith" ? (s.size() >= p.size() && s.compare(0, p.size(), p) == 0)
                                       : (s.size() >= p.size() && s.compare(s.size() - p.size(), p.size(), p) == 0);
        return from_ascii(ok ? "true" : "false");
    }
    if (name == "toString" || name == "intern") return s;
    if (name == "valueOf") {
        if (a.empty()) return u"null";
        return Libraries::str(a[0]);
    }
    handled = false;
    return {};
}

bool string_method(const std::u16string& s, const std::string& name, const std::string& desc,
                   const std::vector<Value>& a, Value& result) {
    bool handled = false;
    const std::string sig = name + desc;
    if (sig == "equals(Ljava/lang/Object;)Z") {
        result = Value(bool_v(is_string(a.at(0)) && jstring_value(a[0]) == s));
        return true;
    }
    if (sig == "equalsIgnoreCase(Ljava/lang/String;)Z") {
        result = Value(bool_v(java_format::fold_case(jstring_value(a.at(0))) == java_format::fold_case(s)));
        return true;
    }
    if (sig == "compareTo(Ljava/lang/String;)I") {
        result = Value(java_format::compare_to(s, jstring_value(a.at(0))));
        return true;
    }
    if (sig == "compareToIgnoreCase(Ljava/lang/String;)I") {
        result = Value(java_format::compare_to(java_format::fold_case(s), java_format::fold_case(jstring_value(a.at(0)))));
        return true;
    }
    if (sig == "hashCode()I") { result = Value(java_format::string_hash(s)); return true; }
    if (sig == "charAt(I)C") {
        int i = as_int(a.at(0));
        check_bounds(i, static_cast<int>(s.size()));
        result = Value(static_cast<std::int32_t>(s[static_cast<std::size_t>(i)]));
        return true;
    }
    if (sig == "length()I") { result = Value(static_cast<std::int32_t>(s.size())); return true; }
    if (sig == "toCharArray()[C") { result = Value(char_array(s)); return true; }
    if (sig == "getBytes()[B" || sig == "getBytes(Ljava/lang/String;)[B") {
        auto bytes = java_format::to_utf8(s);
        auto arr = std::make_shared<ByteArray>(bytes.size());
        for (std::size_t i = 0; i < bytes.size(); ++i) {
            arr->data[i] = static_cast<std::int8_t>(bytes[i]);
        }
        result = Value(Ref(arr));
        return true;
    }
    std::u16string text = jstring_to_string(s, name, a, handled);
    if (handled) {
        // The fallback yields text. Methods that return int or boolean get that type back here.
        const char ret = desc.empty() ? 'L' : desc.back();
        if (ret == 'Z') {
            result = Value(bool_v(text == u"true"));
        } else if (ret == 'I') {
            std::string ascii(text.begin(), text.end());
            result = Value(static_cast<std::int32_t>(std::stoi(ascii)));
        } else {
            result = jstr(text);
        }
        return true;
    }
    return false;
}

bool StringBuilder_call(const std::shared_ptr<JStringBuilderObj>& sb, const std::string& name,
                        const std::string& desc, const std::vector<Value>& a, Value& result) {
    std::u16string& s = sb->value;
    if (name == "append") {
        std::u16string add;
        if (a.empty()) add = u"null";
        else if (is_string(a[0])) add = jstring_value(a[0]);
        else if (a[0].is_ref() && dynamic_cast<CharArray*>(a[0].as_ref().get())) {
            std::u16string cs;
            char_array_to_u16(a[0], cs, a.size() >= 3 ? as_int(a[1]) : 0,
                              a.size() >= 3 ? as_int(a[2])
                                            : static_cast<int>(static_cast<CharArray*>(a[0].as_ref().get())->data.size()));
            add = cs;
        } else if (a[0].is_double()) add = from_ascii(java_format::to_string(as_double(a[0])));
        else if (a[0].is_float()) add = from_ascii(java_format::to_string_float(as_float(a[0])));
        else if (a[0].is_long()) add = from_ascii(std::to_string(as_long(a[0])));
        else if (a[0].is_int()) {
            if (desc.find("(C)") == 0) add = std::u16string(1, static_cast<char16_t>(as_int(a[0])));
            else if (desc.find("(Z)") == 0) add = truthy(a[0]) ? u"true" : u"false";
            else add = from_ascii(std::to_string(as_int(a[0])));
        } else {
            add = Libraries::str(a[0]);
        }
        s += add;
        result = Value(sb);
        return true;
    }
    if (name == "insert") {
        int off = as_int(a.at(0));
        if (off < 0 || off > static_cast<int>(s.size())) {
            throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "insert offset");
        }
        std::u16string add;
        if (a.size() > 1) {
            if (is_string(a[1])) add = jstring_value(a[1]);
            else if (a[1].is_double()) add = from_ascii(java_format::to_string(as_double(a[1])));
            else if (a[1].is_float()) add = from_ascii(java_format::to_string_float(as_float(a[1])));
            else if (a[1].is_long()) add = from_ascii(std::to_string(as_long(a[1])));
            else if (desc.find("(IC)") == 0) add = std::u16string(1, static_cast<char16_t>(as_int(a[1])));
            else if (desc.find("(IZ)") == 0) add = truthy(a[1]) ? u"true" : u"false";
            else add = Libraries::str(a[1]);
        }
        s.insert(static_cast<std::size_t>(off), add);
        result = Value(sb);
        return true;
    }
    if (name == "delete") {
        int start = as_int(a.at(0)), end = std::min(as_int(a.at(1)), static_cast<int>(s.size()));
        if (start < 0 || start > end) throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "delete");
        s.erase(static_cast<std::size_t>(start), static_cast<std::size_t>(end - start));
        result = Value(sb); return true;
    }
    if (name == "deleteCharAt") {
        int i = as_int(a.at(0));
        check_bounds(i, static_cast<int>(s.size()));
        s.erase(static_cast<std::size_t>(i), 1);
        result = Value(sb); return true;
    }
    if (name == "replace") {
        int start = as_int(a.at(0)), end = std::min(as_int(a.at(1)), static_cast<int>(s.size()));
        if (start < 0 || start > end) throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "replace");
        s.replace(static_cast<std::size_t>(start), static_cast<std::size_t>(end - start), jstring_value(a.at(2)));
        result = Value(sb); return true;
    }
    if (name == "reverse") {
        std::reverse(s.begin(), s.end());
        result = Value(sb); return true;
    }
    if (name == "toString") { result = jstr(s); return true; }
    if (name == "length") { result = Value(static_cast<std::int32_t>(s.size())); return true; }
    if (name == "capacity") { result = Value(static_cast<std::int32_t>(std::max<std::size_t>(16, s.size()))); return true; }
    if (name == "ensureCapacity") { return true; }
    if (name == "setLength") {
        int len = as_int(a.at(0));
        if (len < 0) throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "setLength");
        s.resize(static_cast<std::size_t>(len), u'\0');
        return true;
    }
    if (name == "charAt") {
        int i = as_int(a.at(0));
        check_bounds(i, static_cast<int>(s.size()));
        result = Value(static_cast<std::int32_t>(s[static_cast<std::size_t>(i)]));
        return true;
    }
    if (name == "setCharAt") {
        int i = as_int(a.at(0));
        check_bounds(i, static_cast<int>(s.size()));
        s[static_cast<std::size_t>(i)] = static_cast<char16_t>(as_int(a.at(1)));
        return true;
    }
    if (name == "substring" || name == "subSequence") {
        int start = as_int(a.at(0));
        int end = a.size() > 1 ? as_int(a.at(1)) : static_cast<int>(s.size());
        if (start < 0 || end < start || end > static_cast<int>(s.size())) {
            throw JavaThrow("java/lang/StringIndexOutOfBoundsException", "substring");
        }
        result = jstr(s.substr(static_cast<std::size_t>(start), static_cast<std::size_t>(end - start)));
        return true;
    }
    if (name == "indexOf") {
        int from = a.size() > 1 ? as_int(a[1]) : 0;
        auto pos = s.find(jstring_value(a.at(0)), static_cast<std::size_t>(std::max(0, from)));
        result = Value(static_cast<std::int32_t>(pos == std::u16string::npos ? -1 : static_cast<int>(pos)));
        return true;
    }
    if (name == "lastIndexOf") {
        std::u16string needle = jstring_value(a.at(0));
        int from = a.size() > 1 ? std::min(as_int(a[1]), static_cast<int>(s.size()) - 1)
                                : static_cast<int>(s.size()) - 1;
        auto pos = from < 0 ? std::u16string::npos : s.rfind(needle, static_cast<std::size_t>(from));
        result = Value(static_cast<std::int32_t>(pos == std::u16string::npos ? -1 : static_cast<int>(pos)));
        return true;
    }
    if (name == "getChars" && a.size() >= 4) {
        int src_begin = as_int(a[0]), src_end = as_int(a[1]);
        int dst_begin = as_int(a[3]);
        auto* dst = dynamic_cast<CharArray*>(a[2].as_ref().get());
        if (!dst) return false;
        for (int i = src_begin; i < src_end; ++i) {
            int di = dst_begin + (i - src_begin);
            if (di >= 0 && static_cast<std::size_t>(di) < dst->data.size()) {
                dst->data[static_cast<std::size_t>(di)] = static_cast<std::uint16_t>(s[static_cast<std::size_t>(i)]);
            }
        }
        return true;
    }
    return false;
}

// One UTF-16 code unit from a UTF-8 byte stream, as InputStreamReader.read() decodes it; -1 at end.
std::int32_t reader_read_unit(JStreamObj& st) {
    if (st.pending_low >= 0) {
        const std::int32_t c = st.pending_low;
        st.pending_low = -1;
        return c;
    }
    if (st.pos >= st.data.size()) return -1;
    const std::uint32_t b0 = st.data[st.pos++];
    if (b0 < 0x80) return static_cast<std::int32_t>(b0);
    int need = 0;
    std::int32_t cp = 0;
    if ((b0 & 0xE0) == 0xC0) { need = 1; cp = static_cast<std::int32_t>(b0 & 0x1F); }
    else if ((b0 & 0xF0) == 0xE0) { need = 2; cp = static_cast<std::int32_t>(b0 & 0x0F); }
    else if ((b0 & 0xF8) == 0xF0) { need = 3; cp = static_cast<std::int32_t>(b0 & 0x07); }
    else return 0xFFFD;
    for (int i = 0; i < need; ++i) {
        if (st.pos >= st.data.size()) return 0xFFFD;
        const std::int32_t b = st.data[st.pos++];
        cp = (cp << 6) | (b & 0x3F);
    }
    if (cp >= 0x10000) {
        // Supplementary character: a surrogate pair, the low half returned by the next read.
        const std::int32_t v = cp - 0x10000;
        st.pending_low = 0xDC00 | (v & 0x3FF);
        return 0xD800 | (v >> 10);
    }
    return cp;
}

bool stream_call(const std::shared_ptr<JStreamObj>& st, const std::string& name,
                 const std::vector<Value>& a, Value& result) {
    if (name == "readBoolean") {
        if (st->is_output) return false;
        if (st->pos + 1 > st->data.size()) throw JavaThrow("java/io/EOFException", "DataInputStream.readBoolean");
        result = Value(static_cast<std::int32_t>(st->data[st->pos++] != 0 ? 1 : 0));
        return true;
    }
    if (name == "readByte") {
        if (st->is_output) return false;
        if (st->pos + 1 > st->data.size()) throw JavaThrow("java/io/EOFException", "DataInputStream.readByte");
        result = Value(static_cast<std::int32_t>(static_cast<std::int8_t>(st->data[st->pos++])));
        return true;
    }
    if (name == "readUnsignedByte") {
        if (st->is_output) return false;
        if (st->pos + 1 > st->data.size()) throw JavaThrow("java/io/EOFException", "DataInputStream.readUnsignedByte");
        result = Value(static_cast<std::int32_t>(st->data[st->pos++]));
        return true;
    }
    if (name == "readShort") {
        if (st->is_output) return false;
        if (st->pos + 2 > st->data.size()) throw JavaThrow("java/io/EOFException", "DataInputStream.readShort");
        std::int16_t v = static_cast<std::int16_t>(
            (static_cast<std::uint16_t>(st->data[st->pos]) << 8) |
            static_cast<std::uint16_t>(st->data[st->pos + 1]));
        st->pos += 2;
        result = Value(static_cast<std::int32_t>(v));
        return true;
    }
    if (name == "readUnsignedShort") {
        if (st->is_output) return false;
        if (st->pos + 2 > st->data.size()) throw JavaThrow("java/io/EOFException", "DataInputStream.readUnsignedShort");
        std::uint16_t v = static_cast<std::uint16_t>(
            (static_cast<std::uint16_t>(st->data[st->pos]) << 8) |
            static_cast<std::uint16_t>(st->data[st->pos + 1]));
        st->pos += 2;
        result = Value(static_cast<std::int32_t>(v));
        return true;
    }
    if (name == "readInt") {
        if (st->is_output) return false;
        if (st->pos + 4 > st->data.size()) throw JavaThrow("java/io/EOFException", "DataInputStream.readInt");
        std::uint32_t v = (static_cast<std::uint32_t>(st->data[st->pos]) << 24) |
                          (static_cast<std::uint32_t>(st->data[st->pos + 1]) << 16) |
                          (static_cast<std::uint32_t>(st->data[st->pos + 2]) << 8) |
                          static_cast<std::uint32_t>(st->data[st->pos + 3]);
        st->pos += 4;
        result = Value(static_cast<std::int32_t>(v));
        return true;
    }
    if (name == "readFully") {
        if (st->is_output) return false;
        if (a.empty() || !a[0].is_ref() || !a[0].as_ref()) {
            throw JavaThrow("java/lang/NullPointerException", "DataInputStream.readFully");
        }
        if (auto* ba = dynamic_cast<ByteArray*>(a[0].as_ref().get())) {
            int off = a.size() > 1 ? as_int(a[1]) : 0;
            int len = a.size() > 2 ? as_int(a[2]) : static_cast<int>(ba->data.size()) - off;
            if (off < 0 || len < 0 || off > static_cast<int>(ba->data.size()) - len) {
                throw JavaThrow("java/lang/IndexOutOfBoundsException", "DataInputStream.readFully");
            }
            if (st->pos + static_cast<std::size_t>(len) > st->data.size()) {
                throw JavaThrow("java/io/EOFException", "DataInputStream.readFully");
            }
            for (int i = 0; i < len; ++i) {
                ba->data[static_cast<std::size_t>(off + i)] =
                    static_cast<std::int8_t>(st->data[st->pos + static_cast<std::size_t>(i)]);
            }
            st->pos += static_cast<std::size_t>(len);
            result = Value();
            return true;
        }
        auto* dst = dynamic_cast<ArrayObj*>(a[0].as_ref().get());
        if (!dst) return false;
        int off = a.size() > 1 ? as_int(a[1]) : 0;
        int len = a.size() > 2 ? as_int(a[2]) : static_cast<int>(dst->length() - static_cast<std::size_t>(off));
        if (off < 0 || len < 0 || off > static_cast<int>(dst->length()) - len) {
            throw JavaThrow("java/lang/IndexOutOfBoundsException", "DataInputStream.readFully");
        }
        if (st->pos + static_cast<std::size_t>(len) > st->data.size()) {
            throw JavaThrow("java/io/EOFException", "DataInputStream.readFully");
        }
        for (int i = 0; i < len; ++i) {
            dst->elements[static_cast<std::size_t>(off + i)] =
                Value(static_cast<std::int32_t>(static_cast<std::int8_t>(st->data[st->pos + static_cast<std::size_t>(i)])));
        }
        st->pos += static_cast<std::size_t>(len);
        result = Value();
        return true;
    }
    if (name == "readUTF") {
        if (st->is_output) return false;
        if (st->pos + 2 > st->data.size()) {
            throw JavaThrow("java/io/EOFException", "DataInputStream.readUTF");
        }
        std::size_t utflen = (static_cast<std::size_t>(st->data[st->pos]) << 8) |
                             static_cast<std::size_t>(st->data[st->pos + 1]);
        st->pos += 2;
        if (st->pos + utflen > st->data.size()) {
            throw JavaThrow("java/io/EOFException", "DataInputStream.readUTF");
        }
        std::u16string s;
        std::size_t end = st->pos + utflen;
        while (st->pos < end) {
            std::uint8_t c = st->data[st->pos];
            if (c < 0x80) {
                s.push_back(static_cast<char16_t>(c));
                st->pos += 1;
            } else if ((c & 0xE0) == 0xC0) {
                if (st->pos + 1 >= end) throw JavaThrow("java/io/UTFDataFormatException", "readUTF");
                std::uint8_t c2 = st->data[st->pos + 1];
                if ((c2 & 0xC0) != 0x80) throw JavaThrow("java/io/UTFDataFormatException", "readUTF");
                s.push_back(static_cast<char16_t>(((c & 0x1F) << 6) | (c2 & 0x3F)));
                st->pos += 2;
            } else if ((c & 0xF0) == 0xE0) {
                if (st->pos + 2 >= end) throw JavaThrow("java/io/UTFDataFormatException", "readUTF");
                std::uint8_t c2 = st->data[st->pos + 1];
                std::uint8_t c3 = st->data[st->pos + 2];
                if ((c2 & 0xC0) != 0x80 || (c3 & 0xC0) != 0x80) {
                    throw JavaThrow("java/io/UTFDataFormatException", "readUTF");
                }
                s.push_back(static_cast<char16_t>(((c & 0x0F) << 12) | ((c2 & 0x3F) << 6) | (c3 & 0x3F)));
                st->pos += 3;
            } else {
                throw JavaThrow("java/io/UTFDataFormatException", "readUTF");
            }
        }
        result = jstr(java_format::to_utf8(s));
        return true;
    }
    if (name == "read") {
        if (st->is_output) return false;
        if (st->pos >= st->data.size()) { result = Value(static_cast<std::int32_t>(-1)); return true; }
        if (a.empty()) {
            result = Value(static_cast<std::int32_t>(st->data[st->pos++]));
            return true;
        }
        if (!a[0].is_ref() || !a[0].as_ref()) throw JavaThrow("java/lang/NullPointerException", "InputStream.read");
        if (auto* ba = dynamic_cast<ByteArray*>(a[0].as_ref().get())) {
            int off = a.size() > 1 ? as_int(a[1]) : 0;
            int len = a.size() > 2 ? as_int(a[2]) : static_cast<int>(ba->data.size()) - off;
            if (off < 0 || len < 0 || off > static_cast<int>(ba->data.size()) - len) {
                throw JavaThrow("java/lang/IndexOutOfBoundsException", "InputStream.read");
            }
            if (len == 0) { result = Value(static_cast<std::int32_t>(0)); return true; }
            int n = static_cast<int>(std::min<std::size_t>(static_cast<std::size_t>(len), st->data.size() - st->pos));
            for (int i = 0; i < n; ++i) {
                ba->data[static_cast<std::size_t>(off + i)] = static_cast<std::int8_t>(st->data[st->pos + static_cast<std::size_t>(i)]);
            }
            st->pos += static_cast<std::size_t>(n);
            result = Value(static_cast<std::int32_t>(n));
            return true;
        }
        auto* dst = dynamic_cast<ArrayObj*>(a[0].as_ref().get());
        if (!dst) return false;
        int off = a.size() > 1 ? as_int(a[1]) : 0;
        int len = a.size() > 2 ? as_int(a[2]) : static_cast<int>(dst->length() - static_cast<std::size_t>(off));
        if (len <= 0) { result = Value(static_cast<std::int32_t>(0)); return true; }
        int n = static_cast<int>(std::min<std::size_t>(static_cast<std::size_t>(len), st->data.size() - st->pos));
        for (int i = 0; i < n; ++i) {
            int di = off + i;
            if (di >= 0 && static_cast<std::size_t>(di) < dst->length()) {
                dst->elements[static_cast<std::size_t>(di)] =
                    Value(static_cast<std::int32_t>(st->data[st->pos + static_cast<std::size_t>(i)]));
            }
        }
        st->pos += static_cast<std::size_t>(n);
        result = Value(static_cast<std::int32_t>(n));
        return true;
    }
    const bool is_bais = st->java_class == "java/io/ByteArrayInputStream";
    const bool is_baos = st->java_class == "java/io/ByteArrayOutputStream";
    const bool is_dos = st->java_class == "java/io/DataOutputStream";
    if (name == "write") {
        if (a.empty()) return false;
        if (a[0].is_int()) {
            if (st->is_output) {
                st->data.push_back(static_cast<std::uint8_t>(as_int(a[0])));
                if (is_dos) ++st->written;
            }
            return true;
        }
        if (!a[0].is_ref() || !a[0].as_ref()) throw JavaThrow("java/lang/NullPointerException", "OutputStream.write");
        if (auto* ba = dynamic_cast<ByteArray*>(a[0].as_ref().get())) {
            int off = a.size() > 1 ? as_int(a[1]) : 0;
            int len = a.size() > 2 ? as_int(a[2]) : static_cast<int>(ba->data.size()) - off;
            if (st->is_output) {
                for (int i = 0; i < len; ++i) {
                    int si = off + i;
                    if (si >= 0 && static_cast<std::size_t>(si) < ba->data.size()) {
                        st->data.push_back(static_cast<std::uint8_t>(ba->data[static_cast<std::size_t>(si)]));
                    }
                }
                if (is_dos) st->written += static_cast<std::size_t>(len);
            }
            return true;
        }
        auto* src = dynamic_cast<ArrayObj*>(a[0].as_ref().get());
        if (!src) return false;
        int off = a.size() > 1 ? as_int(a[1]) : 0;
        int len = a.size() > 2 ? as_int(a[2]) : static_cast<int>(src->length() - static_cast<std::size_t>(off));
        if (st->is_output) {
            for (int i = 0; i < len; ++i) {
                int si = off + i;
                if (si >= 0 && static_cast<std::size_t>(si) < src->length()) {
                    st->data.push_back(static_cast<std::uint8_t>(as_int(src->elements[static_cast<std::size_t>(si)])));
                }
            }
            if (is_dos) st->written += static_cast<std::size_t>(len);
        }
        return true;
    }
    if (name == "available") {
        result = Value(static_cast<std::int32_t>(st->data.size() - std::min(st->pos, st->data.size())));
        return true;
    }
    if (name == "skip") {
        std::int64_t n = as_long(a.at(0));
        std::int64_t skipped = std::min<std::int64_t>(std::max<std::int64_t>(0, n),
                                                      static_cast<std::int64_t>(st->data.size() - st->pos));
        st->pos += static_cast<std::size_t>(skipped);
        result = Value(skipped);
        return true;
    }
    if (name == "close") { st->closed = true; return true; }
    if (name == "flush") { return true; }
    if (name == "mark") { st->mark_pos = st->pos; return true; }
    if (name == "reset") {
        if (is_baos) { st->data.clear(); st->pos = 0; return true; }
        if (is_bais) { st->pos = st->mark_pos; return true; }
        throw JavaThrow("java/io/IOException", "mark/reset not supported");
    }
    if (name == "markSupported") { result = Value(bool_v(is_bais)); return true; }
    if (name == "toByteArray") { result = bytes_to_byte_array(st->data); return true; }
    if (name == "size") {
        result = Value(static_cast<std::int32_t>(is_dos ? st->written : st->data.size()));
        return true;
    }
    if (is_baos && name == "toString" && a.empty()) {
        result = make_jstring(java_format::from_utf8(
            std::string(reinterpret_cast<const char*>(st->data.data()), st->data.size())));
        return true;
    }
    if (name == "readByte") {
        if (st->pos >= st->data.size()) throw JavaThrow("java/io/EOFException", "readByte");
        result = Value(static_cast<std::int32_t>(static_cast<std::int8_t>(st->data[st->pos++])));
        return true;
    }
    // DataInputStream.skipBytes / readFloat / readDouble and DataOutputStream writes
    // (Runtime/src/java/io/DataInputStream.java, DataOutputStream.java).
    if (name == "skipBytes") {
        if (st->is_output) return false;
        const std::int32_t n = as_int(a.at(0));
        const std::size_t remaining = st->data.size() - std::min(st->pos, st->data.size());
        const std::size_t skipped = n > 0 ? std::min<std::size_t>(static_cast<std::size_t>(n), remaining) : 0;
        st->pos += skipped;
        result = Value(static_cast<std::int32_t>(skipped));
        return true;
    }
    if (name == "readFloat" || name == "readDouble") {
        if (st->is_output) return false;
        const int width = name == "readFloat" ? 4 : 8;
        std::uint64_t bits = 0;
        for (int i = 0; i < width; ++i) {
            if (st->pos >= st->data.size()) throw JavaThrow("java/io/EOFException", name);
            bits = (bits << 8) | st->data[st->pos++];
        }
        if (width == 4) result = Value(std::bit_cast<float>(static_cast<std::uint32_t>(bits)));
        else result = Value(std::bit_cast<double>(bits));
        return true;
    }
    if (name == "writeChar" || name == "writeFloat" || name == "writeDouble" || name == "writeUTF") {
        if (!st->is_output) return false;
        auto put_be = [&](std::uint64_t v, int n) {
            for (int i = n - 1; i >= 0; --i) st->data.push_back(static_cast<std::uint8_t>((v >> (i * 8)) & 0xFF));
        };
        if (name == "writeChar") {
            put_be(static_cast<std::uint16_t>(as_int(a.at(0))), 2);
            return true;
        }
        if (name == "writeFloat") {
            const float f = as_float(a.at(0));
            put_be(std::isnan(f) ? 0x7fc00000u : std::bit_cast<std::uint32_t>(f), 4);
            return true;
        }
        if (name == "writeDouble") {
            const double d = as_double(a.at(0));
            put_be(std::isnan(d) ? 0x7ff8000000000000ULL : std::bit_cast<std::uint64_t>(d), 8);
            return true;
        }
        // writeUTF: 2-byte length, then modified UTF-8 of each UTF-16 unit.
        if (a.empty() || !a[0].is_ref() || !a[0].as_ref()) {
            throw JavaThrow("java/lang/NullPointerException", "DataOutputStream.writeUTF");
        }
        const std::u16string s = jstring_value(a[0]);
        std::size_t utflen = 0;
        for (char16_t c : s) utflen += (c >= 0x0001 && c <= 0x007F) ? 1 : (c <= 0x07FF ? 2 : 3);
        if (utflen > 65535) throw JavaThrow("java/io/UTFDataFormatException", "encoded string too long");
        put_be(static_cast<std::uint16_t>(utflen), 2);
        for (char16_t c : s) {
            if (c >= 0x0001 && c <= 0x007F) {
                put_be(c, 1);
            } else if (c <= 0x07FF) {
                put_be(0xC0 | (c >> 6), 1);
                put_be(0x80 | (c & 0x3F), 1);
            } else {
                put_be(0xE0 | (c >> 12), 1);
                put_be(0x80 | ((c >> 6) & 0x3F), 1);
                put_be(0x80 | (c & 0x3F), 1);
            }
        }
        return true;
    }
    if (name == "readShort" || name == "readUnsignedShort" || name == "readChar" ||
        name == "readInt" || name == "readLong" || name == "readBoolean" || name == "readFully" ||
        name == "writeByte" || name == "writeShort" || name == "writeInt" || name == "writeLong" ||
        name == "writeBoolean" || name == "writeChars") {
        // DataInput/DataOutput on a byte buffer (big endian).
        auto rd = [&](int n) -> std::uint64_t {
            if (st->pos + static_cast<std::size_t>(n) > st->data.size()) {
                throw JavaThrow("java/io/EOFException", name);
            }
            std::uint64_t v = 0;
            for (int i = 0; i < n; ++i) v = (v << 8) | st->data[st->pos++];
            return v;
        };
        auto wr = [&](std::uint64_t v, int n) {
            for (int i = n - 1; i >= 0; --i) {
                st->data.push_back(static_cast<std::uint8_t>((v >> (i * 8)) & 0xFF));
            }
        };
        if (name == "readShort") { result = Value(static_cast<std::int32_t>(static_cast<std::int16_t>(rd(2)))); return true; }
        if (name == "readUnsignedShort" || name == "readChar") { result = Value(static_cast<std::int32_t>(rd(2))); return true; }
        if (name == "readInt") { result = Value(static_cast<std::int32_t>(rd(4))); return true; }
        if (name == "readLong") { result = Value(static_cast<std::int64_t>(rd(8))); return true; }
        if (name == "readBoolean") { result = Value(static_cast<std::int32_t>(rd(1) != 0)); return true; }
        if (name == "readFully") {
            auto* dst = dynamic_cast<ArrayObj*>(a[0].as_ref().get());
            if (!dst) return false;
            int off = a.size() > 1 ? as_int(a[1]) : 0;
            int len = a.size() > 2 ? as_int(a[2]) : static_cast<int>(dst->length() - static_cast<std::size_t>(off));
            for (int i = 0; i < len; ++i) {
                int di = off + i;
                if (di >= 0 && static_cast<std::size_t>(di) < dst->length()) {
                    dst->elements[static_cast<std::size_t>(di)] = Value(static_cast<std::int32_t>(static_cast<std::int8_t>(rd(1))));
                } else {
                    rd(1);
                }
            }
            return true;
        }
        if (name == "writeByte") { wr(static_cast<std::uint8_t>(as_int(a.at(0))), 1); return true; }
        if (name == "writeShort") { wr(static_cast<std::uint16_t>(as_int(a.at(0))), 2); return true; }
        if (name == "writeInt") { wr(static_cast<std::uint32_t>(as_int(a.at(0))), 4); return true; }
        if (name == "writeLong") { wr(static_cast<std::uint64_t>(as_long(a.at(0))), 8); return true; }
        if (name == "writeBoolean") { wr(truthy(a.at(0)) ? 1 : 0, 1); return true; }
        if (name == "writeChars") {
            for (char16_t c : jstring_value(a.at(0))) wr(c, 2);
            return true;
        }
    }
    return false;
}

bool connection_call(const std::shared_ptr<JConnectionObj>& c, const std::string& name,
                     const std::vector<Value>& a, Value& result) {
    if (name == "openInputStream" || name == "openDataInputStream") { result = Value(c->input); return true; }
    if (name == "openOutputStream" || name == "openDataOutputStream") { result = Value(c->output); return true; }
    if (name == "close") {
        if (c->on_flush) c->on_flush(c->url, c->output->data);
        c->input->closed = true;
        c->output->closed = true;
        return true;
    }
    if (name == "getHeaderField") { result = jstr(c->headers[to_ascii(jstring_value(a.at(0)))]); return true; }
    if (name == "getHeaderFieldInt") {
        auto it = c->headers.find(to_ascii(jstring_value(a.at(0))));
        result = Value(static_cast<std::int32_t>(it == c->headers.end() ? as_int(a.at(1)) : std::atoi(it->second.c_str())));
        return true;
    }
    if (name == "getResponseCode") { result = Value(c->response_code); return true; }
    if (name == "getLength") { result = Value(static_cast<std::int32_t>(c->input->data.size())); return true; }
    if (name == "getType") { result = jstr("application/octet-stream"); return true; }
    if (name == "getEncoding") { result = Value::null(); return true; }
    if (name == "getURL" || name == "getHost" || name == "getFile" || name == "getPath" ||
        name == "getProtocol" || name == "getQuery" || name == "getRef") { result = jstr(c->url); return true; }
    if (name == "getPort") { result = Value(static_cast<std::int32_t>(-1)); return true; }
    return false;
}

}  // namespace

namespace {
// java.util.Random: the JDK 48-bit LCG, so seeded sequences match the Runtime/src Random.java.
constexpr std::int64_t kRandomMultiplier = 0x5DEECE66DLL;
constexpr std::int64_t kRandomAddend = 0xBLL;
constexpr std::int64_t kRandomMask = (1LL << 48) - 1;

// Random.seedUniquifier: advances on every default-constructed Random.
std::int64_t next_seed_uniquifier() {
    static std::atomic<std::int64_t> uniquifier{8682522807148012LL};
    std::int64_t prev = uniquifier.load();
    std::int64_t next = 0;
    do {
        next = static_cast<std::int64_t>(static_cast<std::uint64_t>(prev) * 1181783497276652981ULL);
    } while (!uniquifier.compare_exchange_weak(prev, next));
    return next;
}

std::int64_t current_time_millis() {
    return std::chrono::duration_cast<std::chrono::milliseconds>(
               std::chrono::system_clock::now().time_since_epoch())
        .count();
}
}  // namespace

JRandomObj::JRandomObj() {
    // Random() is this(seedUniquifier() ^ currentTimeMillis()).
    seed_ = ((next_seed_uniquifier() ^ current_time_millis()) ^ kRandomMultiplier) & kRandomMask;
}
JRandomObj::JRandomObj(std::int64_t seed) {
    seed_ = (seed ^ kRandomMultiplier) & kRandomMask;
}
std::int32_t JRandomObj::next_locked(int bits) {
    seed_ = static_cast<std::int64_t>(
        (static_cast<std::uint64_t>(seed_) * static_cast<std::uint64_t>(kRandomMultiplier) +
         static_cast<std::uint64_t>(kRandomAddend)) &
        static_cast<std::uint64_t>(kRandomMask));
    return static_cast<std::int32_t>(static_cast<std::uint64_t>(seed_) >> (48 - bits));
}
std::int32_t JRandomObj::next(int bits) {
    std::lock_guard<std::mutex> lock(mutex_);
    return next_locked(bits);
}
std::int32_t JRandomObj::next_int() {
    std::lock_guard<std::mutex> lock(mutex_);
    return next_locked(32);
}
std::int32_t JRandomObj::next_int(std::int32_t bound) {
    if (bound <= 0) throw JavaThrow("java/lang/IllegalArgumentException", "n must be positive");
    std::lock_guard<std::mutex> lock(mutex_);
    const std::int32_t n = bound;
    if ((n & -n) == n) {
        return static_cast<std::int32_t>((static_cast<std::int64_t>(n) * next_locked(31)) >> 31);
    }
    std::int32_t bits = 0;
    std::int32_t val = 0;
    do {
        bits = next_locked(31);
        val = bits % n;
        // Java: bits - val + (n - 1) < 0 with 32-bit wraparound.
    } while (static_cast<std::int32_t>(static_cast<std::uint32_t>(bits) - static_cast<std::uint32_t>(val) +
                                       static_cast<std::uint32_t>(n - 1)) < 0);
    return val;
}
std::int64_t JRandomObj::next_long() {
    std::lock_guard<std::mutex> lock(mutex_);
    const std::int64_t hi = next_locked(32);
    const std::int64_t lo = next_locked(32);
    return static_cast<std::int64_t>((static_cast<std::uint64_t>(hi) << 32) + static_cast<std::uint64_t>(lo));
}
float JRandomObj::next_float() {
    std::lock_guard<std::mutex> lock(mutex_);
    return static_cast<float>(next_locked(24)) / static_cast<float>(1 << 24);
}
double JRandomObj::next_double() {
    std::lock_guard<std::mutex> lock(mutex_);
    const std::int64_t hi = next_locked(26);
    const std::int64_t lo = next_locked(27);
    return static_cast<double>((hi << 27) + lo) * 1.1102230246251565E-16;
}
bool JRandomObj::next_boolean() {
    std::lock_guard<std::mutex> lock(mutex_);
    return next_locked(1) != 0;
}
void JRandomObj::set_seed(std::int64_t seed) {
    std::lock_guard<std::mutex> lock(mutex_);
    seed_ = (seed ^ kRandomMultiplier) & kRandomMask;
}
void JRandomObj::next_bytes(std::vector<std::int8_t>& out) {
    std::lock_guard<std::mutex> lock(mutex_);
    const std::size_t len = out.size();
    for (std::size_t i = 0; i < len;) {
        std::int32_t rnd = next_locked(32);
        for (int n = static_cast<int>(std::min<std::size_t>(len - i, 4)); n-- > 0; rnd >>= 8) {
            out[i++] = static_cast<std::int8_t>(rnd);
        }
    }
}

JBoxedObj::JBoxedObj(std::string kind, std::int32_t value)
    : kind_(std::move(kind)), class_name_("java/lang/" + kind_), value_(value) {}

void JPrintStreamObj::print(const std::u16string& s) { Vm::log(to_ascii(s)); }
void JPrintStreamObj::println(const std::u16string& s) { Vm::log(to_ascii(s) + "\n"); }

JStreamObj::JStreamObj(bool is_output, std::vector<std::uint8_t> data)
    : data(std::move(data)), is_output(is_output) {}

namespace {
thread_local std::shared_ptr<JThreadObj> current_java_thread;
}  // namespace

JThreadObj::JThreadObj(Vm* vm) : vm_(vm) {}

std::shared_ptr<JThreadObj> JThreadObj::current() {
    if (!current_java_thread) {
        current_java_thread = std::make_shared<JThreadObj>(Vm::current);
        current_java_thread->name = "main";
    }
    return current_java_thread;
}

bool JThreadObj::clear_interrupted() {
    auto t = current();
    bool r = t->is_interrupted();
    t->interrupted_.store(false, std::memory_order_release);
    return r;
}

void JThreadObj::interrupt() {
    interrupted_.store(true, std::memory_order_release);
    std::lock_guard<std::mutex> lock(sleep_mutex_);
    sleep_cv_.notify_all();
}

bool JThreadObj::is_alive() const noexcept {
    return started_.load(std::memory_order_acquire) && !finished_.load(std::memory_order_acquire);
}

void JThreadObj::join(std::int64_t ms) {
    if (!started_.load(std::memory_order_acquire)) return;
    Vm::release_gil_while_blocked();
    try {
        std::unique_lock<std::mutex> lock(sleep_mutex_);
        if (ms <= 0) {
            sleep_cv_.wait(lock, [&] { return finished_.load(std::memory_order_acquire); });
        } else {
            sleep_cv_.wait_for(lock, std::chrono::milliseconds(ms),
                               [&] { return finished_.load(std::memory_order_acquire); });
        }
    } catch (...) {
        Vm::reacquire_gil_after_blocking();
        throw;
    }
    Vm::reacquire_gil_after_blocking();
}

void JThreadObj::start(const Value& target, const Value& self) {
    target_ = target;
    self_ = self;
    Value runnable = target.is_null() ? self : target;
    if (runnable.is_null()) return;
    Vm* vm = vm_;
    started_.store(true, std::memory_order_release);
    thread_ = std::thread([this, vm, runnable] {
        current_java_thread = shared_from_this();
        try {
            if (vm && !vm->stopped()) {
                std::string owner_name = runnable.as_ref() ? std::string(runnable.as_ref()->java_class_name())
                                                           : "java/lang/Runnable";
                vm->invoke_virtual_internal(182, runnable, owner_name, "run", "()V", {});
            }
        } catch (const JavaThrow& e) {
            Vm::log(std::string("MIDlet thread stopped: ") + e.what());
        } catch (const std::exception& e) {
            Vm::log(std::string("MIDlet thread stopped: ") + e.what());
        }
        finished_.store(true, std::memory_order_release);
        {
            std::lock_guard<std::mutex> lock(sleep_mutex_);
            sleep_cv_.notify_all();
        }
    });
    thread_.detach();
}

void JThreadObj::sleep(std::int64_t ms) {
    auto cur = current();
    Vm* vm = cur ? cur->vm_ : Vm::current;
    if (vm && vm->stopped()) throw JavaThrow("java/lang/VirtualMachineError", "VM stopped");
    if (ms <= 0) return;
    Vm::release_gil_while_blocked();
    try {
        std::unique_lock<std::mutex> lock(cur->sleep_mutex_);
        cur->sleep_cv_.wait_for(lock, std::chrono::milliseconds(ms), [&] {
            return cur->interrupted_.load(std::memory_order_acquire) ||
                   (vm && vm->stopped());
        });
    } catch (...) {
        Vm::reacquire_gil_after_blocking();
        throw;
    }
    Vm::reacquire_gil_after_blocking();
    if (vm && vm->stopped()) throw JavaThrow("java/lang/VirtualMachineError", "VM stopped");
}

std::shared_ptr<Value> Libraries::unhandled() {
    static auto v = std::make_shared<Value>(std::make_shared<Object>());
    return v;
}

std::u16string Libraries::str(const Value& v) {
    if (v.is_null()) return u"null";
    if (v.is_int()) return from_ascii(std::to_string(v.as_int()));
    if (v.is_long()) return from_ascii(std::to_string(v.as_long()));
    if (v.is_float()) return from_ascii(java_format::to_string_float(v.as_float()));
    if (v.is_double()) return from_ascii(java_format::to_string(v.as_double()));
    if (v.is_ref()) {
        if (auto* s = dynamic_cast<StringObj*>(v.as_ref().get())) return s->value;
        if (auto* sb = dynamic_cast<JStringBuilderObj*>(v.as_ref().get())) return sb->value;
        if (auto* b = dynamic_cast<JBoxedObj*>(v.as_ref().get())) {
            if (b->kind() == "Boolean") return b->value() ? u"true" : u"false";
            if (b->kind() == "Character") return std::u16string(1, static_cast<char16_t>(b->value()));
            return from_ascii(std::to_string(b->value()));
        }
        if (auto* jo = dynamic_cast<JObject*>(v.as_ref().get())) {
            if (Vm::current) {
                try {
                    Value r = Vm::current->invoke_virtual_internal(182, v, "java/lang/Object",
                                                                    "toString", "()Ljava/lang/String;", {});
                    return jstring_value(r);
                } catch (...) {
                    return u"null";
                }
            }
        }
        if (auto* thr = dynamic_cast<JThrowable*>(v.as_ref().get())) {
            return from_ascii(thr->class_name + (thr->message ? ": " + *thr->message : ""));
        }
    }
    return u"null";
}

std::optional<Value> Libraries::get_static_field(const std::string& owner, const std::string& name) {
    static auto stdout_obj = std::make_shared<JPrintStreamObj>();
    static auto runtime_obj = std::make_shared<JRuntimeObj>();
    static auto true_obj = std::make_shared<JBoxedObj>("Boolean", 1);
    static auto false_obj = std::make_shared<JBoxedObj>("Boolean", 0);
    const std::string key = owner + "." + name;
    static const std::map<std::string, Value> constants = {
        {"java/lang/Math.PI", Value(3.14159265358979323846)},
        {"java/lang/Math.E", Value(2.7182818284590452354)},
        {"java/lang/Character.MIN_VALUE", Value(static_cast<std::int32_t>(0))},
        {"java/lang/Character.MAX_VALUE", Value(static_cast<std::int32_t>(65535))},
        {"java/lang/Character.SIZE", Value(static_cast<std::int32_t>(16))},
        {"java/lang/Character.BYTES", Value(static_cast<std::int32_t>(2))},
        {"java/lang/Byte.MIN_VALUE", Value(static_cast<std::int32_t>(-128))},
        {"java/lang/Byte.MAX_VALUE", Value(static_cast<std::int32_t>(127))},
        {"java/lang/Byte.SIZE", Value(static_cast<std::int32_t>(8))},
        {"java/lang/Byte.BYTES", Value(static_cast<std::int32_t>(1))},
        {"java/lang/Short.MIN_VALUE", Value(static_cast<std::int32_t>(-32768))},
        {"java/lang/Short.MAX_VALUE", Value(static_cast<std::int32_t>(32767))},
        {"java/lang/Short.SIZE", Value(static_cast<std::int32_t>(16))},
        {"java/lang/Short.BYTES", Value(static_cast<std::int32_t>(2))},
        {"java/lang/Integer.MAX_VALUE", Value(std::numeric_limits<std::int32_t>::max())},
        {"java/lang/Integer.MIN_VALUE", Value(std::numeric_limits<std::int32_t>::min())},
        {"java/lang/Integer.SIZE", Value(static_cast<std::int32_t>(32))},
        {"java/lang/Integer.BYTES", Value(static_cast<std::int32_t>(4))},
        {"java/lang/Long.MAX_VALUE", Value(std::numeric_limits<std::int64_t>::max())},
        {"java/lang/Long.MIN_VALUE", Value(std::numeric_limits<std::int64_t>::min())},
        {"java/lang/Long.SIZE", Value(static_cast<std::int32_t>(64))},
        {"java/lang/Long.BYTES", Value(static_cast<std::int32_t>(8))},
        {"java/lang/Float.MAX_VALUE", Value(std::numeric_limits<float>::max())},
        {"java/lang/Float.MIN_VALUE", Value(std::numeric_limits<float>::min())},
        {"java/lang/Float.NaN", Value(std::numeric_limits<float>::quiet_NaN())},
        {"java/lang/Float.POSITIVE_INFINITY", Value(std::numeric_limits<float>::infinity())},
        {"java/lang/Float.NEGATIVE_INFINITY", Value(-std::numeric_limits<float>::infinity())},
        {"java/lang/Float.SIZE", Value(static_cast<std::int32_t>(32))},
        {"java/lang/Float.BYTES", Value(static_cast<std::int32_t>(4))},
        {"java/lang/Double.MAX_VALUE", Value(std::numeric_limits<double>::max())},
        {"java/lang/Double.MIN_VALUE", Value(std::numeric_limits<double>::min())},
        {"java/lang/Double.NaN", Value(std::numeric_limits<double>::quiet_NaN())},
        {"java/lang/Double.POSITIVE_INFINITY", Value(std::numeric_limits<double>::infinity())},
        {"java/lang/Double.NEGATIVE_INFINITY", Value(-std::numeric_limits<double>::infinity())},
        {"java/lang/Double.SIZE", Value(static_cast<std::int32_t>(64))},
        {"java/lang/Double.BYTES", Value(static_cast<std::int32_t>(8))},
        {"java/lang/Integer.TYPE", Value(JClassObj::of("int"))},
        {"java/lang/Long.TYPE", Value(JClassObj::of("long"))},
        {"java/lang/Double.TYPE", Value(JClassObj::of("double"))},
        {"java/lang/Float.TYPE", Value(JClassObj::of("float"))},
        {"java/lang/Boolean.TYPE", Value(JClassObj::of("boolean"))},
        {"java/lang/Byte.TYPE", Value(JClassObj::of("byte"))},
        {"java/lang/Short.TYPE", Value(JClassObj::of("short"))},
        {"java/lang/Character.TYPE", Value(JClassObj::of("char"))},
        {"java/lang/Void.TYPE", Value(JClassObj::of("void"))},
    };
    auto it = constants.find(key);
    if (it != constants.end()) return it->second;
    if (key == "java/lang/System.out" || key == "java/lang/System.err") return Value(std::static_pointer_cast<Object>(stdout_obj));
    if (key == "java/lang/Boolean.TRUE") return Value(std::static_pointer_cast<Object>(true_obj));
    if (key == "java/lang/Boolean.FALSE") return Value(std::static_pointer_cast<Object>(false_obj));
    return JavaUtil::get_static_field(owner, name);
}

Value Libraries::new_instance(Vm& vm, const std::string& cls, const std::string& desc,
                              const std::vector<Value>& a) {
    if (cls == "java/util/Vector") {
        auto v = std::make_shared<JVectorObj>();
        return Value(v);
    }
    if (cls == "java/util/Stack") {
        return Value(std::make_shared<JStackObj>());
    }
    if (cls == "java/util/Random") {
        if (desc == "(J)V" && !a.empty()) return Value(std::make_shared<JRandomObj>(as_long(a[0])));
        return Value(std::make_shared<JRandomObj>());
    }
    if (cls == "java/util/Hashtable") {
        if (desc == "(I)V") {
            const std::int32_t cap = as_int(a.at(0));
            if (cap < 0) throw JavaThrow("java/lang/IllegalArgumentException", "capacity " + std::to_string(cap));
            return Value(std::make_shared<JHashtableObj>(static_cast<std::size_t>(cap)));
        }
        return Value(std::make_shared<JHashtableObj>());
    }
    if (cls == "java/util/Date") {
        std::int64_t ms = (desc == "(J)V" && !a.empty())
                              ? as_long(a[0])
                              : std::chrono::duration_cast<std::chrono::milliseconds>(
                                    std::chrono::system_clock::now().time_since_epoch()).count();
        return Value(std::make_shared<JDateObj>(ms));
    }
    if (cls == "java/lang/StringBuffer" || cls == "java/lang/StringBuilder") {
        auto sb = std::make_shared<JStringBuilderObj>();
        if (desc == "(I)V") {
            // StringBuffer(int capacity): the argument sizes the buffer, it is not its content.
            if (as_int(a.at(0)) < 0) throw JavaThrow("java/lang/NegativeArraySizeException", std::to_string(as_int(a[0])));
        } else if (!a.empty()) {
            sb->value = str(a[0]);
        }
        return Value(sb);
    }
    if (cls == "java/lang/Integer") return Value(static_cast<std::int32_t>(a.empty() ? 0 : as_int(a[0])));
    if (cls == "java/lang/Character") {
        return Value(std::make_shared<JBoxedObj>("Character", a.empty() ? 0 : as_int(a[0])));
    }
    if (cls == "java/lang/Byte" || cls == "java/lang/Short") {
        std::int32_t v = 0;
        if (!a.empty()) {
            if (is_string(a[0])) {
                v = java_format::parse_int(jstring_value(a[0]), 10);
            } else {
                v = as_int(a[0]);
            }
        }
        if (cls == "java/lang/Byte") v = static_cast<std::int8_t>(v);
        else v = static_cast<std::int16_t>(v);
        return Value(std::make_shared<JBoxedObj>(cls == "java/lang/Byte" ? "Byte" : "Short", v));
    }
    if (cls == "java/lang/Long") return Value(static_cast<std::int64_t>(a.empty() ? 0 : as_long(a[0])));
    if (cls == "java/lang/Double") return Value(a.empty() ? 0.0 : as_double(a[0]));
    if (cls == "java/lang/Float") return Value(a.empty() ? 0.0f : as_float(a[0]));
    if (cls == "java/lang/Boolean") {
        bool b = false;
        if (!a.empty()) {
            b = is_string(a[0]) ? to_ascii(jstring_value(a[0])) == "true"
                                : (a[0].is_int() ? truthy(a[0]) : false);
        }
        return Value(std::make_shared<JBoxedObj>("Boolean", bool_v(b)));
    }
    if (cls == "java/lang/Thread") {
        auto t = std::make_shared<JThreadObj>(&vm);
        if (!a.empty()) {
            if (is_string(a[0])) t->name = to_ascii(jstring_value(a[0]));
            else t = t;  // target applied in init_super / <init>
        }
        if (a.size() > 1 && is_string(a[1])) t->name = to_ascii(jstring_value(a[1]));
        return Value(t);
    }
    if (cls == "java/lang/Object") return Value(std::make_shared<Object>());
    if (cls == "java/lang/String") {
        if (a.empty()) return jstr(u"");
        const int alen = any_array_length(a[0]);
        if (alen >= 0) {
            const int off = a.size() >= 3 ? as_int(a[1]) : 0;
            const int len = a.size() >= 3 ? as_int(a[2]) : alen;
            std::u16string chars;
            if (char_array_to_u16(a[0], chars, off, len)) {
                return jstr(chars);
            }
            std::vector<std::uint8_t> bytes;
            if (byte_array_to_bytes(a[0], bytes, off, len)) {
                return jstr(std::string(reinterpret_cast<const char*>(bytes.data()), bytes.size()));
            }
        }
        return jstr(str(a[0]));
    }
    Value v = JavaUtil::new_instance(cls, a);
    if (!v.is_null()) return v;
    return JavaCollections::new_instance(cls, a);
}

void Libraries::init_super(Vm& vm, JObject& obj, const std::string& owner,
                           const std::string& desc, const std::vector<Value>& args) {
    (void)desc;
    if (owner == "java/lang/Enum") {
        enum_init(obj, args);
        return;
    }
    if (owner == "java/util/TimerTask") {
        // A user subclass keeps its scheduling state (scheduled/cancelled) in this host object.
        obj.host = std::make_shared<JTimerTaskObj>();
        return;
    }
    if (owner == "java/lang/Thread") {
        auto t = std::make_shared<JThreadObj>(&vm);
        if (!args.empty()) {
            t->target_ = args[0];
            if (is_string(args[0])) t->name = to_ascii(jstring_value(args[0]));
        }
        obj.host = t;
    }
}

namespace {
constexpr const char* kEnumNameKey = "\x01java/lang/Enum.name";
constexpr const char* kEnumOrdinalKey = "\x01java/lang/Enum.ordinal";
}  // namespace

bool Libraries::try_invoke_reader(const std::shared_ptr<JStreamObj>& st, const std::string& name,
                                  const std::vector<Value>& args, Value& result) {
    if (name == "read") {
        if (args.empty()) {
            result = Value(reader_read_unit(*st));
            return true;
        }
        if (!args[0].is_ref() || !args[0].as_ref()) throw JavaThrow("java/lang/NullPointerException", "InputStreamReader.read");
        auto* cbuf = dynamic_cast<CharArray*>(args[0].as_ref().get());
        if (!cbuf) return false;
        const std::int32_t length = static_cast<std::int32_t>(cbuf->data.size());
        const std::int32_t off = args.size() >= 3 ? as_int(args[1]) : 0;
        const std::int32_t len = args.size() >= 3 ? as_int(args[2]) : length;
        if (len == 0) {
            result = Value(static_cast<std::int32_t>(0));
            return true;
        }
        if (off < 0 || len < 0 || off > length - len) {
            throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "InputStreamReader.read");
        }
        std::int32_t n = 0;
        while (n < len) {
            const std::int32_t c = reader_read_unit(*st);
            if (c < 0) break;
            cbuf->data[static_cast<std::size_t>(off + n)] = static_cast<std::uint16_t>(c);
            ++n;
        }
        result = Value(static_cast<std::int32_t>(n == 0 ? -1 : n));
        return true;
    }
    if (name == "ready") {
        result = Value(static_cast<std::int32_t>((st->pending_low >= 0 || st->pos < st->data.size()) ? 1 : 0));
        return true;
    }
    if (name == "close") {
        st->closed = true;
        return true;
    }
    return false;
}

void Libraries::enum_init(JObject& obj, const std::vector<Value>& args) {
    obj.fields[kEnumNameKey] = args.size() > 0 ? args[0] : Value::null();
    obj.fields[kEnumOrdinalKey] = args.size() > 1 ? args[1] : Value(static_cast<std::int32_t>(0));
}

bool Libraries::try_invoke_enum(JObject& obj, const std::string& name, const std::vector<Value>& args,
                                Value& result) {
    const auto ord_it = obj.fields.find(kEnumOrdinalKey);
    if (ord_it == obj.fields.end()) return false;  // not an enum constant
    const Value ordinal = ord_it->second;
    const Value name_value = obj.fields.at(kEnumNameKey);
    if ((name == "name" || name == "toString") && args.empty()) {
        result = name_value;
        return true;
    }
    if (name == "ordinal" && args.empty()) {
        result = ordinal;
        return true;
    }
    if (name == "compareTo" && args.size() == 1) {
        if (args[0].is_null()) throw JavaThrow("java/lang/NullPointerException", std::nullopt);
        auto* other = dynamic_cast<JObject*>(args[0].as_ref().get());
        if (!other) return false;
        const auto other_it = other->fields.find(kEnumOrdinalKey);
        if (other_it == other->fields.end()) return false;
        // Java: this.ordinal - other.ordinal, with int wraparound.
        result = Value(static_cast<std::int32_t>(static_cast<std::uint32_t>(ordinal.as_int()) -
                                                 static_cast<std::uint32_t>(other_it->second.as_int())));
        return true;
    }
    if (name == "getDeclaringClass" && args.empty()) {
        // The declaring enum is the class whose superclass is java/lang/Enum (constant bodies are subclasses).
        const JClass* c = obj.cls.get();
        while (c && c->super_name && *c->super_name != "java/lang/Enum") c = c->super.get();
        const std::string decl = c ? c->name : (obj.cls ? obj.cls->name : std::string("java/lang/Enum"));
        result = Value(Ref(ClassObj::of(decl, false)));
        return true;
    }
    if (name == "equals" && args.size() == 1) {
        result = Value(static_cast<std::int32_t>(
            args[0].is_ref() && args[0].as_ref().get() == static_cast<const Object*>(&obj) ? 1 : 0));
        return true;
    }
    return false;
}

bool Libraries::try_invoke_static(const std::string& owner, const std::string& name,
                                  const std::string& desc, const std::vector<Value>& a,
                                  Value& result) {
    if (owner == "java/lang/Math") return math_call(name, a, result);
    if (owner == "java/lang/Integer" || owner == "java/lang/Long" || owner == "java/lang/Double" ||
        owner == "java/lang/Float" || owner == "java/lang/Boolean" || owner == "java/lang/Character" ||
        owner == "java/lang/Short" || owner == "java/lang/Byte") {
        return integer_call(owner, name, a, result);
    }
    if (owner == "java/lang/String" && name == "valueOf") {
        result = jstr(a.empty() ? u"null" : str(a[0]));
        return true;
    }
    if (owner == "java/lang/System") {
        if (name == "arraycopy" && a.size() >= 5) {
            do_arraycopy(a[0], as_int(a[1]), a[2], as_int(a[3]), as_int(a[4]));
            return true;
        }
        if (name == "currentTimeMillis") {
            result = Value(std::chrono::duration_cast<std::chrono::milliseconds>(
                               std::chrono::system_clock::now().time_since_epoch()).count());
            return true;
        }
        if (name == "nanoTime") {
            result = Value(std::chrono::duration_cast<std::chrono::nanoseconds>(
                               std::chrono::steady_clock::now().time_since_epoch()).count());
            return true;
        }
        if (name == "identityHashCode") {
            result = Value(a.empty() || !a[0].is_ref() || !a[0].as_ref()
                               ? static_cast<std::int32_t>(0)
                               : static_cast<std::int32_t>(reinterpret_cast<std::uintptr_t>(a[0].as_ref().get()) & 0x7FFFFFFF));
            return true;
        }
        if (name == "gc" || name == "exit") { return true; }
        if (name == "getProperty") {
            const std::string key = !a.empty() ? to_ascii(jstring_value(a[0])) : std::string();
            if (key == "microedition.platform") { result = jstr("Lumia_J2ME"); return true; }
            if (key == "microedition.configuration") { result = jstr("CLDC-1.1"); return true; }
            if (key == "microedition.profiles") { result = jstr("MIDP-2.1"); return true; }
            if (key == "microedition.encoding") { result = jstr("UTF-8"); return true; }
            if (key == "microedition.locale") { result = jstr("en-US"); return true; }
            if (key == "java.version") { result = jstr("1.8.0"); return true; }
            result = a.size() > 1 ? a[1] : Value::null();
            return true;
        }
    }
    if (owner == "java/lang/Runtime" && name == "getRuntime") {
        static auto rt = std::make_shared<JRuntimeObj>();
        result = Value(std::static_pointer_cast<Object>(rt));
        return true;
    }
    if (owner == "java/lang/Thread") {
        if (name == "currentThread") { result = Value(std::static_pointer_cast<Object>(JThreadObj::current())); return true; }
        if (name == "sleep") { JThreadObj::sleep(as_long(a.at(0))); return true; }
        if (name == "yield") { Vm::yield_thread(); return true; }
        if (name == "interrupted") { result = Value(bool_v(JThreadObj::clear_interrupted())); return true; }
        if (name == "activeCount") { result = Value(static_cast<std::int32_t>(1)); return true; }
    }
    if (owner == "java/lang/Class" && name == "forName") {
        result = Value(JClassObj::of(to_ascii(jstring_value(a.at(0)))));
        return true;
    }
    return JavaUtil::try_invoke_static(owner, name, desc, a, result) ||
           JavaCollections::try_invoke(Value::null(), name, desc, a, result);
}

bool Libraries::try_string(const std::u16string& s, const std::string& name,
                           const std::string& desc, const std::vector<Value>& a, Value& result) {
    return string_method(s, name, desc, a, result);
}

// ---------------------------------------------------------------------------------------------
// java.util.Hashtable (Runtime/src/java/util/Hashtable.java). Keys are hashed and compared through
// the VM (hashCode / equals), as the rt does, so user classes with their own hashCode are placed the
// same way.
// ---------------------------------------------------------------------------------------------

namespace {

std::int32_t ht_hash_of(Vm& vm, const Value& key) {
    return as_int(vm.invoke_virtual_internal(182, key, "java/lang/Object", "hashCode", "()I", {})) & 0x7FFFFFFF;
}

bool ht_equals(Vm& vm, const Value& stored, const Value& other) {
    return vm.invoke_virtual_internal(182, stored, "java/lang/Object", "equals", "(Ljava/lang/Object;)Z",
                                      {other}).as_int() != 0;
}

struct HtSlot {
    std::size_t bucket;
    std::size_t pos;
};

// Locates `key` (already hashed to `hash`). Callers check for null keys first.
std::optional<HtSlot> ht_find(Vm& vm, const JHashtableObj& h, const Value& key, std::int32_t hash) {
    const std::size_t b = static_cast<std::size_t>(hash) % h.table.size();
    const auto& chain = h.table[b];
    for (std::size_t i = 0; i < chain.size(); ++i) {
        if (chain[i].hash == hash && ht_equals(vm, chain[i].key, key)) return HtSlot{b, i};
    }
    return std::nullopt;
}

void ht_rehash(JHashtableObj& h) {
    std::vector<JHashtableObj::Chain> nt(h.table.size() * 2 + 1);
    for (const auto& chain : h.table) {
        for (const auto& e : chain) {
            // The rt pushes each entry onto the head of its new chain, so chains reverse here.
            auto& dst = nt[static_cast<std::size_t>(e.hash) % nt.size()];
            dst.insert(dst.begin(), e);
        }
    }
    h.table = std::move(nt);
}

Value ht_get(Vm& vm, const JHashtableObj& h, const Value& key) {
    if (key.is_null()) throw JavaThrow("java/lang/NullPointerException", "Hashtable.get");
    if (auto s = ht_find(vm, h, key, ht_hash_of(vm, key))) return h.table[s->bucket][s->pos].value;
    return Value::null();
}

Value ht_put(Vm& vm, JHashtableObj& h, const Value& key, const Value& value) {
    if (key.is_null() || value.is_null()) throw JavaThrow("java/lang/NullPointerException", "Hashtable.put");
    const std::int32_t hash = ht_hash_of(vm, key);
    if (auto s = ht_find(vm, h, key, hash)) {
        auto& e = h.table[s->bucket][s->pos];
        Value old = e.value;
        e.value = value;
        return old;
    }
    if (h.count >= h.table.size()) ht_rehash(h);
    auto& chain = h.table[static_cast<std::size_t>(hash) % h.table.size()];
    chain.insert(chain.begin(), JHashtableObj::Entry{hash, key, value});
    ++h.count;
    return Value::null();
}

Value ht_remove(Vm& vm, JHashtableObj& h, const Value& key) {
    if (key.is_null()) return Value::null();
    const std::int32_t hash = ht_hash_of(vm, key);
    auto s = ht_find(vm, h, key, hash);
    if (!s) return Value::null();
    auto& chain = h.table[s->bucket];
    Value old = chain[s->pos].value;
    chain.erase(chain.begin() + static_cast<std::ptrdiff_t>(s->pos));
    --h.count;
    return old;
}

bool hashtable_call(Vm& vm, JHashtableObj& h, const std::string& name, const std::string& desc,
                    const std::vector<Value>& a, Value& result) {
    const std::string sig = name + desc;
    // Runtime/src/java/util/Hashtable.java
    if (sig == "size()I") { result = Value(static_cast<std::int32_t>(h.count)); return true; }
    if (sig == "isEmpty()Z") { result = Value(bool_v(h.count == 0)); return true; }
    if (sig == "clear()V") {
        for (auto& chain : h.table) chain.clear();
        h.count = 0;
        return true;
    }
    if (sig == "containsKey(Ljava/lang/Object;)Z") {
        if (a.at(0).is_null()) throw JavaThrow("java/lang/NullPointerException", "Hashtable.containsKey");
        result = Value(bool_v(ht_find(vm, h, a[0], ht_hash_of(vm, a[0])).has_value()));
        return true;
    }
    if (sig == "get(Ljava/lang/Object;)Ljava/lang/Object;") { result = ht_get(vm, h, a.at(0)); return true; }
    if (sig == "put(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;") {
        result = ht_put(vm, h, a.at(0), a.at(1));
        return true;
    }
    if (sig == "remove(Ljava/lang/Object;)Ljava/lang/Object;") { result = ht_remove(vm, h, a.at(0)); return true; }
    if (sig == "contains(Ljava/lang/Object;)Z") {
        if (a.at(0).is_null()) throw JavaThrow("java/lang/NullPointerException", "Hashtable.contains");
        bool found = false;
        for (const auto& chain : h.table) {
            for (const auto& e : chain) {
                if (!found && ht_equals(vm, e.value, a[0])) found = true;
            }
        }
        result = Value(bool_v(found));
        return true;
    }
    if (sig == "keys()Ljava/util/Enumeration;" || sig == "elements()Ljava/util/Enumeration;") {
        const bool keys = name == "keys";
        std::vector<Value> items;
        items.reserve(h.count);
        for (const auto& kv : h.pairs()) items.push_back(keys ? kv.first : kv.second);
        result = Value(std::make_shared<JEnumerationObj>(std::move(items)));
        return true;
    }
    // Collection-style extras (not in the rt) built on the same storage.
    if (sig == "keySet()Ljava/util/Set;") {
        auto set = std::make_shared<JHashSetObj>();
        for (const auto& kv : h.pairs()) set->items.insert(kv.first);
        result = Value(set);
        return true;
    }
    if (sig == "values()Ljava/util/Collection;") {
        auto list = std::make_shared<JArrayListObj>();
        for (const auto& kv : h.pairs()) list->items.push_back(kv.second);
        result = Value(list);
        return true;
    }
    if (name == "containsValue" && a.size() == 1) {
        return hashtable_call(vm, h, "contains", "(Ljava/lang/Object;)Z", a, result);
    }
    if (name == "putAll" && a.size() == 1 && a[0].is_ref()) {
        if (auto* other = dynamic_cast<JHashtableObj*>(a[0].as_ref().get())) {
            for (const auto& kv : other->pairs()) ht_put(vm, h, kv.first, kv.second);
            return true;
        }
        if (auto* other = dynamic_cast<JHashMapObj*>(a[0].as_ref().get())) {
            for (const auto& kv : other->entries) {
                if (kv.first.is_null() || kv.second.is_null()) {
                    throw JavaThrow("java/lang/NullPointerException", "Hashtable null key/value");
                }
                ht_put(vm, h, kv.first, kv.second);
            }
            return true;
        }
        return false;
    }
    if (name == "clone" && a.empty()) {
        auto copy = std::make_shared<JHashtableObj>();
        copy->table = h.table;
        copy->count = h.count;
        result = Value(copy);
        return true;
    }
    if (name == "equals" && a.size() == 1) {
        auto* o = a[0].is_ref() ? dynamic_cast<JHashtableObj*>(a[0].as_ref().get()) : nullptr;
        bool eq = o && o->count == h.count;
        if (eq) {
            for (const auto& kv : h.pairs()) {
                auto s = ht_find(vm, *o, kv.first, ht_hash_of(vm, kv.first));
                if (!s || !ht_equals(vm, o->table[s->bucket][s->pos].value, kv.second)) { eq = false; break; }
            }
        }
        result = Value(bool_v(eq));
        return true;
    }
    if (name == "hashCode" && a.empty()) {
        std::int32_t hash = 0;
        for (const auto& kv : h.pairs()) {
            hash += ht_hash_of(vm, kv.first) ^ ht_hash_of(vm, kv.second);
        }
        result = Value(hash);
        return true;
    }
    return false;
}

}  // namespace

bool Libraries::try_invoke_virtual(const Value& recv, const std::string& owner,
                                   const std::string& name, const std::string& desc,
                                   const std::vector<Value>& a, Value& result) {
    if (!recv.is_ref()) return false;
    const auto& obj = recv.as_ref();
    const std::string sig = name + desc;

    if (auto* sb = dynamic_cast<JStringBuilderObj*>(obj.get())) {
        return StringBuilder_call(std::static_pointer_cast<JStringBuilderObj>(obj), name, desc, a, result);
    }
    if (auto* v = dynamic_cast<JVectorObj*>(obj.get())) {
        auto check_vec_idx = [&](int i, bool allow_end = false) -> std::size_t {
            std::size_t limit = allow_end ? v->items.size() + 1 : v->items.size();
            if (i < 0 || static_cast<std::size_t>(i) >= limit) {
                throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException",
                                std::to_string(i) + " >= " + std::to_string(v->items.size()));
            }
            return static_cast<std::size_t>(i);
        };
        if (auto* st = dynamic_cast<JStackObj*>(v)) {
            if (name == "push") { st->items.push_back(a.at(0)); result = a.at(0); return true; }
            if (name == "pop") {
                if (st->items.empty()) throw JavaThrow("java/util/EmptyStackException", "empty stack");
                result = st->items.back();
                st->items.pop_back();
                return true;
            }
            if (name == "peek") {
                if (st->items.empty()) throw JavaThrow("java/util/EmptyStackException", "empty stack");
                result = st->items.back();
                return true;
            }
            if (name == "empty") { result = Value(bool_v(st->items.empty())); return true; }
            if (name == "search") {
                int found = -1;
                for (int i = static_cast<int>(st->items.size()) - 1; i >= 0; --i) {
                    if (value_equal(st->items[static_cast<std::size_t>(i)], a.at(0))) {
                        found = static_cast<int>(st->items.size()) - i;
                        break;
                    }
                }
                result = Value(found);
                return true;
            }
        }
        if (name == "copyInto" && a.size() == 1) {
            auto* dst = a[0].is_ref() ? dynamic_cast<RefArray*>(a[0].as_ref().get()) : nullptr;
            if (!dst) throw JavaThrow("java/lang/NullPointerException", "Vector.copyInto");
            if (v->items.size() > dst->data.size()) {
                throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "Vector.copyInto");
            }
            for (std::size_t i = 0; i < v->items.size(); ++i) dst->data[i] = v->items[i];
            return true;
        }
        if (name == "addElement") { v->items.push_back(a.at(0)); return true; }
        if (name == "add") {
            if (a.size() >= 2) {
                std::size_t i = check_vec_idx(as_int(a.at(0)), true);
                v->items.insert(v->items.begin() + static_cast<std::ptrdiff_t>(i), a.at(1));
            } else {
                v->items.push_back(a.at(0));
                result = Value(static_cast<std::int32_t>(1));
            }
            return true;
        }
        if (name == "insertElementAt") {
            std::size_t i = check_vec_idx(as_int(a.at(1)), true);
            v->items.insert(v->items.begin() + static_cast<std::ptrdiff_t>(i), a.at(0));
            return true;
        }
        if (name == "elementAt" || name == "get") {
            result = v->items[check_vec_idx(as_int(a.at(0)))];
            return true;
        }
        if (name == "firstElement") {
            if (v->items.empty()) throw JavaThrow("java/util/NoSuchElementException", "empty vector");
            result = v->items.front();
            return true;
        }
        if (name == "lastElement") {
            if (v->items.empty()) throw JavaThrow("java/util/NoSuchElementException", "empty vector");
            result = v->items.back();
            return true;
        }
        if (name == "setElementAt") {
            v->items[check_vec_idx(as_int(a.at(1)))] = a.at(0);
            return true;
        }
        if (name == "set") {
            std::size_t i = check_vec_idx(as_int(a.at(0)));
            result = v->items[i];
            v->items[i] = a.at(1);
            return true;
        }
        if (name == "removeElementAt") {
            std::size_t i = check_vec_idx(as_int(a.at(0)));
            result = v->items[i];
            v->items.erase(v->items.begin() + static_cast<std::ptrdiff_t>(i));
            return true;
        }
        if (name == "remove") {
            if (!desc.empty() && desc.size() > 1 && desc[1] == 'I') {
                std::size_t i = check_vec_idx(as_int(a.at(0)));
                result = v->items[i];
                v->items.erase(v->items.begin() + static_cast<std::ptrdiff_t>(i));
            } else {
                for (std::size_t i = 0; i < v->items.size(); ++i) {
                    if (value_equal(v->items[i], a.at(0))) {
                        v->items.erase(v->items.begin() + static_cast<std::ptrdiff_t>(i));
                        result = Value(static_cast<std::int32_t>(1)); return true;
                    }
                }
                result = Value(static_cast<std::int32_t>(0));
            }
            return true;
        }
        if (name == "removeElement") {
            for (std::size_t i = 0; i < v->items.size(); ++i) {
                if (value_equal(v->items[i], a.at(0))) {
                    v->items.erase(v->items.begin() + static_cast<std::ptrdiff_t>(i));
                    result = Value(static_cast<std::int32_t>(1)); return true;
                }
            }
            result = Value(static_cast<std::int32_t>(0)); return true;
        }
        if (name == "removeAllElements" || name == "clear") { v->items.clear(); return true; }
        if (name == "size") { result = Value(static_cast<std::int32_t>(v->items.size())); return true; }
        if (name == "isEmpty") { result = Value(bool_v(v->items.empty())); return true; }
        if (name == "contains") {
            for (const auto& x : v->items) if (value_equal(x, a.at(0))) { result = Value(static_cast<std::int32_t>(1)); return true; }
            result = Value(static_cast<std::int32_t>(0)); return true;
        }
        if (name == "indexOf") {
            int raw_start = a.size() >= 2 ? as_int(a.at(1)) : 0;
            if (raw_start < 0) raw_start = 0;
            int idx = -1;
            for (std::size_t i = static_cast<std::size_t>(raw_start); i < v->items.size(); ++i) {
                if (value_equal(v->items[i], a.at(0))) { idx = static_cast<int>(i); break; }
            }
            result = Value(idx); return true;
        }
        if (name == "lastIndexOf") {
            int start = a.size() >= 2 ? as_int(a.at(1)) : static_cast<int>(v->items.size()) - 1;
            int idx = -1;
            for (int i = std::min(start, static_cast<int>(v->items.size()) - 1); i >= 0; --i) {
                if (value_equal(v->items[static_cast<std::size_t>(i)], a.at(0))) { idx = i; break; }
            }
            result = Value(idx); return true;
        }
        if (name == "elements") { result = Value(std::make_shared<JEnumerationObj>(v->items)); return true; }
        if (name == "iterator") {
            auto self = std::static_pointer_cast<JVectorObj>(obj);
            result = Value(std::make_shared<JIteratorObj>(
                v->items, [self](const Value& val) {
                    for (std::size_t i = 0; i < self->items.size(); ++i) {
                        if (value_equal(self->items[i], val)) {
                            self->items.erase(self->items.begin() + static_cast<std::ptrdiff_t>(i));
                            break;
                        }
                    }
                }));
            return true;
        }
        if (name == "toArray") {
            if (!a.empty() && a[0].is_ref()) {
                if (auto* dst = dynamic_cast<ArrayObj*>(a[0].as_ref().get())) {
                    if (dst->length() >= v->items.size()) {
                        for (std::size_t i = 0; i < v->items.size(); ++i) dst->elements[i] = v->items[i];
                        if (dst->length() > v->items.size()) dst->elements[v->items.size()] = Value::null();
                        result = a[0];
                        return true;
                    }
                    auto fresh = std::make_shared<ArrayObj>(dst->component, v->items.size());
                    fresh->elements = v->items;
                    result = Value(fresh);
                    return true;
                }
            }
            auto arr = std::make_shared<ArrayObj>('L', v->items.size());
            arr->elements = v->items;
            result = Value(arr); return true;
        }
        if (name == "copyInto") {
            if (a.empty() || a.at(0).is_null()) throw JavaThrow("java/lang/NullPointerException", "copyInto");
            auto* dst = dynamic_cast<ArrayObj*>(a.at(0).as_ref().get());
            if (!dst) return false;
            if (dst->length() < v->items.size()) {
                throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "copyInto");
            }
            for (std::size_t i = 0; i < v->items.size(); ++i) dst->elements[i] = v->items[i];
            return true;
        }
        if (name == "capacity") { result = Value(static_cast<std::int32_t>(std::max<std::size_t>(v->items.size(), 10))); return true; }
        if (name == "ensureCapacity" || name == "trimToSize") { return true; }
        if (name == "setSize") {
            int raw_n = as_int(a.at(0));
            if (raw_n < 0) throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", std::to_string(raw_n));
            v->items.resize(static_cast<std::size_t>(raw_n), Value::null());
            return true;
        }
        if (name == "clone") {
            auto copy = std::make_shared<JVectorObj>();
            copy->items = v->items;
            result = Value(copy);
            return true;
        }
        if (name == "equals") {
            auto* o = (!a.empty() && a[0].is_ref()) ? dynamic_cast<JVectorObj*>(a[0].as_ref().get()) : nullptr;
            bool eq = o && o->items.size() == v->items.size();
            if (eq) {
                for (std::size_t i = 0; i < v->items.size(); ++i) {
                    if (!value_equal(v->items[i], o->items[i])) { eq = false; break; }
                }
            }
            result = Value(bool_v(eq));
            return true;
        }
        if (name == "hashCode") {
            std::int32_t h = 1;
            for (const auto& x : v->items) h = 31 * h + static_cast<std::int32_t>(value_hash(x));
            result = Value(h);
            return true;
        }
        if (name == "toString") {
            std::u16string out = u"[";
            for (std::size_t i = 0; i < v->items.size(); ++i) {
                if (i > 0) out += u", ";
                out += str(v->items[i]);
            }
            out += u"]";
            result = jstr(out);
            return true;
        }
        return false;
    }
    if (auto* r = dynamic_cast<JRandomObj*>(obj.get())) {
        if (name == "nextInt") { result = Value(a.empty() ? r->next_int() : r->next_int(as_int(a[0]))); return true; }
        if (name == "next" && a.size() == 1) { result = Value(r->next(as_int(a[0]))); return true; }
        if (name == "nextLong") { result = Value(r->next_long()); return true; }
        if (name == "nextFloat") { result = Value(r->next_float()); return true; }
        if (name == "nextDouble") { result = Value(r->next_double()); return true; }
        if (name == "nextBoolean") { result = Value(bool_v(r->next_boolean())); return true; }
        if (name == "setSeed" && !a.empty()) { r->set_seed(as_long(a[0])); return true; }
        if (name == "nextBytes" && !a.empty() && a[0].is_ref()) {
            if (auto* arr = dynamic_cast<ByteArray*>(a[0].as_ref().get())) { r->next_bytes(arr->data); return true; }
        }
        return false;
    }
    if (auto* h = dynamic_cast<JHashtableObj*>(obj.get())) {
        return hashtable_call(*Vm::current, *h, name, desc, a, result);
    }
    if (auto* d = dynamic_cast<JDateObj*>(obj.get())) {
        if (sig == "getTime()J") { result = Value(d->time_millis); return true; }
        if (sig == "setTime(J)V") { d->time_millis = as_long(a.at(0)); return true; }
        if (sig == "before(Ljava/util/Date;)Z") {
            auto* o = (!a.empty() && a[0].is_ref()) ? dynamic_cast<JDateObj*>(a[0].as_ref().get()) : nullptr;
            result = Value(bool_v(o != nullptr && d->time_millis < o->time_millis));
            return true;
        }
        if (sig == "after(Ljava/util/Date;)Z") {
            auto* o = (!a.empty() && a[0].is_ref()) ? dynamic_cast<JDateObj*>(a[0].as_ref().get()) : nullptr;
            result = Value(bool_v(o != nullptr && d->time_millis > o->time_millis));
            return true;
        }
        if (sig == "compareTo(Ljava/util/Date;)I" || sig == "compareTo(Ljava/lang/Object;)I") {
            auto* o = (!a.empty() && a[0].is_ref()) ? dynamic_cast<JDateObj*>(a[0].as_ref().get()) : nullptr;
            if (!o) throw JavaThrow("java/lang/NullPointerException", "Date.compareTo");
            result = Value(static_cast<std::int32_t>(
                d->time_millis < o->time_millis ? -1 : (d->time_millis > o->time_millis ? 1 : 0)));
            return true;
        }
        if (sig == "equals(Ljava/lang/Object;)Z") {
            auto* o = (!a.empty() && a[0].is_ref()) ? dynamic_cast<JDateObj*>(a[0].as_ref().get()) : nullptr;
            result = Value(bool_v(o != nullptr && d->time_millis == o->time_millis));
            return true;
        }
        if (sig == "hashCode()I") {
            result = Value(static_cast<std::int32_t>(d->time_millis ^ (d->time_millis >> 32)));
            return true;
        }
        if (sig == "toString()Ljava/lang/String;") {
            std::time_t secs = static_cast<std::time_t>(d->time_millis / 1000);
            std::tm gm_buf{};
#if defined(_WIN32)
            std::tm* gm = gmtime_s(&gm_buf, &secs) == 0 ? &gm_buf : nullptr;
#else
            std::tm* gm = gmtime_r(&secs, &gm_buf);
#endif
            if (gm) {
                char buf[64];
                if (std::strftime(buf, sizeof(buf), "%a %b %d %H:%M:%S UTC %Y", gm) > 0) {
                    result = jstr(std::string(buf));
                    return true;
                }
            }
            result = jstr("java.util.Date[time=" + std::to_string(d->time_millis) + "]");
            return true;
        }
        return false;
    }
    if (auto* b = dynamic_cast<JBoxedObj*>(obj.get())) {
        if (name == "intValue") { result = Value(b->value()); return true; }
        if (name == "longValue") { result = Value(static_cast<std::int64_t>(b->value())); return true; }
        if (name == "floatValue") { result = Value(static_cast<float>(b->value())); return true; }
        if (name == "doubleValue") { result = Value(static_cast<double>(b->value())); return true; }
        if (name == "booleanValue") { result = Value(bool_v(b->value() != 0)); return true; }
        if (name == "toString") {
            if (b->kind() == "Boolean") result = jstr(b->value() ? u"true" : u"false");
            else if (b->kind() == "Character") result = jstr(std::u16string(1, static_cast<char16_t>(b->value())));
            else result = jstr(std::to_string(b->value()));
            return true;
        }
        if (name == "hashCode") { result = Value(b->value()); return true; }
        if (name == "equals" && !a.empty()) {
            auto* o = dynamic_cast<JBoxedObj*>(a[0].as_ref().get());
            result = Value(bool_v(o && o->kind() == b->kind() && o->value() == b->value()));
            return true;
        }
        if (name == "compareTo" && !a.empty()) {
            auto* o = dynamic_cast<JBoxedObj*>(a[0].as_ref().get());
            result = o ? Value(b->value() - o->value()) : Value(static_cast<std::int32_t>(1));
            return true;
        }
        return false;
    }
    if (auto* rt = dynamic_cast<JRuntimeObj*>(obj.get())) {
        (void)rt;
        if (name == "freeMemory") { result = Value(static_cast<std::int64_t>(std::numeric_limits<std::int32_t>::max() / 4)); return true; }
        if (name == "totalMemory") { result = Value(static_cast<std::int64_t>(std::numeric_limits<std::int32_t>::max() / 2)); return true; }
        if (name == "maxMemory") { result = Value(static_cast<std::int64_t>(std::numeric_limits<std::int32_t>::max())); return true; }
        if (name == "gc") { return true; }
        return false;
    }
    if (auto* ps = dynamic_cast<JPrintStreamObj*>(obj.get())) {
        if (name == "print") { ps->print(a.empty() ? u"null" : str(a[0])); return true; }
        if (name == "println") { ps->println(a.empty() ? u"" : str(a[0])); return true; }
        if (name == "flush" || name == "close") { return true; }
        return false;
    }
    if (auto* t = dynamic_cast<JThreadObj*>(obj.get())) {
        if (sig == "start()V") {
            t->start(t->target_.is_null() ? t->self_ : t->target_, t->self_);
            return true;
        }
        if (name == "join") { t->join(a.empty() ? 0 : as_long(a[0])); return true; }
        if (name == "interrupt") { t->interrupt(); return true; }
        if (name == "isInterrupted") { result = Value(bool_v(t->is_interrupted())); return true; }
        if (name == "isAlive") { result = Value(bool_v(t->is_alive())); return true; }
        if (name == "setName") { t->name = to_ascii(jstring_value(a.at(0))); return true; }
        if (name == "getName") { result = jstr(t->name); return true; }
        if (name == "setPriority") { t->priority = as_int(a.at(0)); return true; }
        if (name == "getPriority") { result = Value(t->priority); return true; }
        if (name == "setDaemon") { t->daemon = truthy(a.at(0)); return true; }
        if (name == "isDaemon") { result = Value(bool_v(t->daemon)); return true; }
        return false;
    }
    if (dynamic_cast<JStreamObj*>(obj.get())) {
        return stream_call(std::static_pointer_cast<JStreamObj>(obj), name, a, result);
    }
    if (dynamic_cast<JConnectionObj*>(obj.get())) {
        return connection_call(std::static_pointer_cast<JConnectionObj>(obj), name, a, result);
    }
    if (auto* ho = dynamic_cast<HostObj*>(obj.get())) {
        if (auto* fs = ho->has_cast() ? ho->as<JFilterStreamObj>() : nullptr) {
            return try_invoke_filter_stream(*Vm::current, std::shared_ptr<JFilterStreamObj>(ho->payload, fs),
                                            name, desc, a, result);
        }
        if (ho->runtime_class == "java/io/DataInputStream") {
            if (auto* hst = ho->as<JStreamObj>()) {
                auto st = std::shared_ptr<JStreamObj>(ho->payload, hst);
                if (sig == "readUTF()Ljava/lang/String;") {
                    std::u16string s;
                    if (st->pos + 2 <= st->data.size()) {
                        std::size_t len = (static_cast<std::size_t>(st->data[st->pos]) << 8) |
                                          static_cast<std::size_t>(st->data[st->pos + 1]);
                        st->pos += 2;
                        std::size_t end = std::min(st->data.size(), st->pos + len);
                        for (; st->pos < end; ++st->pos) {
                            s.push_back(static_cast<char16_t>(st->data[st->pos]));
                        }
                    }
                    result = make_jstring(s);
                    return true;
                }
                return stream_call(st, name, a, result);
            }
            if (sig == "readUTF()Ljava/lang/String;") {
                std::u16string s;
                if (auto* ba = ho->as<ByteArray>()) {
                    if (ba->data.size() >= 2) {
                        std::size_t len = (static_cast<std::size_t>(static_cast<std::uint8_t>(ba->data[0])) << 8) |
                                          static_cast<std::size_t>(static_cast<std::uint8_t>(ba->data[1]));
                        std::size_t end = std::min(ba->data.size(), 2 + len);
                        for (std::size_t i = 2; i < end; ++i) {
                            s.push_back(static_cast<char16_t>(static_cast<std::uint8_t>(ba->data[i])));
                        }
                    }
                }
                result = make_jstring(s);
                return true;
            }
        }
        if (ho->runtime_class == "java/io/InputStream" || ho->runtime_class == "java/io/OutputStream" ||
            ho->runtime_class == "java/io/ByteArrayOutputStream") {
            return stream_call(std::static_pointer_cast<JStreamObj>(ho->payload), name, a, result);
        }
        if (ho->runtime_class == "javax/microedition/io/Connection") {
            return connection_call(std::static_pointer_cast<JConnectionObj>(ho->payload), name, a, result);
        }
        if (ho->runtime_class == "java/lang/Thread" && ho->payload) {
            return try_invoke_virtual(Value(std::static_pointer_cast<Object>(ho->payload)),
                                      owner, name, desc, a, result);
        }
    }
    (void)owner;
    return JavaUtil::try_invoke_virtual(recv, name, desc, a, result) ||
           JavaCollections::try_invoke(recv, name, desc, a, result);
}

}  // namespace microemu::interp
