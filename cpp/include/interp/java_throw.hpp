// Java-level exception travelling through the interpreter. Port of the JavaThrow / JThrowable pair
// in uwp-template/Interp/Vm.cs. The lightweight (class_name, message) constructor is kept for
// library helpers (RMS, JavaFormat); the bytecode engine attaches the thrown object and frames.
#pragma once

#include <optional>
#include <stdexcept>
#include <string>
#include <vector>

#include "interp/value.hpp"

namespace microemu::interp {

class JavaThrow : public std::runtime_error {
public:
    JavaThrow(std::string class_name, std::optional<std::string> message)
        : std::runtime_error(class_name + (message ? ": " + *message : std::string())),
          class_name_(std::move(class_name)),
          message_(std::move(message)) {}

    JavaThrow(std::string class_name, std::optional<std::string> message, Value obj)
        : std::runtime_error(class_name + (message ? ": " + *message : std::string())),
          class_name_(std::move(class_name)),
          message_(std::move(message)),
          obj_(std::move(obj)) {}

    // Internal slash form, e.g. "javax/microedition/rms/InvalidRecordIDException".
    const std::string& class_name() const noexcept { return class_name_; }
    const std::optional<std::string>& message() const noexcept { return message_; }
    const Value& obj() const noexcept { return obj_; }
    void set_obj(Value v) { obj_ = std::move(v); }

    void add_frame(std::string frame) {
        if (frames_.size() < 32) frames_.push_back(std::move(frame));
    }
    const std::vector<std::string>& java_frames() const noexcept { return frames_; }

    const std::string& detail() const noexcept { return detail_; }
    void set_detail(std::string d) { detail_ = std::move(d); }

    std::string to_string() const;

private:
    std::string class_name_;
    std::optional<std::string> message_;
    Value obj_;
    std::vector<std::string> frames_;
    std::string detail_;
};

}  // namespace microemu::interp
