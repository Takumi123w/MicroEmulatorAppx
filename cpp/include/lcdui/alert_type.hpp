// Port of uwp-template/Lcdui/AlertType.cs: javax.microedition.lcdui.AlertType.
// The sound for each type is played through a host hook; without one, play_sound reports
// that no sound was started.
#pragma once

#include <functional>
#include <stdexcept>
#include <string_view>

namespace microemu::lcdui {

class Display;

class AlertType {
public:
    using PlaySoundHook = std::function<bool(const AlertType&, Display&)>;

    static const AlertType INFO;
    static const AlertType WARNING;
    static const AlertType ERROR;
    static const AlertType ALARM;
    static const AlertType CONFIRMATION;

    // Set by the host to play the alert's sound. Returns true when a sound was started.
    static PlaySoundHook& play_sound_hook() {
        static PlaySoundHook hook;
        return hook;
    }

    // Returns true when a sound was started.
    bool play_sound(Display* display) const {
        if (display == nullptr) {
            throw std::invalid_argument("display");
        }
        const auto& hook = play_sound_hook();
        return hook && hook(*this, *display);
    }

    std::string_view name() const noexcept { return name_; }
    std::string_view to_string() const noexcept { return name_; }

private:
    explicit constexpr AlertType(std::string_view name) noexcept : name_(name) {}

    std::string_view name_;
};

inline constexpr AlertType AlertType::INFO{"INFO"};
inline constexpr AlertType AlertType::WARNING{"WARNING"};
inline constexpr AlertType AlertType::ERROR{"ERROR"};
inline constexpr AlertType AlertType::ALARM{"ALARM"};
inline constexpr AlertType AlertType::CONFIRMATION{"CONFIRMATION"};

}  // namespace microemu::lcdui
