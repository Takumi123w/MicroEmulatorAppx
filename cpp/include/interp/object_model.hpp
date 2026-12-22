// Heap object types for the interpreter. Ports the value shapes used by uwp-template/Interp
// (JObject, JClassObj, JThrowable, Uninit, JLambda, and the C# primitive/object arrays).
#pragma once

#include <cstdint>
#include <map>
#include <memory>
#include <optional>
#include <string>
#include <utility>
#include <vector>

#include "interp/class_model.hpp"
#include "interp/value.hpp"

namespace microemu::interp {

class Vm;

// An interpreted object. Declared fields live in field_slots (laid out by JClass::ensure_field_slots);
// anything not in the slot map falls back to the dynamic fields map, as in the C#.
class JObject final : public std::enable_shared_from_this<JObject>, public Object {
public:
    explicit JObject(std::shared_ptr<JClass> cls);

    const char* java_class_name() const noexcept override;

    // Field access used by library code. A non-negative slot_index addresses field_slots directly;
    // otherwise the scoped key, then the fallback key, then the bare name are tried in fields.
    Value get_field(const std::string& scoped_key, const std::string& fallback_key, int slot_index,
                    const std::string& name);
    void set_field(const std::string& key, const Value& v, int slot_index);

    std::shared_ptr<JClass> cls;
    std::vector<Value> field_slots;
    std::map<std::string, Value> fields;
    // Sticky one-entry memo for the last dynamic field read (JObject.LastField in C#).
    std::pair<std::string, Value> last_field;
    // The library (javax.microedition) part of the object, when the class extends a library class.
    Ref host;
    // Internal name of the library class that `host` implements, when there is one.
    std::string host_class;
};

// Java arrays. Booleans and bytes share ByteArray, as in the C# (byte[] for Z and B).
template <typename T>
class PrimArray final : public Object {
public:
    explicit PrimArray(std::size_t n) : data(n) {}
    std::vector<T> data;
};
using ByteArray = PrimArray<std::int8_t>;
using CharArray = PrimArray<std::uint16_t>;
using ShortArray = PrimArray<std::int16_t>;
using IntArray = PrimArray<std::int32_t>;
using LongArray = PrimArray<std::int64_t>;
using FloatArray = PrimArray<float>;
using DoubleArray = PrimArray<double>;

// Reference arrays hold Values (references, or null).
class RefArray final : public Object {
public:
    explicit RefArray(std::size_t n) : data(n) {}
    std::vector<Value> data;
};

// java.lang.Class instance. One object per class name (see of()), so == works as in Java.
class ClassObj final : public Object {
public:
    static std::shared_ptr<ClassObj> of(const std::string& internal_name, bool is_interface = false);

    const std::string name;  // internal form, e.g. "java/lang/String"
    const bool is_interface;

    std::string dotted_name() const;

private:
    ClassObj(std::string n, bool iface) : name(std::move(n)), is_interface(iface) {}
};

// A library exception object (created by the VM or by host code).
class JThrowable final : public Object {
public:
    JThrowable(std::string class_name, std::optional<std::string> message, Ref cause = nullptr)
        : class_name(std::move(class_name)), message(std::move(message)), cause(std::move(cause)) {}

    std::string class_name;
    std::optional<std::string> message;
    Ref cause;
};

// `new X` of a library class, replaced by the real host object when its <init> runs.
class Uninit final : public Object {
public:
    explicit Uninit(std::string cls) : cls(std::move(cls)) {}
    std::string cls;
};

// A lambda created by invokedynamic (LambdaMetafactory). Calls go back through the VM.
class JLambda final : public Object {
public:
    std::string interface_name;
    std::string sam_name;
    std::string sam_desc;
    int ref_kind = 0;
    std::string target_owner;
    std::string target_name;
    std::string target_desc;
    std::vector<Value> captured;

    Value invoke(Vm& vm, const std::vector<Value>& call_args) const;
};

}  // namespace microemu::interp
