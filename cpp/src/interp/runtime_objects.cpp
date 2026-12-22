#include "interp/runtime_objects.hpp"

#include <cstring>
#include <functional>
#include <mutex>

#include "interp/java_format.hpp"
#include "interp/libraries.hpp"

namespace microemu::interp {

std::shared_ptr<JClassObj> JClassObj::of(const std::string& internal_name, bool is_interface) {
    static std::mutex mutex;
    static std::unordered_map<std::string, std::shared_ptr<JClassObj>> interned;
    std::lock_guard<std::mutex> lock(mutex);
    auto it = interned.find(internal_name);
    if (it != interned.end()) return it->second;
    auto obj = std::shared_ptr<JClassObj>(new JClassObj(internal_name, is_interface));
    interned.emplace(internal_name, obj);
    return obj;
}

std::string JClassObj::dotted_name() const {
    std::string s = name;
    for (char& c : s) {
        if (c == '/') c = '.';
    }
    return s;
}

std::size_t value_hash(const Value& v) {
    if (v.is_ref()) {
        if (auto* s = dynamic_cast<StringObj*>(v.as_ref().get())) {
            return static_cast<std::size_t>(java_format::string_hash(s->value));
        }
        if (auto* b = dynamic_cast<JBoxedObj*>(v.as_ref().get())) {
            return static_cast<std::size_t>(static_cast<std::uint32_t>(b->value())) ^
                   std::hash<std::string>{}(b->kind());
        }
        if (auto* d = dynamic_cast<JDateObj*>(v.as_ref().get())) {
            auto x = static_cast<std::uint64_t>(d->time_millis);
            return static_cast<std::size_t>(x ^ (x >> 32));
        }
        return std::hash<const void*>{}(v.as_ref().get());
    }
    if (v.is_int()) return static_cast<std::size_t>(static_cast<std::uint32_t>(v.as_int()));
    if (v.is_long()) {
        auto x = static_cast<std::uint64_t>(v.as_long());
        return static_cast<std::size_t>(x ^ (x >> 32));
    }
    if (v.is_float()) {
        std::uint32_t bits = 0;
        float f = v.as_float();
        std::memcpy(&bits, &f, sizeof(bits));
        return bits;
    }
    if (v.is_double()) {
        std::uint64_t bits = 0;
        double d = v.as_double();
        std::memcpy(&bits, &d, sizeof(bits));
        return static_cast<std::size_t>(bits ^ (bits >> 32));
    }
    return 0;
}

bool value_equal(const Value& a, const Value& b) {
    if (a.is_null() || b.is_null()) return a.is_null() && b.is_null();
    if (a.is_ref() || b.is_ref()) {
        if (!a.is_ref() || !b.is_ref()) return false;
        if (a.as_ref() == b.as_ref()) return true;
        auto* sa = dynamic_cast<StringObj*>(a.as_ref().get());
        auto* sb = dynamic_cast<StringObj*>(b.as_ref().get());
        if (sa && sb) return sa->value == sb->value;
        auto* ba = dynamic_cast<JBoxedObj*>(a.as_ref().get());
        auto* bb = dynamic_cast<JBoxedObj*>(b.as_ref().get());
        if (ba && bb) return ba->kind() == bb->kind() && ba->value() == bb->value();
        auto* da = dynamic_cast<JDateObj*>(a.as_ref().get());
        auto* db = dynamic_cast<JDateObj*>(b.as_ref().get());
        if (da && db) return da->time_millis == db->time_millis;
        return false;
    }
    return a == b;
}

JavaThrow make_java_throw(const Value& ex) {
    if (ex.is_null()) {
        return JavaThrow("java/lang/NullPointerException", std::nullopt, ex);
    }
    if (ex.is_ref()) {
        if (auto* thr = dynamic_cast<JThrowable*>(ex.as_ref().get())) {
            return JavaThrow(thr->class_name, thr->message, ex);
        }
        if (auto* jo = dynamic_cast<JObject*>(ex.as_ref().get())) {
            std::string name = jo->cls ? jo->cls->name : "java/lang/Throwable";
            auto msg = jo->get_field(name + ".detail:Ljava/lang/String;", "detail:Ljava/lang/String;",
                                     -1, "detail");
            std::optional<std::string> text;
            if (msg.is_ref()) {
                if (auto* s = dynamic_cast<StringObj*>(msg.as_ref().get())) {
                    text = java_format::to_utf8(s->value);
                }
            }
            return JavaThrow(name, text, ex);
        }
        if (auto* s = dynamic_cast<StringObj*>(ex.as_ref().get())) {
            return JavaThrow("java/lang/Throwable", java_format::to_utf8(s->value), ex);
        }
        if (auto* ho = dynamic_cast<HostObj*>(ex.as_ref().get())) {
            return JavaThrow(ho->runtime_class, std::nullopt, ex);
        }
    }
    return JavaThrow("java/lang/Throwable", std::nullopt, ex);
}

}  // namespace microemu::interp
