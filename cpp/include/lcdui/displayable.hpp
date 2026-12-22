// Port of uwp-template/Lcdui/Displayable.cs: size, title, ticker, commands, soft keys and the
// command menu. Screen (Form, List, TextBox, Alert) and Canvas derive from it.
//
// Layout: paint() draws the content with the origin at content_top() (below the title bar and the
// ticker strip), clipped to width() x height(). paint_decorations() draws the title, ticker, soft
// keys and command menu in screen coordinates on top of the content.
#pragma once

#include <cstdint>
#include <memory>
#include <string>
#include <vector>

#include "lcdui/command.hpp"
#include "lcdui/font.hpp"
#include "lcdui/graphics.hpp"
#include "lcdui/ticker.hpp"

namespace microemu::lcdui {

class Display;

class Displayable {
public:
    // Set by the host: usable screen size, in pixels.
    static int screen_width;
    static int screen_height;

    // Height of the soft key bar drawn at the bottom when there are commands.
    static constexpr int SOFT_KEY_BAR_PX = 18;

    virtual ~Displayable() = default;

    const std::u16string& title() const noexcept { return title_; }
    void set_title(std::u16string title);

    bool is_full_screen_mode() const noexcept { return full_screen_mode_; }

    int width() const noexcept { return screen_width; }
    int height() const;

    bool is_shown() const noexcept;

    Ticker* ticker() const noexcept { return ticker_.get(); }
    void set_ticker(std::unique_ptr<Ticker> ticker);

    void add_command(const Command& cmd);
    void remove_command(const Command& cmd);
    void set_command_listener(CommandListener* listener) noexcept { listener_ = listener; }

    const std::vector<const Command*>& commands() const noexcept { return commands_; }
    CommandListener* command_listener() const noexcept { return listener_; }

    void repaint();

    // Key input for screens that are not Canvases. Returns true when the key was used.
    virtual bool handle_key(int key_code) { (void)key_code; return false; }

    // Pointer input for screens that are not Canvases (content coordinates, origin at content_top).
    virtual void on_pointer_pressed(int x, int y) { (void)x; (void)y; }
    virtual void on_pointer_dragged(int x, int y) { (void)x; (void)y; }
    virtual void on_pointer_released(int x, int y) { (void)x; (void)y; }

    // Called from Display::tick with the milliseconds since the last tick.
    virtual void on_tick(long long ms) { (void)ms; }

    // Draws the content. The origin is content_top(); the clip is width() x height().
    virtual void paint(Graphics& g) = 0;
    // Returns false when the content is not ready and the frame must be painted again later.
    virtual bool try_paint(Graphics& g) { paint(g); return true; }

    // Front buffer for GameCanvas-style screens: the last flushed ARGB frame, or null when this
    // screen paints itself. Display copies it into the output frame.
    virtual const std::uint32_t* front_buffer_pixels() const { return nullptr; }
    // Key state for GameCanvas.getKeyStates; no-op for other screens.
    virtual void set_key_state(int key_code, bool pressed) { (void)key_code; (void)pressed; }

    // Chrome handling: soft keys and the command menu. Returns true when the key was used.
    bool handle_command_key(int key_code);

    // Hit handling of the chrome (title, ticker, soft keys, menu) in screen coordinates.
    void handle_pointer_pressed(int x, int y);
    void handle_pointer_dragged(int x, int y);
    void handle_pointer_released(int x, int y);

    void paint_decorations(Graphics& g);

    // Shortens a label until it fits in max pixels.
    static std::u16string fit_label(std::u16string_view label, const Font& font, int max);

    int content_top() const;

    // Commands for the soft keys, most important first.
    virtual std::vector<const Command*> soft_key_commands() const;
    // Delivers a command to the screen's CommandListener.
    virtual void dispatch_command(const Command& c);

    // Hooks for subclasses.
    virtual void show_notify() {}
    virtual void hide_notify() {}
    virtual void size_changed(int w, int h) { (void)w; (void)h; }

    // Driven by Display.
    void show_notify_internal(Display& d);
    void hide_notify_internal();
    Display* current_display() const noexcept { return current_display_; }

    // Text input requests, forwarded to the display. The target is an opaque pointer.
    void request_text_input(void* target);
    void dismiss_text_input();

    // Sorts a copy of the commands by priority, lower value first. Ties keep the insertion order.
    static std::vector<const Command*> sort_by_priority(const std::vector<const Command*>& source);

protected:
    explicit Displayable(std::u16string title) : title_(std::move(title)) {}

    virtual bool shows_title() const { return false; }

    bool full_screen_mode_ = false;

private:
    int title_height() const;
    int ticker_height() const;
    int soft_key_bar_height() const;
    bool soft_key_bar_shown() const;
    void commands_changed();
    void close_menu();
    bool handle_menu_key(int key_code);
    void paint_title(Graphics& g);
    void paint_ticker(Graphics& g);
    void paint_soft_keys(Graphics& g);
    void paint_menu(Graphics& g, int bar_y, const Font& font);

    std::u16string title_;
    std::vector<const Command*> commands_;
    CommandListener* listener_ = nullptr;
    std::unique_ptr<Ticker> ticker_;
    bool menu_open_ = false;
    int menu_focus_ = 0;
    std::vector<const Command*> menu_commands_;
    bool pointer_in_chrome_ = false;
    Display* current_display_ = nullptr;
};

}  // namespace microemu::lcdui
