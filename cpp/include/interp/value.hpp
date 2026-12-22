// Runtime value model for the interpreter. Replaces the C# `object`/`Slot` pair: a Value is a Java
// primitive (int, long, float, double) or a reference (null or a shared heap Object).
//
// Interned boxing (the C# Vm.Box cache) is not needed here: an int is a plain 32-bit value.
#pragma once

#include <cstdint>
#include <memory>
#include <string>
#include <utility>
#include <variant>

namespace microemu::interp {

// Base for every heap value the interpreter can hold: interpreted objects, arrays, strings,
// class objects, lambdas and host (library) objects.
class Object {
public:
    virtual ~Object() = default;
    // Internal Java class name for host objects; interpreted JObject overrides this with its class.
    virtual const char* java_class_name() const noexcept { return "java/lang/Object"; }
};

using Ref = std::shared_ptr<Object>;

class Value {
public:
    using Storage = std::variant<std::monostate, std::int32_t, std::int64_t, float, double, Ref>;

    Value() = default;  // Java null
    Value(std::int32_t v) : v_(v) {}
    Value(std::int64_t v) : v_(v) {}
    Value(float v) : v_(v) {}
    Value(double v) : v_(v) {}
    Value(Ref r) : v_(std::move(r)) {}

    static Value null() { return Value(); }

    bool is_null() const noexcept { return std::holds_alternative<std::monostate>(v_) ||
                                           (std::holds_alternative<Ref>(v_) && !std::get<Ref>(v_)); }
    bool is_int() const noexcept { return std::holds_alternative<std::int32_t>(v_); }
    bool is_long() const noexcept { return std::holds_alternative<std::int64_t>(v_); }
    bool is_float() const noexcept { return std::holds_alternative<float>(v_); }
    bool is_double() const noexcept { return std::holds_alternative<double>(v_); }
    bool is_ref() const noexcept { return std::holds_alternative<Ref>(v_); }

    // Accessors assume the matching kind; use the is_* tests first.
    std::int32_t as_int() const { return std::get<std::int32_t>(v_); }
    std::int64_t as_long() const { return std::get<std::int64_t>(v_); }
    float as_float() const { return std::get<float>(v_); }
    double as_double() const { return std::get<double>(v_); }
    const Ref& as_ref() const { return std::get<Ref>(v_); }

    bool operator==(const Value& other) const noexcept { return v_.index() == other.v_.index() && same_ref_or_equal(other); }

private:
    bool same_ref_or_equal(const Value& other) const noexcept {
        if (is_ref()) return as_ref() == other.as_ref();
        if (std::holds_alternative<std::monostate>(v_)) return true;
        if (is_int()) return as_int() == other.as_int();
        if (is_long()) return as_long() == other.as_long();
        if (is_float()) return as_float() == other.as_float();
        return as_double() == other.as_double();
    }

    Storage v_;
};

// A java.lang.String. Strings are UTF-16 to match Java char semantics.
class StringObj final : public Object {
public:
    explicit StringObj(std::u16string v) : value(std::move(v)) {}
    const char* java_class_name() const noexcept override { return "java/lang/String"; }
    std::u16string value;
};

// Java `char` values are carried as int (their UTF-16 code unit), as in the C# host bridges.

inline bool is_cat2(const Value& v) noexcept { return v.is_long() || v.is_double(); }

inline std::int32_t as_int(const Value& v) {
    if (v.is_int()) return v.as_int();
    if (v.is_long()) return static_cast<std::int32_t>(v.as_long());
    if (v.is_float()) return static_cast<std::int32_t>(v.as_float());
    if (v.is_double()) return static_cast<std::int32_t>(v.as_double());
    return 0;  // null / unboxing handled by the VM before host calls
}

inline std::int64_t as_long(const Value& v) {
    if (v.is_long()) return v.as_long();
    if (v.is_int()) return v.as_int();
    if (v.is_float()) return static_cast<std::int64_t>(v.as_float());
    if (v.is_double()) return static_cast<std::int64_t>(v.as_double());
    return 0;
}

inline float as_float(const Value& v) {
    if (v.is_float()) return v.as_float();
    if (v.is_double()) return static_cast<float>(v.as_double());
    if (v.is_long()) return static_cast<float>(v.as_long());
    if (v.is_int()) return static_cast<float>(v.as_int());
    return 0;
}

inline double as_double(const Value& v) {
    if (v.is_double()) return v.as_double();
    if (v.is_float()) return v.as_float();
    if (v.is_long()) return static_cast<double>(v.as_long());
    if (v.is_int()) return v.as_int();
    return 0;
}

}  // namespace microemu::interp
