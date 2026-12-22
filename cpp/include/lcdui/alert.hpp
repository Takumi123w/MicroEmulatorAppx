// Port of uwp-template/Lcdui/Alert.cs: javax.microedition.lcdui.Alert, a message shown for a while
// and then the next screen. Display::tick moves on after the timeout. A FOREVER alert stays until
// the OK command or FIRE is used, and then the next screen is shown.
#pragma once

#include <cstdint>
#include <string>
#include <vector>

#include "lcdui/alert_type.hpp"
#include "lcdui/image.hpp"
#include "lcdui/command.hpp"
#include "lcdui/screen.hpp"

namespace microemu::lcdui {

class Alert : public Screen {
public:
    static constexpr int FOREVER = -2;
    static constexpr int DEFAULT_TIMEOUT = 3000;

    explicit Alert(std::u16string title);
    Alert(std::u16string title, std::u16string alert_text, Image* alert_image, const AlertType* alert_type);

    // Command used as the OK command of a FOREVER alert. Exposed for tests and the Display.
    static const Command& dismiss_command();

    Image* image() const noexcept { return image_; }
    void set_image(Image* img);

    const std::u16string& text() const noexcept { return text_; }
    void set_text(std::u16string str);

    const AlertType& alert_type() const noexcept { return *type_; }
    void set_alert_type(const AlertType* type);

    // Indicator item shown under the text. The Alert does not own it.
    Item* indicator() const noexcept { return indicator_; }
    void set_indicator(Item* indicator);

    int timeout() const noexcept { return timeout_; }
    void set_timeout(int time);
    static int default_timeout() noexcept { return DEFAULT_TIMEOUT; }

    // Next screen shown after the alert. Set by Display::set_current(Alert&, Displayable&).
    Displayable* next() const noexcept { return next_; }
    void set_next(Displayable* next) noexcept { next_ = next; }

    void reset_timer() noexcept { elapsed_ = 0; }
    // Adds elapsed time and reports whether the timeout has passed.
    bool advance(long long ms);

    bool handle_key(int key_code) override;
    void on_pointer_released(int x, int y) override;
    void paint(Graphics& g) override;

    std::vector<const Command*> soft_key_commands() const override;
    void dispatch_command(const Command& c) override;

private:
    void dismiss();

    std::u16string text_;
    const AlertType* type_ = &AlertType::INFO;
    int timeout_ = DEFAULT_TIMEOUT;
    long long elapsed_ = 0;
    Image* image_ = nullptr;
    Item* indicator_ = nullptr;
    Displayable* next_ = nullptr;
};

}  // namespace microemu::lcdui
