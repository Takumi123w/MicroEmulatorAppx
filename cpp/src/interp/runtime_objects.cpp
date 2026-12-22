#include "interp/runtime_objects.hpp"

#include <cstring>
#include <functional>
#include <mutex>

#include "interp/java_format.hpp"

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
