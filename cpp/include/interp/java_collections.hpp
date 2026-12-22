// Port of uwp-template/Interp/JavaCollections.cs: host implementations of java.util collections
// that are not supplied by rt.jar (HashSet, ArrayList, HashMap, Iterator, Enumeration, ThreadLocal).
#pragma once

#include <cstddef>
#include <functional>
#include <string>
#include <unordered_map>
#include <unordered_set>
#include <vector>

#include "interp/runtime_objects.hpp"

namespace microemu::interp {

struct ValueHash {
    std::size_t operator()(const Value& v) const noexcept { return value_hash(v); }
};
struct ValueEqual {
    bool operator()(const Value& a, const Value& b) const noexcept { return value_equal(a, b); }
};

class JHashSetObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/HashSet"; }
    std::unordered_set<Value, ValueHash, ValueEqual> items;
};

class JArrayListObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/ArrayList"; }
    std::vector<Value> items;
};

class JHashMapObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/HashMap"; }
    std::unordered_map<Value, Value, ValueHash, ValueEqual> entries;
};

class JIteratorObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/Iterator"; }
    explicit JIteratorObj(std::vector<Value> values,
                            std::function<void(const Value&)> on_remove = {})
        : items(std::move(values)), on_remove_(std::move(on_remove)) {}
    std::vector<Value> items;
    std::size_t index = 0;
    std::size_t last = static_cast<std::size_t>(-1);
    Value next();
    void remove();

private:
    std::function<void(const Value&)> on_remove_;
};

class JEnumerationObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/Enumeration"; }
    explicit JEnumerationObj(std::vector<Value> values) : items(std::move(values)) {}
    std::vector<Value> items;
    std::size_t index = 0;
    bool has_more_elements() const noexcept { return index < items.size(); }
    Value next_element();
};

class JThreadLocalObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/lang/ThreadLocal"; }
    Value get() const;
    void set(Value v);
    void remove();
};

class JavaCollections {
public:
    // Returns a null Value when cls is not one of the host collection classes.
    static Value new_instance(const std::string& cls, const std::vector<Value>& args);

    // Handles virtual calls on host collection objects. Returns nullptr in `result` when unhandled.
    static bool try_invoke(const Value& recv, const std::string& name, const std::string& desc,
                           const std::vector<Value>& args, Value& result);
};

}  // namespace microemu::interp
