// Checks for the game package (Sprite, TiledLayer, LayerManager), GameCanvas and List.
#include "lcdui/display.hpp"
#include "lcdui/game/layer_manager.hpp"
#include "lcdui/game/sprite.hpp"
#include "lcdui/game/tiled_layer.hpp"
#include "lcdui/game_canvas.hpp"
#include "lcdui/game_action.hpp"
#include "lcdui/list.hpp"

#include <cstdio>
#include <stdexcept>
#include <vector>

using namespace microemu::lcdui;
using namespace microemu::lcdui::game;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAILED %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

namespace {

// A 2-frame sheet, each frame 4x4. Frame 0 is fully opaque, frame 1 is fully transparent.
Image make_sheet() {
    std::vector<std::uint32_t> px(8 * 4, 0);
    for (int y = 0; y < 4; ++y) {
        for (int x = 0; x < 8; ++x) {
            px[static_cast<std::size_t>(y) * 8 + x] = x < 4 ? 0xFF112233u : 0x00000000u;
        }
    }
    return Image(8, 4, std::move(px), false);
}

class TestGame : public GameCanvas {
public:
    TestGame() : GameCanvas(false) {}
    void paint(Graphics& g) override { (void)g; }
    Graphics& surface() { return get_graphics(); }
    void flush() { flush_graphics(); }
};

class PlainList : public List {
public:
    PlainList() : List(u"l", List::EXCLUSIVE) {}
    void paint(Graphics& g) override { List::paint(g); }
};

void test_sprite_frames_and_collision() {
    Image sheet = make_sheet();
    Sprite s(sheet, 4, 4);
    CHECK(s.frame_sequence_length() == 2);
    s.next_frame();
    CHECK(s.frame() == 1);
    s.next_frame();
    CHECK(s.frame() == 0);  // wraps
    s.set_position(0, 0);
    // Rectangle collision with an image placed on top of the sprite.
    Image block = Image::create_mutable(2, 2);
    CHECK(s.collides_with(block, 2, 2, false));
    CHECK(!s.collides_with(block, 10, 10, false));
    // Pixel collision: frame 0 is opaque, so it hits; frame 1 is transparent, so it misses.
    CHECK(s.collides_with(sheet, 0, 0, true));
    s.set_frame(1);
    CHECK(!s.collides_with(sheet, 0, 0, true));
    bool threw = false;
    try {
        s.set_frame(5);
    } catch (const std::out_of_range&) {
        threw = true;
    }
    CHECK(threw);
}

void test_tiled_layer_cells() {
    Image tiles = make_sheet();  // two 4x4 tiles
    TiledLayer t(3, 2, tiles, 4, 4);
    CHECK(t.columns() == 3 && t.rows() == 2);
    CHECK(t.get_cell(0, 0) == 0);
    t.set_cell(1, 0, 1);
    CHECK(t.get_cell(1, 0) == 1);
    CHECK(t.opaque_at(4, 0));       // tile 1 is opaque
    CHECK(!t.opaque_at(0, 0));      // empty cell
    int anim = t.create_animated_tile(2);
    CHECK(anim == -1);
    t.set_cell(2, 1, anim);
    CHECK(t.get_cell(2, 1) == anim);
    CHECK(!t.opaque_at(8, 4));      // animated to tile 2, which is transparent
    bool threw = false;
    try {
        t.set_cell(9, 0, 0);
    } catch (const std::out_of_range&) {
        threw = true;
    }
    CHECK(threw);
}

void test_layer_manager_paints_visible_layers() {
    Image tiles = make_sheet();
    TiledLayer t(2, 1, tiles, 4, 4);
    t.set_cell(0, 0, 1);
    Sprite s(tiles, 4, 4);
    LayerManager mgr;
    mgr.append(s);
    mgr.append(t);
    CHECK(mgr.size() == 2);
    CHECK(&mgr.get_layer_at(1) == &t);
    s.set_visible(false);

    std::vector<std::uint32_t> buf(16 * 16, 0xFFFFFFFFu);
    Graphics g(buf.data(), 16, 16);
    mgr.set_view_window(0, 0, 16, 16);
    mgr.paint(g, 0, 0);
    CHECK(buf[0] == 0xFF112233u);   // the tile at (0,0) was painted
    CHECK(buf[8] == 0xFFFFFFFFu);   // the empty cell next to it was not
}

void test_game_canvas_key_states_latch() {
    TestGame c;
    c.set_key_state(GameAction::KEY_NUM2, true);   // UP
    int states = c.get_key_states();
    CHECK((states & GameCanvas::UP_PRESSED) != 0);
    c.set_key_state(GameAction::KEY_NUM2, false);
    // A key pressed and released between calls is still reported once.
    c.set_key_state(GameAction::KEY_NUM8, true);
    c.set_key_state(GameAction::KEY_NUM8, false);
    states = c.get_key_states();
    CHECK((states & GameCanvas::DOWN_PRESSED) != 0);
    states = c.get_key_states();
    CHECK((states & GameCanvas::DOWN_PRESSED) == 0);
}

void test_game_canvas_flush_shows_back_buffer() {
    TestGame c;
    c.surface().set_argb_color(0xFF00FF00u);
    c.surface().fill_rect(0, 0, 4, 4);
    c.flush();
    const std::uint32_t* front = c.front_buffer_pixels();
    CHECK(front != nullptr);
    if (front != nullptr) CHECK(front[0] == 0xFF00FF00u);
}

void test_list_selection() {
    PlainList l;
    l.append(u"a", nullptr);
    l.append(u"b", nullptr);
    l.set_selected_index(0, true);
    l.set_selected_index(1, true);
    CHECK(!l.is_selected(0) && l.is_selected(1));
    CHECK(l.selected_index() == 1);
    CHECK(l.handle_key(GameAction::KEY_NUM8));     // DOWN, moves focus
    CHECK(l.handle_key(GameAction::KEY_NUM5));     // FIRE selects item 1 (already selected)
    CHECK(l.selected_index() == 1);
}

}  // namespace

int main() {
    test_sprite_frames_and_collision();
    test_tiled_layer_cells();
    test_layer_manager_paints_visible_layers();
    test_game_canvas_key_states_latch();
    test_game_canvas_flush_shows_back_buffer();
    test_list_selection();
    if (failures == 0) std::puts("lcdui game checks passed");
    return failures == 0 ? 0 : 1;
}
