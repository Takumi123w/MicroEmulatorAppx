// Java-level exception raised by the native library layer. Port of the JavaThrow / JThrowable pair
// in uwp-template/Interp/Vm.cs. Only the class name and message are carried for now; the VM port
// will add the thrown object and Java frames.
#pragma once

#include <optional>
#include <stdexcept>
#include <string>

namespace microemu::interp {

class JavaThrow : public std::runtime_error {
public:
    JavaThrow(std::string class_name, std::optional<std::string> message)
        : std::runtime_error(class_name + (message ? ": " + *message : std::string())),
          class_name_(std::move(class_name)),
          message_(std::move(message)) {}

    // Internal slash form, e.g. "javax/microedition/rms/InvalidRecordIDException".
    const std::string& class_name() const noexcept { return class_name_; }
    const std::optional<std::string>& message() const noexcept { return message_; }

private:
    std::string class_name_;
    std::optional<std::string> message_;
};

}  // namespace microemu::interp
