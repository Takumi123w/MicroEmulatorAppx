#include "lcdui/alert.hpp"

#include <stdexcept>

#include "lcdui/display.hpp"
#include "lcdui/game_action.hpp"
#include "lcdui/item.hpp"
#include "lcdui/text_layout.hpp"

namespace microemu::lcdui {

namespace {
constexpr int PADDING = 6;
constexpr std::uint32_t kBlack = 0xFF000000u;
}  // namespace

Alert::Alert(std::u16string title) : Screen(std::move(title)) {}

Alert::Alert(std::u16string title, std::u16string alert_text, Image* alert_image, const AlertType* alert_type)
    : Screen(std::move(title)), text_(std::move(alert_text)), image_(alert_image) {
    if (alert_type != nullptr) type_ = alert_type;
}

const Command& Alert::dismiss_command() {
    static const Command cmd(u"OK", Command::OK, 0);
    return cmd;
}

void Alert::set_image(Image* img) {
    image_ = img;
    repaint();
}

void Alert::set_text(std::u16string str) {
    text_ = std::move(str);
    repaint();
}

void Alert::set_alert_type(const AlertType* type) {
    type_ = type != nullptr ? type : &AlertType::INFO;
    repaint();
}

void Alert::set_indicator(Item* indicator) {
    if (indicator_ != nullptr) indicator_->set_host(nullptr);
    indicator_ = indicator;
    if (indicator_ != nullptr) indicator_->set_host(this);
    repaint();
}

void Alert::set_timeout(int time) {
    if (time != FOREVER && time <= 0) throw std::invalid_argument("timeout must be positive or FOREVER");
    timeout_ = time;
}

bool Alert::advance(long long ms) {
    if (timeout_ == FOREVER) return false;
    elapsed_ += ms;
    return elapsed_ >= timeout_;
}

std::vector<const Command*> Alert::soft_key_commands() const {
    std::vector<const Command*> cmds = Displayable::soft_key_commands();
    if (cmds.empty() && timeout_ == FOREVER) cmds.push_back(&dismiss_command());
    return cmds;
}

void Alert::dispatch_command(const Command& c) {
    if (&c == &dismiss_command()) {
        dismiss();
        return;
    }
    Displayable::dispatch_command(c);
}

bool Alert::handle_key(int key_code) {
    if (timeout_ != FOREVER || GameAction::FromKeyCode(key_code) != GameAction::FIRE) return false;
    dismiss();
    return true;
}

void Alert::on_pointer_released(int x, int y) {
    (void)x;
    (void)y;
    if (timeout_ == FOREVER) dismiss();
}

void Alert::dismiss() {
    if (next_ != nullptr && current_display() != nullptr) current_display()->set_current(next_);
}

void Alert::paint(Graphics& g) {
    const Font& body = Font::default_font();
    int y = PADDING;
    if (image_ != nullptr) {
        g.draw_image(*image_, width() / 2, y, Graphics::HCENTER | Graphics::TOP);
        y += image_->height() + PADDING;
    }
    g.set_font(body);
    g.set_argb_color(kBlack);
    for (const std::u16string& line : wrap_text(text_, body, width() - 2 * PADDING)) {
        g.draw_string(line, PADDING, y, Graphics::LEFT | Graphics::TOP);
        y += body.height();
    }
    if (indicator_ != nullptr) {
        y += PADDING;
        indicator_->paint_at(g, y, width() - 2 * PADDING, false);
    }
}

}  // namespace microemu::lcdui
