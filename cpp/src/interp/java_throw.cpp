#include "interp/java_throw.hpp"

namespace microemu::interp {

namespace {
std::string dotted(std::string s) {
    for (char& c : s) {
        if (c == '/') c = '.';
    }
    return s;
}
}  // namespace

JavaThrow::JavaThrow(std::string class_name, std::optional<std::string> message, const Value& cause)
    : JavaThrow(std::make_shared<JThrowable>(std::move(class_name), std::move(message),
                                             cause.is_ref() ? cause.as_ref() : Ref())) {}

std::string JavaThrow::to_string() const {
    std::string out = what();
    out += '\n';
    for (const auto& fr : java_frames) out += "  at " + fr + '\n';
    return out;
}

JavaThrow::JavaThrow(Ref obj) : std::runtime_error(describe(obj)), obj_(std::move(obj)) {}

JavaThrow::JavaThrow(std::string class_name, std::optional<std::string> message)
    : JavaThrow(Ref(std::make_shared<JThrowable>(std::move(class_name), std::move(message)))) {}

std::string JavaThrow::describe(const Ref& obj) {
    if (auto* t = dynamic_cast<const JThrowable*>(obj.get())) {
        return dotted(t->class_name) + (t->message ? ": " + *t->message : std::string());
    }
    if (auto* o = dynamic_cast<const JObject*>(obj.get())) {
        return o->cls ? dotted(o->cls->name) : std::string("null");
    }
    return obj ? "<object>" : "null";
}

std::string JavaThrow::class_name() const {
    if (auto* t = dynamic_cast<const JThrowable*>(obj_.get())) return t->class_name;
    if (auto* o = dynamic_cast<const JObject*>(obj_.get())) return o->cls ? o->cls->name : std::string();
    return std::string();
}

std::optional<std::string> JavaThrow::message() const {
    if (auto* t = dynamic_cast<const JThrowable*>(obj_.get())) return t->message;
    return std::nullopt;
}

void JavaThrow::add_frame(std::string frame) {
    if (java_frames.size() < 32) java_frames.push_back(std::move(frame));
}

}  // namespace microemu::interp
