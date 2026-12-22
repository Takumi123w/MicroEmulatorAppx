// Checks for Gauge, ImageItem and CustomItem ports.
#include "lcdui/custom_item.hpp"
#include "lcdui/game_action.hpp"
#include "lcdui/gauge.hpp"
#include "lcdui/image_item.hpp"

#include <cstdio>
#include <stdexcept>

using namespace microemu::lcdui;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAILED %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

template <typename F>
static bool throws_invalid(F f) {
    try {
        f();
    } catch (const std::invalid_argument&) {
        return true;
    }
    return false;
}

namespace {

class CountingCustom : public CustomItem {
public:
    CountingCustom() : CustomItem(u"c") {}
    int paints = 0;
    int pointer_downs = 0;
    int min_content_width() const override { return 40; }
    int min_content_height() const override { return 12; }
    int pref_content_width(int h) const override { (void)h; return 40; }
    int pref_content_height(int w) const override { (void)w; return 20; }
    void paint(Graphics& g, int w, int h) override { (void)g; (void)w; (void)h; ++paints; }
    void pointer_pressed(int x, int y) override { (void)x; (void)y; ++pointer_downs; }
};

void test_gauge_range_and_values() {
    Gauge g(u"vol", true, 10, 4);
    CHECK(g.value() == 4);
    CHECK(g.max_value() == 10);
    g.set_value(10);
    CHECK(g.value() == 10);
    CHECK(throws_invalid([&] { g.set_value(11); }));
    CHECK(throws_invalid([&] { g.set_value(-1); }));
    CHECK(throws_invalid([] { Gauge bad(u"x", false, 0, 0); }));
    // Indefinite gauges take a state value, not a number in range.
    Gauge ind(u"busy", false, Gauge::INDEFINITE, Gauge::CONTINUOUS_IDLE);
    CHECK(ind.max_value() == Gauge::INDEFINITE);
    CHECK(throws_invalid([&] { ind.set_value(99); }));
}

void test_gauge_tap_rounds_half_to_even() {
    // width 12 -> bar_w 10. local_x 6 -> clamped 5 -> 5*10/10 = 5 exactly.
    Gauge g(u"g", true, 10, 0);
    g.handle_tap(6, 0, 12);
    CHECK(g.value() == 5);
    // Round half to even: 0.5 -> 0 and 1.5 -> 2, as C# Math.Round does.
    Gauge half(u"h", true, 1, 0);  // bar_w 10, local_x 6 -> clamped 5 -> 5*1/10 = 0.5 -> 0
    half.handle_tap(6, 0, 12);
    CHECK(half.value() == 0);
    Gauge three(u"t", true, 3, 0);  // clamped 5 -> 5*3/10 = 1.5 -> 2
    three.handle_tap(6, 0, 12);
    CHECK(three.value() == 2);
}

void test_gauge_keys_only_when_interactive() {
    Gauge fixed(u"f", false, 5, 2);
    CHECK(!fixed.handle_key(GameAction::KEY_NUM6));  // RIGHT, but not interactive
    CHECK(fixed.value() == 2);
    Gauge live(u"l", true, 5, 2);
    CHECK(live.handle_key(GameAction::KEY_NUM6));  // RIGHT
    CHECK(live.value() == 3);
    CHECK(live.handle_key(GameAction::KEY_NUM4));  // LEFT
    CHECK(live.value() == 2);
}

void test_image_item_requires_content() {
    CHECK(throws_invalid([] { ImageItem bad(u"", nullptr, 0, u""); }));
    ImageItem alt(u"", nullptr, 0, u"no image");
    CHECK(alt.has_alt_text());
    CHECK(alt.body_height(100) == Font::default_font().height());
}

void test_custom_item_dispatch() {
    CountingCustom c;
    CHECK(c.kind() == Item::Kind::Custom);
    CHECK(c.interactive());
    c.dispatch_pointer_pressed(1, 2);
    CHECK(c.pointer_downs == 1);
    CHECK(c.body_height(100) == 20);  // max(pref 20, min 12)
}

}  // namespace

int main() {
    test_gauge_range_and_values();
    test_gauge_tap_rounds_half_to_even();
    test_gauge_keys_only_when_interactive();
    test_image_item_requires_content();
    test_custom_item_dispatch();
    if (failures == 0) std::puts("lcdui items checks passed");
    return failures == 0 ? 0 : 1;
}
