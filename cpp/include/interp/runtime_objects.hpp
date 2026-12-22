// Heap object types used by the C++ interpreter. Replaces the C# JObject, Uninit,
// JClassObj, JThrowable, JLambda and typed C# arrays with one tagged Value/Object graph.
#pragma once

#include <cstddef>
#include <cstdint>
#include <functional>
#include <map>
#include <memory>
#include <mutex>
#include <optional>
#include <string>
#include <typeinfo>
#include <unordered_map>
#include <utility>
#include <vector>

#include "interp/class_model.hpp"
#include "interp/java_throw.hpp"
#include "interp/value.hpp"

namespace microemu::interp {

// A Java array. Primitive components are stored directly in Value's primitive alternatives so
// bytecode array loads/stores never allocate. Reference arrays use Ref (or monostate for null).
class ArrayObj final : public Object {
public:
    ArrayObj(char comp, std::size_t length, Value fill = Value::null())
        : component(comp), elements(length, std::move(fill)) {}

    std::size_t length() const noexcept { return elements.size(); }
    const char* java_class_name() const noexcept override { return "[?"; }

    char component;
    std::vector<Value> elements;
};

// An interpreted instance of a JClass. Instance fields are addressed by flat slot indices built
// by JClass::ensure_field_slots(), with a map fallback for fields found at runtime.
class JObject final : public std::enable_shared_from_this<JObject>, public Object {
public:
    explicit JObject(std::shared_ptr<JClass> cls);

    Value get_field(const std::string& scoped_key, const std::string& fallback_key,
                    int slot_index, const std::string& name);
    void set_field(const std::string& key, const Value& v, int slot_index);

    const char* java_class_name() const noexcept override;

    std::shared_ptr<JClass> cls;
    std::vector<Value> slots;
    std::map<std::string, Value> fields;
    // Sticky one-entry memo for the last field accessed (matches JObject.LastField in C#).
    std::pair<std::string, Value> last_field;
    // Optional host peer for interpreted classes that extend a library/javax class.
    std::shared_ptr<void> host;
    std::string host_class;
};

// `new X` of a library class before its <init> runs. Replaced by the constructed host object.
class UninitObj final : public Object {
public:
    explicit UninitObj(std::string cls) : class_name(std::move(cls)) {}
    const char* java_class_name() const noexcept override { return class_name.c_str(); }
    std::string class_name;
};

// Interned java.lang.Class instance (one per internal class name).
class JClassObj final : public Object {
public:
    static std::shared_ptr<JClassObj> of(const std::string& internal_name, bool is_interface = false);

    const char* java_class_name() const noexcept override { return "java/lang/Class"; }

    std::string name;
    bool is_interface;

    std::string dotted_name() const;

private:
    JClassObj(std::string n, bool iface) : name(std::move(n)), is_interface(iface) {}
};

// java.lang.Throwable object used for host-created exceptions. Interpreted throwables are JObject.
class JThrowableObj final : public Object {
public:
    JThrowableObj(std::string name, std::optional<std::string> msg, Value cause = Value::null())
        : class_name(std::move(name)), message(std::move(msg)), cause(std::move(cause)) {}

    const char* java_class_name() const noexcept override { return class_name.c_str(); }

    std::string class_name;
    std::optional<std::string> message;
    Value cause;
};

// Type-erased host (library) object. `payload` points to the native C++ implementation.
class HostObj final : public Object {
public:
    using CastFn = std::function<void*(const std::type_info&)>;

    HostObj(std::string runtime_class, std::shared_ptr<void> payload, CastFn cast = {})
        : runtime_class(std::move(runtime_class)), payload(std::move(payload)), cast_(std::move(cast)) {}

    template <typename T>
    T* as() const noexcept {
        return cast_ ? static_cast<T*>(cast_(typeid(T))) : static_cast<T*>(payload.get());
    }

    const char* java_class_name() const noexcept override { return runtime_class.c_str(); }

    std::string runtime_class;
    std::shared_ptr<void> payload;

private:
    CastFn cast_;
};

// java.util.Date (time in milliseconds since the Unix epoch).
class JDateObj final : public Object {
public:
    explicit JDateObj(std::int64_t ms = 0) : time_millis(ms) {}
    const char* java_class_name() const noexcept override { return "java/util/Date"; }
    std::int64_t time_millis;
};

// java.lang.invoke lambda created by invokedynamic (LambdaMetafactory).
class JLambda final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/lang/invoke/Lambda"; }

    std::string sam_name;
    std::string sam_desc;
    Value receiver;
    std::string target_owner;
    std::string target_name;
    std::string target_desc;
    std::vector<Value> captured;
};

// Helpers for java.lang.String values (null returns an empty u16string).
inline std::u16string jstring_value(const Value& v) {
    if (v.is_ref()) {
        if (auto* s = dynamic_cast<StringObj*>(v.as_ref().get())) return s->value;
    }
    return {};
}
inline Value make_jstring(std::u16string s) {
    return Value(std::make_shared<StringObj>(std::move(s)));
}

// Java equality and hashCode semantics for Value keys used by HashMap / HashSet.
std::size_t value_hash(const Value& v);
bool value_equal(const Value& a, const Value& b);

// Turns any host value into the JavaThrow used by the bytecode engine.
JavaThrow make_java_throw(const Value& ex);

}  // namespace microemu::interp
