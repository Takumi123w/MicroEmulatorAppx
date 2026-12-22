// Java exception travelling through the interpreter or raised by host code. Port of JavaThrow in
// uwp-template/Interp/Vm.cs. The thrown object is a Ref: a JThrowable for library exceptions, or an
// interpreted JObject for exceptions the MIDlet defines.
#pragma once

#include <optional>
#include <stdexcept>
#include <string>
#include <vector>

#include "interp/object_model.hpp"
#include "interp/value.hpp"

namespace microemu::interp {

class JavaThrow : public std::runtime_error {
public:
    // Thrown object (JThrowable or JObject).
    explicit JavaThrow(Ref obj);

    // Convenience for library code: creates a JThrowable with the given internal class name.
    JavaThrow(std::string class_name, std::optional<std::string> message);
    // Library form: the cause is a Value (a reference, or null).
    JavaThrow(std::string class_name, std::optional<std::string> message, const Value& cause);

    const Ref& object() const noexcept { return obj_; }

    // Internal class name of the thrown object, e.g. "java/lang/ArithmeticException".
    std::string class_name() const;
    // Message of a JThrowable, if any.
    std::optional<std::string> message() const;
    // what() plus one line per collected Java frame.
    std::string to_string() const;

    // Java frames collected while unwinding (capped at 32), and an optional detail dump.
    std::vector<std::string> java_frames;
    std::string detail;
    void add_frame(std::string frame);

private:
    static std::string describe(const Ref& obj);
    Ref obj_;
};

}  // namespace microemu::interp
