// Behavioural checks for the Lcdui core ports (Displayable, Item, Form, Alert, Display, Ticker).
// Expected values follow the C# implementation with the BlockFontRenderer metrics:
// system medium font is 16px high and 8px per character.
#include "lcdui/alert.hpp"
#include "lcdui/command.hpp"
#include "lcdui/display.hpp"
#include "lcdui/font.hpp"
#include "lcdui/form.hpp"
#include "lcdui/game_action.hpp"
#include "lcdui/item.hpp"
#include "lcdui/text_layout.hpp"
#include "lcdui/ticker.hpp"

#include <cstdio>
#include <memory>
#include <string>
#include <vector>

using namespace microemu::lcdui;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAILED %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

namespace {

class PlainScreen : public Screen {
public:
    explicit PlainScreen(std::u16string title) : Screen(std::move(title)) {}
    void paint(Graphics& g) override { (void)g; }
};

class RecordingListener : public CommandListener {
public:
    std::vector<std::u16string> seen;
    void command_action(const Command& command, Displayable& displayable) override {
        (void)displayable;
        seen.push_back(command.label());
    }
};

void test_wrap() {
    const Font& f = Font::get_font(Font::FACE_SYSTEM, Font::STYLE_PLAIN, Font::SIZE_MEDIUM);
    // Expected output is what the C# TextLayout.Wrap produces (checked against a line-by-line
    // transcription of it). NOTE: the C# loses the last space after a break, so it splits
    // "world" mid-word and keeps a leading space: 'hello', ' worl', 'd foo'. The port keeps that
    // behaviour; fixing it is a separate change.
    auto lines = wrap_text(u"hello world foo", f, 40);
    CHECK(lines.size() == 3);
    if (lines.size() == 3) {
        CHECK(lines[0] == u"hello");
        CHECK(lines[1] == u" worl");
        CHECK(lines[2] == u"d foo");
    }
    // Long word with no space is split by character.
    auto split = wrap_text(u"abcdefghij", f, 40);
    CHECK(split.size() == 2);
    if (split.size() == 2) {
        CHECK(split[0] == u"abcde");
        CHECK(split[1] == u"fghij");
    }
    // Newlines start a new line, carriage returns are dropped, empty text gives no lines.
    CHECK(wrap_text(u"a\r\nb", f, 200).size() == 2);
    CHECK(wrap_text(u"", f, 200).empty());
}

void test_command_priority_and_soft_keys() {
    // Soft keys sort by priority, lower value first, ties in insertion order.
    Command ok(u"OK", Command::OK, 2);
    Command back(u"Back", Command::BACK, 1);
    Command help(u"Help", Command::HELP, 2);
    PlainScreen screen(u"t");
    screen.add_command(ok);
    screen.add_command(back);
    screen.add_command(help);
    auto sorted = screen.soft_key_commands();
    CHECK(sorted.size() == 3);
    if (sorted.size() == 3) {
        CHECK(sorted[0] == &back);
        CHECK(sorted[1] == &ok);
        CHECK(sorted[2] == &help);
    }

    RecordingListener listener;
    screen.set_command_listener(&listener);
    CHECK(screen.handle_command_key(GameAction::CODE_SOFT1));
    CHECK(listener.seen.size() == 1 && listener.seen[0] == u"Back");
    CHECK(screen.handle_command_key(GameAction::CODE_SOFT2));  // 3 commands opens the menu
    CHECK(listener.seen.size() == 1);
}

void test_ticker_advance() {
    Ticker t(u"ab");
    int period = t.period();
    CHECK(period == 2 * 8 + Ticker::GAP);
    t.advance(5);
    CHECK(t.offset() == 5);
    t.advance(period);
    CHECK(t.offset() == 5);  // wraps around the period
}

void test_display_paints_title() {
    Display display;
    PlainScreen form(u"Hello");
    display.set_current(&form);
    display.render();
    CHECK(display.frame().size() ==
          static_cast<std::size_t>(Displayable::screen_width) * static_cast<std::size_t>(Displayable::screen_height));
    // The title bar covers the top row of the screen with the title colour.
    CHECK(display.frame()[0] == 0xFF1E4D8Cu);
    CHECK(form.is_shown());
}

void test_alert_timeout_moves_to_next() {
    Display display;
    PlainScreen next(u"next");
    Alert alert(u"Done", u"message", nullptr, &AlertType::INFO);
    alert.set_timeout(1000);
    display.set_current(alert, next);
    CHECK(display.current() == &alert);
    display.tick(500);
    CHECK(display.current() == &alert);
    display.tick(600);
    CHECK(display.current() == &next);
}

void test_alert_forever_needs_dismiss() {
    Display display;
    PlainScreen next(u"next");
    Alert alert(u"Warn", u"stay", nullptr, &AlertType::WARNING);
    alert.set_timeout(Alert::FOREVER);
    display.set_current(alert, next);
    display.tick(100000);
    CHECK(display.current() == &alert);
    display.key_pressed(GameAction::KEY_NUM5);  // FIRE dismisses a FOREVER alert
    CHECK(display.current() == &next);
}

void test_call_serially_runs_in_order() {
    Display display;
    std::vector<int> order;
    display.call_serially([&] { order.push_back(1); });
    display.call_serially([&] { order.push_back(2); });
    display.tick(0);
    CHECK(order.size() == 2 && order[0] == 1 && order[1] == 2);
}

void test_form_append_and_lookup() {
    Form form(u"f");
    CHECK(form.size() == 0);
    StringItem a(u"", u"first");
    StringItem b(u"", u"second");
    CHECK(form.append(a) == 0);
    CHECK(form.append(b) == 1);
    CHECK(form.size() == 2);
    CHECK(&form.get(1) == &b);
    bool threw = false;
    try {
        form.get(5);
    } catch (const std::out_of_range&) {
        threw = true;
    }
    CHECK(threw);
    form.delete_all();
    CHECK(form.size() == 0);
    CHECK(a.owner() == nullptr);
}

}  // namespace

int main() {
    // These expectations were computed against fixed block-cell metrics, so pin the block renderer.
    // Glyph metrics are covered by glyph_font_test.
    microemu::lcdui::Font::set_renderer(std::make_shared<microemu::lcdui::BlockFontRenderer>());
    test_wrap();
    test_command_priority_and_soft_keys();
    test_ticker_advance();
    test_display_paints_title();
    test_alert_timeout_moves_to_next();
    test_alert_forever_needs_dismiss();
    test_call_serially_runs_in_order();
    test_form_append_and_lookup();
    if (failures == 0) std::puts("lcdui core checks passed");
    return failures == 0 ? 0 : 1;
}
