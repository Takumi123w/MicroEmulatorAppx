// Port of uwp-template/Interp/Javax.cs: bridges interpreted javax.microedition.* calls into the
// native C++ lcdui, media, rms and io implementations.
#include "interp/javax.hpp"

#include <unordered_set>
#include <algorithm>
#include <cctype>
#include <cstring>
#include <map>
#include <memory>
#include <optional>
#include <string>
#include <type_traits>
#include <vector>

#include "interp/class_table.hpp"

#include "interp/java_format.hpp"
#include "interp/java_throw.hpp"
#include "interp/libraries.hpp"
#include "interp/object_model.hpp"
#include "interp/rms.hpp"
#include "interp/vm.hpp"
#include "lcdui/alert.hpp"
#include "lcdui/alert_type.hpp"
#include "lcdui/canvas.hpp"
#include "lcdui/choice_group.hpp"
#include "lcdui/command.hpp"
#include "lcdui/custom_item.hpp"
#include "lcdui/date_field.hpp"
#include "lcdui/display.hpp"
#include "lcdui/displayable.hpp"
#include "lcdui/font.hpp"
#include "lcdui/form.hpp"
#include "lcdui/game/layer.hpp"
#include "lcdui/game/layer_manager.hpp"
#include "lcdui/game/sprite.hpp"
#include "lcdui/game/tiled_layer.hpp"
#include "lcdui/image_item.hpp"
#include "lcdui/game_canvas.hpp"
#include "lcdui/gauge.hpp"
#include "lcdui/graphics.hpp"
#include "lcdui/image.hpp"
#include "lcdui/item.hpp"
#include "lcdui/list.hpp"
#include "lcdui/spacer.hpp"
#include "lcdui/text_box.hpp"
#include "lcdui/text_field.hpp"
#include "lcdui/ticker.hpp"

namespace microemu::interp {

namespace {

using namespace microemu::lcdui;
using namespace microemu::lcdui::game;

struct JGraphicsHost {
    Graphics* ptr = nullptr;
    std::shared_ptr<void> keepalive;
    std::weak_ptr<void> guard;
    std::shared_ptr<bool> invalidated;

    Graphics* resolve() const {
        if (!ptr) return nullptr;
        if (invalidated && *invalidated) return nullptr;
        if (!keepalive && guard.expired()) return nullptr;
        return ptr;
    }
};

struct PaintGraphicsScope {
    std::shared_ptr<bool> invalidated;
    ~PaintGraphicsScope() {
        if (invalidated) *invalidated = true;
    }
};

std::shared_ptr<JGraphicsHost> make_graphics_host(Graphics& g, std::shared_ptr<void> owner = {}) {
    auto h = std::make_shared<JGraphicsHost>();
    h->ptr = &g;
    h->keepalive = std::move(owner);
    return h;
}

std::shared_ptr<JGraphicsHost> make_guarded_graphics_host(Graphics& g, const std::weak_ptr<void>& guard,
                                                            std::shared_ptr<bool> invalidated = {}) {
    auto h = std::make_shared<JGraphicsHost>();
    h->ptr = &g;
    h->guard = guard;
    h->invalidated = std::move(invalidated);
    return h;
}
struct JDisplayHost {};
struct DisplayLifetimeState {
    std::shared_ptr<void> current_keepalive;
    std::weak_ptr<void> current_weak;
    Displayable* current_ptr = nullptr;
};

DisplayLifetimeState& display_lifetime_state() {
    static DisplayLifetimeState state;
    return state;
}

Display& session_display();

void bind_display_current(Displayable* d, std::shared_ptr<void> keepalive = {}) {
    auto& st = display_lifetime_state();
    st.current_ptr = d;
    st.current_keepalive = std::move(keepalive);
    st.current_weak = st.current_keepalive;
}

std::shared_ptr<Displayable> resolve_display_current() {
    auto& st = display_lifetime_state();
    Displayable* cur = session_display().current();
    if (!cur) return nullptr;
    if (st.current_ptr == cur && st.current_keepalive) {
        return std::shared_ptr<Displayable>(st.current_keepalive, cur);
    }
    if (st.current_ptr == cur && !st.current_keepalive && st.current_weak.expired()) {
        return nullptr;
    }
    return std::shared_ptr<Displayable>(cur, [](Displayable*) {});
}
struct MidletStateHost {
    bool destroyed = false;
};

std::u16string jstr_arg(const Value& v) { return jstring_value(v); }
std::string ascii_arg(const Value& v) { return java_format::to_utf8(jstring_value(v)); }

// A Java byte[] holding the given bytes (signed, as Java stores them).
Value byte_array_value(const std::vector<std::uint8_t>& bytes) {
    auto arr = std::make_shared<ByteArray>(bytes.size());
    for (std::size_t i = 0; i < bytes.size(); ++i) arr->data[i] = static_cast<std::int8_t>(bytes[i]);
    return Value(Ref(arr));
}

std::vector<std::uint8_t> bytes_from_value(const Value& v, int off, int len) {
    if (!v.is_ref() || !v.as_ref()) return {};
    if (auto* ba = dynamic_cast<ByteArray*>(v.as_ref().get())) {
        int n = static_cast<int>(ba->data.size());
        if (off < 0 || len < 0 || off > n - len) {
            throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "bytes");
        }
        std::vector<std::uint8_t> out(static_cast<std::size_t>(len));
        for (int i = 0; i < len; ++i) out[static_cast<std::size_t>(i)] = static_cast<std::uint8_t>(ba->data[static_cast<std::size_t>(off + i)]);
        return out;
    }
    auto* a = dynamic_cast<ArrayObj*>(v.as_ref().get());
    if (!a || a->component != 'B') return {};
    int n = static_cast<int>(a->length());
    if (off < 0 || len < 0 || off > n - len) {
        throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "bytes");
    }
    std::vector<std::uint8_t> out(static_cast<std::size_t>(len));
    for (int i = 0; i < len; ++i) out[static_cast<std::size_t>(i)] = static_cast<std::uint8_t>(as_int(a->elements[static_cast<std::size_t>(off + i)]));
    return out;
}

std::vector<char16_t> chars_from_value(const Value& v, int off, int len) {
    if (!v.is_ref() || !v.as_ref()) return {};
    if (auto* ca = dynamic_cast<CharArray*>(v.as_ref().get())) {
        int n = static_cast<int>(ca->data.size());
        if (off < 0 || len < 0 || off > n - len) {
            throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "chars");
        }
        std::vector<char16_t> out(static_cast<std::size_t>(len));
        for (int i = 0; i < len; ++i) out[static_cast<std::size_t>(i)] = static_cast<char16_t>(ca->data[static_cast<std::size_t>(off + i)]);
        return out;
    }
    auto* a = dynamic_cast<ArrayObj*>(v.as_ref().get());
    if (!a || a->component != 'C') return {};
    int n = static_cast<int>(a->length());
    if (off < 0 || len < 0 || off > n - len) {
        throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "chars");
    }
    std::vector<char16_t> out(static_cast<std::size_t>(len));
    for (int i = 0; i < len; ++i) out[static_cast<std::size_t>(i)] = static_cast<char16_t>(as_int(a->elements[static_cast<std::size_t>(off + i)]));
    return out;
}

std::vector<std::uint32_t> argb_from_value(const Value& v, int off, int len) {
    if (!v.is_ref() || !v.as_ref()) return {};
    if (auto* ia = dynamic_cast<IntArray*>(v.as_ref().get())) {
        int n = static_cast<int>(ia->data.size());
        if (off < 0 || len < 0 || off > n - len) {
            throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "rgb");
        }
        std::vector<std::uint32_t> out(static_cast<std::size_t>(len));
        for (int i = 0; i < len; ++i) out[static_cast<std::size_t>(i)] = static_cast<std::uint32_t>(ia->data[static_cast<std::size_t>(off + i)]);
        return out;
    }
    auto* a = dynamic_cast<ArrayObj*>(v.as_ref().get());
    if (!a || a->component != 'I') return {};
    int n = static_cast<int>(a->length());
    if (off < 0 || len < 0 || off > n - len) {
        throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "rgb");
    }
    std::vector<std::uint32_t> out(static_cast<std::size_t>(len));
    for (int i = 0; i < len; ++i) out[static_cast<std::size_t>(i)] = static_cast<std::uint32_t>(as_int(a->elements[static_cast<std::size_t>(off + i)]));
    return out;
}

template <typename T>
T* host_as(const Value& v) {
    if (!v.is_ref()) return nullptr;
    auto* ho = dynamic_cast<HostObj*>(v.as_ref().get());
    return ho ? ho->as<T>() : nullptr;
}

// Casts a typed host pointer to any of the common lcdui base classes requested by the bridge.
struct LcduiCast {
    template <typename T>
    static void* cast(T* p, const std::type_info& info) {
        if constexpr (!std::is_class_v<T>) {
            (void)p; (void)info;
            return nullptr;
        } else {
            if (!p || info == typeid(T)) return p;
            void* out = nullptr;
            auto one = [&](auto tag) {
                using B = typename decltype(tag)::type;
                if constexpr (std::is_base_of_v<B, T>) {
                    if (info == typeid(B)) out = static_cast<B*>(p);
                }
            };
            one(std::type_identity<Displayable>{});
            one(std::type_identity<Canvas>{});
            one(std::type_identity<GameCanvas>{});
            one(std::type_identity<Item>{});
            one(std::type_identity<game::Layer>{});
            one(std::type_identity<Graphics>{});
            one(std::type_identity<Font>{});
            one(std::type_identity<Image>{});
            return out;
        }
    }
};

template <typename T>
Value wrap(std::string cls, std::shared_ptr<T> ptr) {
    typename HostObj::CastFn cast;
    if constexpr (std::is_class_v<T> && !std::is_same_v<T, Object>) {
        cast = [p = ptr](const std::type_info& info) -> void* { return LcduiCast::cast(p.get(), info); };
    }
    return Value(std::make_shared<HostObj>(std::move(cls), std::static_pointer_cast<void>(std::move(ptr)),
                                           std::move(cast)));
}

Value int_v(bool b) { return Value(static_cast<std::int32_t>(b ? 1 : 0)); }

// Interpreted Canvas/GameCanvas subclass: a native GameCanvas whose paint callbacks call back
// into the interpreter.
class InterpCanvas final : public GameCanvas {
public:
    InterpCanvas(Vm& vm, std::shared_ptr<JObject> self, bool game)
        : GameCanvas(true), vm_(&vm), self_(std::move(self)), game_(game) {}

    bool shows_front_buffer() const override {
        return game_ && (flushed_ || !overrides_paint_);
    }
    void mark_flushed() { flushed_ = true; }
    Graphics& graphics() { return get_graphics(); }
    std::weak_ptr<JObject> self_weak() const { return self_; }

    void paint(Graphics& g) override {
        bool prev = Vm::suppress_yield;
        Vm::suppress_yield = true;
        auto invalidated = std::make_shared<bool>(false);
        PaintGraphicsScope scope{invalidated};
        try {
            Value rg = wrap("javax/microedition/lcdui/Graphics",
                            make_guarded_graphics_host(g, self_, invalidated));
            vm_->invoke_virtual_internal(182, Value(self_), "javax/microedition/lcdui/Canvas",
                                         "paint", "(Ljavax/microedition/lcdui/Graphics;)V", {rg});
        } catch (...) {
            Vm::suppress_yield = prev;
            throw;
        }
        Vm::suppress_yield = prev;
    }

    void key_pressed(int key) override { call_input("keyPressed", "(I)V", key); }
    void key_released(int key) override { call_input("keyReleased", "(I)V", key); }
    void key_repeated(int key) override { call_input("keyRepeated", "(I)V", key); }
    void pointer_pressed(int x, int y) override { call_input("pointerPressed", "(II)V", x, y); }
    void pointer_released(int x, int y) override { call_input("pointerReleased", "(II)V", x, y); }
    void pointer_dragged(int x, int y) override { call_input("pointerDragged", "(II)V", x, y); }

private:
    void call_input(const char* name, const char* desc, int a, int b = 0) {
        try {
            bool prev = Vm::suppress_yield;
            Vm::suppress_yield = true;
            vm_->invoke_virtual_internal(182, Value(self_), "javax/microedition/lcdui/Canvas",
                                         name, desc, std::vector<Value>{Value(a), Value(b)});
            Vm::suppress_yield = prev;
        } catch (const JavaThrow&) {
        } catch (const std::exception&) {
        }
    }

    Vm* vm_;
    std::shared_ptr<JObject> self_;
    bool game_;
    bool flushed_ = false;
    bool overrides_paint_ = false;
};

Display& session_display() {
    static Display d;
    return d;
}

std::optional<Value> image_call(const std::shared_ptr<Image>& img, const std::string& name,
                                const std::string& desc, const std::vector<Value>& a) {
    const std::string sig = name + desc;
    if (sig == "getWidth()I") return Value(static_cast<std::int32_t>(img->width()));
    if (sig == "getHeight()I") return Value(static_cast<std::int32_t>(img->height()));
    if (sig == "isMutable()Z") return int_v(img->is_mutable());
    if (sig == "getGraphics()Ljavax/microedition/lcdui/Graphics;") {
        return wrap("javax/microedition/lcdui/Graphics",
                    make_graphics_host(img->get_graphics(), img));
    }
    if (sig == "getRGB([IIIIIII)V" && a.size() >= 7) {
        if (!a[0].is_ref() || !a[0].as_ref()) throw JavaThrow("java/lang/NullPointerException", "getRGB");
        int off = as_int(a[1]), scan = as_int(a[2]), x = as_int(a[3]), y = as_int(a[4]);
        int w = as_int(a[5]), h = as_int(a[6]);
        if (auto* ia = dynamic_cast<IntArray*>(a[0].as_ref().get())) {
            for (int row = 0; row < h; ++row) {
                for (int col = 0; col < w; ++col) {
                    int di = off + row * scan + col;
                    int sx = x + col, sy = y + row;
                    std::uint32_t px = (sx >= 0 && sx < img->width() && sy >= 0 && sy < img->height())
                                           ? img->pixels()[static_cast<std::size_t>(sy) * static_cast<std::size_t>(img->width()) + static_cast<std::size_t>(sx)]
                                           : 0;
                    if (di >= 0 && static_cast<std::size_t>(di) < ia->data.size()) {
                        ia->data[static_cast<std::size_t>(di)] = static_cast<std::int32_t>(px);
                    }
                }
            }
            return Value::null();
        }
        auto* dst = dynamic_cast<ArrayObj*>(a[0].as_ref().get());
        if (!dst || dst->component != 'I') return std::nullopt;
        for (int row = 0; row < h; ++row) {
            for (int col = 0; col < w; ++col) {
                int di = off + row * scan + col;
                int sx = x + col, sy = y + row;
                std::uint32_t px = (sx >= 0 && sx < img->width() && sy >= 0 && sy < img->height())
                                       ? img->pixels()[static_cast<std::size_t>(sy) * static_cast<std::size_t>(img->width()) + static_cast<std::size_t>(sx)]
                                       : 0;
                if (di >= 0 && static_cast<std::size_t>(di) < dst->length()) {
                    dst->elements[static_cast<std::size_t>(di)] = Value(static_cast<std::int32_t>(px));
                }
            }
        }
        return Value::null();
    }
    return std::nullopt;
}

std::optional<Value> graphics_call(Graphics& g, const std::string& name,
                                   const std::string& desc, const std::vector<Value>& a) {
    const std::string sig = name + desc;
    if (sig == "setColor(I)V") { g.set_color(as_int(a[0])); return Value::null(); }
    if (sig == "setColor(III)V") { g.set_color(as_int(a[0]), as_int(a[1]), as_int(a[2])); return Value::null(); }
    if (sig == "setGrayScale(I)V") { g.set_gray_scale(as_int(a[0])); return Value::null(); }
    if (sig == "getColor()I") return Value(g.color());
    if (sig == "getDisplayColor(I)I") return Value(as_int(a[0]) & 0x00FFFFFF);
    if (sig == "getRedComponent()I") return Value(g.red_component());
    if (sig == "getGreenComponent()I") return Value(g.green_component());
    if (sig == "getBlueComponent()I") return Value(g.blue_component());
    if (sig == "getGrayScale()I") return Value(g.gray_scale());
    if (sig == "setStrokeStyle(I)V") { g.set_stroke_style(as_int(a[0])); return Value::null(); }
    if (sig == "getStrokeStyle()I") return Value(g.stroke_style());
    if (sig == "fillRect(IIII)V") { g.fill_rect(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3])); return Value::null(); }
    if (sig == "drawRect(IIII)V") { g.draw_rect(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3])); return Value::null(); }
    if (sig == "drawLine(IIII)V") { g.draw_line(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3])); return Value::null(); }
    if (sig == "drawRoundRect(IIIIII)V") { g.draw_round_rect(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3]), as_int(a[4]), as_int(a[5])); return Value::null(); }
    if (sig == "fillRoundRect(IIIIII)V") { g.fill_round_rect(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3]), as_int(a[4]), as_int(a[5])); return Value::null(); }
    if (sig == "drawArc(IIIIII)V") { g.draw_arc(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3]), as_int(a[4]), as_int(a[5])); return Value::null(); }
    if (sig == "fillArc(IIIIII)V") { g.fill_arc(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3]), as_int(a[4]), as_int(a[5])); return Value::null(); }
    if (sig == "fillTriangle(IIIIII)V") { g.fill_triangle(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3]), as_int(a[4]), as_int(a[5])); return Value::null(); }
    if (sig == "drawString(Ljava/lang/String;III)V") { g.draw_string(jstr_arg(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3])); return Value::null(); }
    if (sig == "drawSubstring(Ljava/lang/String;IIIII)V") { g.draw_substring(jstr_arg(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3]), as_int(a[4]), as_int(a[5])); return Value::null(); }
    if (sig == "drawChar(CIII)V") { g.draw_char(static_cast<char16_t>(as_int(a[0])), as_int(a[1]), as_int(a[2]), as_int(a[3])); return Value::null(); }
    if (sig == "drawChars([CIIIII)V") {
        auto chars = chars_from_value(a[0], as_int(a[1]), as_int(a[2]));
        g.draw_chars(chars.data(), 0, static_cast<int>(chars.size()), as_int(a[3]), as_int(a[4]), as_int(a[5]));
        return Value::null();
    }
    if (sig == "translate(II)V") { g.translate(as_int(a[0]), as_int(a[1])); return Value::null(); }
    if (sig == "getTranslateX()I") return Value(g.translate_x());
    if (sig == "getTranslateY()I") return Value(g.translate_y());
    if (sig == "setClip(IIII)V") { g.set_clip(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3])); return Value::null(); }
    if (sig == "clipRect(IIII)V") { g.clip_rect(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3])); return Value::null(); }
    if (sig == "getClipX()I") return Value(g.clip_x());
    if (sig == "getClipY()I") return Value(g.clip_y());
    if (sig == "getClipWidth()I") return Value(g.clip_width());
    if (sig == "getClipHeight()I") return Value(g.clip_height());
    if (sig == "getFont()Ljavax/microedition/lcdui/Font;") {
        return wrap("javax/microedition/lcdui/Font", std::make_shared<Font>(g.font()));
    }
    if (sig == "setFont(Ljavax/microedition/lcdui/Font;)V") {
        if (auto* f = host_as<Font>(a[0])) g.set_font(*f);
        return Value::null();
    }
    if (sig == "drawImage(Ljavax/microedition/lcdui/Image;III)V") {
        if (auto* img = host_as<Image>(a[0])) g.draw_image(*img, as_int(a[1]), as_int(a[2]), as_int(a[3]));
        return Value::null();
    }
    if (sig == "drawRegion(Ljavax/microedition/lcdui/Image;IIIIIIII)V") {
        if (auto* img = host_as<Image>(a[0])) {
            g.draw_region(*img, as_int(a[1]), as_int(a[2]), as_int(a[3]), as_int(a[4]),
                          as_int(a[5]), as_int(a[6]), as_int(a[7]), as_int(a[8]));
        }
        return Value::null();
    }
    if (sig == "drawRGB([IIIIIIIZ)V") {
        auto rgb = argb_from_value(a[0], as_int(a[1]), as_int(a[6]) * as_int(a[5]));
        g.draw_rgb(rgb.data(), 0, as_int(a[5]), as_int(a[3]), as_int(a[4]), as_int(a[5]), as_int(a[6]), as_int(a[7]) != 0);
        return Value::null();
    }
    return std::nullopt;
}

std::optional<Value> font_call(const std::shared_ptr<Font>& f, const std::string& name,
                               const std::string& desc, const std::vector<Value>& a) {
    const std::string sig = name + desc;
    if (sig == "getHeight()I") return Value(f->height());
    if (sig == "getBaselinePosition()I") return Value(f->baseline_position());
    if (sig == "charWidth(C)I") return Value(f->char_width(static_cast<char16_t>(as_int(a[0]))));
    if (sig == "charsWidth([CII)I") {
        auto chars = chars_from_value(a[0], as_int(a[1]), as_int(a[2]));
        return Value(f->chars_width(chars.data(), 0, static_cast<int>(chars.size())));
    }
    if (sig == "stringWidth(Ljava/lang/String;)I") return Value(f->string_width(jstr_arg(a[0])));
    if (sig == "substringWidth(Ljava/lang/String;II)I") return Value(f->substring_width(jstr_arg(a[0]), as_int(a[1]), as_int(a[2])));
    if (sig == "getFace()I") return Value(f->face());
    if (sig == "getStyle()I") return Value(f->style());
    if (sig == "getSize()I") return Value(f->size());
    if (sig == "isPlain()Z") return int_v(f->is_plain());
    if (sig == "isBold()Z") return int_v(f->is_bold());
    if (sig == "isItalic()Z") return int_v(f->is_italic());
    if (sig == "isUnderlined()Z") return int_v(f->is_underlined());
    return std::nullopt;
}

std::optional<Value> displayable_call(Displayable& d, const std::string& name,
                                      const std::string& desc, const std::vector<Value>& a) {
    const std::string sig = name + desc;
    if (sig == "getWidth()I") return Value(d.width());
    if (sig == "getHeight()I") return Value(d.height());
    if (sig == "isShown()Z") return int_v(d.is_shown());
    if (sig == "setTitle(Ljava/lang/String;)V") { d.set_title(jstr_arg(a[0])); return Value::null(); }
    if (sig == "getTitle()Ljava/lang/String;") { return make_jstring(d.title()); }
    if (sig == "setTicker(Ljavax/microedition/lcdui/Ticker;)V") {
        d.set_ticker(a[0].is_null() ? nullptr : std::make_unique<Ticker>(jstr_arg(a[0])));
        return Value::null();
    }
    if (sig == "addCommand(Ljavax/microedition/lcdui/Command;)V") {
        if (auto* c = host_as<Command>(a[0])) d.add_command(*c);
        return Value::null();
    }
    if (sig == "removeCommand(Ljavax/microedition/lcdui/Command;)V") {
        if (auto* c = host_as<Command>(a[0])) d.remove_command(*c);
        return Value::null();
    }
    if (sig == "setCommandListener(Ljavax/microedition/lcdui/CommandListener;)V" ||
        sig == "setItemStateListener(Ljavax/microedition/lcdui/ItemStateListener;)V" ||
        sig == "setItemCommandListener(Ljavax/microedition/lcdui/ItemCommandListener;)V") {
        return Value::null();
    }
    if (sig == "repaint()V") { d.repaint(); return Value::null(); }
    if (sig == "serviceRepaints()V") { session_display().render(); return Value::null(); }
    return std::nullopt;
}

std::optional<Value> item_call(Item& it, const std::string& name,
                               const std::string& desc, const std::vector<Value>& a) {
    const std::string sig = name + desc;
    if (sig == "getLabel()Ljava/lang/String;") return make_jstring(it.label());
    if (sig == "setLabel(Ljava/lang/String;)V") { it.set_label(jstr_arg(a[0])); return Value::null(); }
    if (sig == "getWidth()I") return Value(it.preferred_width() > 0 ? it.preferred_width() : it.minimum_width());
    if (sig == "getHeight()I") return Value(it.preferred_height() > 0 ? it.preferred_height() : it.minimum_height());
    if (sig == "setLayout(I)V") { it.set_layout(as_int(a[0])); return Value::null(); }
    if (sig == "getLayout()I") return Value(it.layout());
    if (sig == "isVisible()Z") return int_v(true);
    if (sig == "setVisible(Z)V") { return Value::null(); }
    if (sig == "setPreferredSize(II)V") { it.set_preferred_size(as_int(a[0]), as_int(a[1])); return Value::null(); }
    if (sig == "getPreferredWidth()I") return Value(it.preferred_width());
    if (sig == "getPreferredHeight()I") return Value(it.preferred_height());
    if (sig == "addCommand(Ljavax/microedition/lcdui/Command;)V") {
        if (auto* c = host_as<Command>(a[0])) it.add_command(*c);
        return Value::null();
    }
    if (sig == "removeCommand(Ljavax/microedition/lcdui/Command;)V") {
        if (auto* c = host_as<Command>(a[0])) it.remove_command(*c);
        return Value::null();
    }
    return std::nullopt;
}

}  // namespace

namespace {
Javax::ResourceLoader& active_resource_loader() {
    static Javax::ResourceLoader loader;
    return loader;
}
std::map<std::string, std::string>& active_app_properties() {
    static std::map<std::string, std::string> props;
    return props;
}
}  // namespace

void Javax::set_resource_loader(ResourceLoader loader) {
    active_resource_loader() = std::move(loader);
    Image::set_resource_loader([](const std::string& name) -> std::optional<std::vector<std::uint8_t>> {
        if (auto& l = active_resource_loader()) return l(name);
        return std::nullopt;
    });
}

const Javax::ResourceLoader& Javax::resource_loader() {
    return active_resource_loader();
}

void Javax::set_app_properties(std::map<std::string, std::string> props) {
    active_app_properties() = std::move(props);
}

const std::map<std::string, std::string>& Javax::app_properties() {
    return active_app_properties();
}

microemu::lcdui::Display& Javax::display() {
    return session_display();
}

bool Javax::is_host_class(const std::string& cls) {
    return cls.rfind("javax/", 0) == 0 || cls.rfind("com/nokia/", 0) == 0;
}

bool Javax::is_host(const Value& v) {
    if (!v.is_ref()) return false;
    auto* ho = dynamic_cast<HostObj*>(v.as_ref().get());
    return ho && is_host_class(ho->runtime_class);
}

std::optional<Value> Javax::get_static(const std::string& owner, const std::string& name) {
    const std::string key = owner + "." + name;
    static const std::map<std::string, Value> constants = {
        {"javax/microedition/lcdui/Canvas.UP", Value(GameAction::UP)},
        {"javax/microedition/lcdui/Canvas.DOWN", Value(GameAction::DOWN)},
        {"javax/microedition/lcdui/Canvas.LEFT", Value(GameAction::LEFT)},
        {"javax/microedition/lcdui/Canvas.RIGHT", Value(GameAction::RIGHT)},
        {"javax/microedition/lcdui/Canvas.FIRE", Value(GameAction::FIRE)},
        {"javax/microedition/lcdui/Canvas.GAME_A", Value(GameAction::GAME_A)},
        {"javax/microedition/lcdui/Canvas.GAME_B", Value(GameAction::GAME_B)},
        {"javax/microedition/lcdui/Canvas.GAME_C", Value(GameAction::GAME_C)},
        {"javax/microedition/lcdui/Canvas.GAME_D", Value(GameAction::GAME_D)},
        {"javax/microedition/lcdui/Graphics.SOLID", Value(Graphics::SOLID)},
        {"javax/microedition/lcdui/Graphics.DOTTED", Value(Graphics::DOTTED)},
        {"javax/microedition/lcdui/Graphics.LEFT", Value(Graphics::LEFT)},
        {"javax/microedition/lcdui/Graphics.RIGHT", Value(Graphics::RIGHT)},
        {"javax/microedition/lcdui/Graphics.TOP", Value(Graphics::TOP)},
        {"javax/microedition/lcdui/Graphics.BOTTOM", Value(Graphics::BOTTOM)},
        {"javax/microedition/lcdui/Graphics.HCENTER", Value(Graphics::HCENTER)},
        {"javax/microedition/lcdui/Graphics.VCENTER", Value(Graphics::VCENTER)},
        {"javax/microedition/lcdui/Graphics.BASELINE", Value(Graphics::BASELINE)},
        {"javax/microedition/lcdui/Graphics.SOLID", Value(Graphics::SOLID)},
        {"javax/microedition/lcdui/game/GameCanvas.UP_PRESSED", Value(GameCanvas::UP_PRESSED)},
        {"javax/microedition/lcdui/game/GameCanvas.DOWN_PRESSED", Value(GameCanvas::DOWN_PRESSED)},
        {"javax/microedition/lcdui/game/GameCanvas.LEFT_PRESSED", Value(GameCanvas::LEFT_PRESSED)},
        {"javax/microedition/lcdui/game/GameCanvas.RIGHT_PRESSED", Value(GameCanvas::RIGHT_PRESSED)},
        {"javax/microedition/lcdui/game/GameCanvas.FIRE_PRESSED", Value(GameCanvas::FIRE_PRESSED)},
        {"javax/microedition/lcdui/game/GameCanvas.GAME_A_PRESSED", Value(GameCanvas::GAME_A_PRESSED)},
        {"javax/microedition/lcdui/game/GameCanvas.GAME_B_PRESSED", Value(GameCanvas::GAME_B_PRESSED)},
        {"javax/microedition/lcdui/game/GameCanvas.GAME_C_PRESSED", Value(GameCanvas::GAME_C_PRESSED)},
        {"javax/microedition/lcdui/game/GameCanvas.GAME_D_PRESSED", Value(GameCanvas::GAME_D_PRESSED)},
        {"javax/microedition/lcdui/Font.FACE_SYSTEM", Value(Font::FACE_SYSTEM)},
        {"javax/microedition/lcdui/Font.FACE_MONOSPACE", Value(Font::FACE_MONOSPACE)},
        {"javax/microedition/lcdui/Font.FACE_PROPORTIONAL", Value(Font::FACE_PROPORTIONAL)},
        {"javax/microedition/lcdui/Font.STYLE_PLAIN", Value(Font::STYLE_PLAIN)},
        {"javax/microedition/lcdui/Font.STYLE_BOLD", Value(Font::STYLE_BOLD)},
        {"javax/microedition/lcdui/Font.STYLE_ITALIC", Value(Font::STYLE_ITALIC)},
        {"javax/microedition/lcdui/Font.STYLE_UNDERLINED", Value(Font::STYLE_UNDERLINED)},
        {"javax/microedition/lcdui/Font.SIZE_SMALL", Value(Font::SIZE_SMALL)},
        {"javax/microedition/lcdui/Font.SIZE_MEDIUM", Value(Font::SIZE_MEDIUM)},
        {"javax/microedition/lcdui/Font.SIZE_LARGE", Value(Font::SIZE_LARGE)},
        {"javax/microedition/lcdui/Font.FONT_STATIC_TEXT", Value(Font::FONT_STATIC_TEXT)},
        {"javax/microedition/lcdui/Font.FONT_INPUT_TEXT", Value(Font::FONT_INPUT_TEXT)},
        {"javax/microedition/lcdui/List.EXCLUSIVE", Value(2)},
        {"javax/microedition/lcdui/List.MULTIPLE", Value(1)},
        {"javax/microedition/lcdui/List.IMPLICIT", Value(3)},
        {"javax/microedition/lcdui/Choice.EXCLUSIVE", Value(2)},
        {"javax/microedition/lcdui/Choice.MULTIPLE", Value(1)},
        {"javax/microedition/lcdui/Choice.IMPLICIT", Value(3)},
        {"javax/microedition/lcdui/ChoiceGroup.EXCLUSIVE", Value(2)},
        {"javax/microedition/lcdui/ChoiceGroup.MULTIPLE", Value(1)},
        {"javax/microedition/lcdui/Alert.FOREVER", Value(-2)},
        {"javax/microedition/lcdui/Gauge.CONTINUOUS_IDLE", Value(0)},
        {"javax/microedition/lcdui/Gauge.INCREMENTAL_IDLE", Value(1)},
        {"javax/microedition/lcdui/Gauge.CONTINUOUS_RUNNING", Value(2)},
        {"javax/microedition/lcdui/Gauge.INCREMENTAL_UPDATING", Value(3)},
        {"javax/microedition/lcdui/Item.LAYOUT_DEFAULT", Value(0)},
        {"javax/microedition/lcdui/Item.LAYOUT_LEFT", Value(1)},
        {"javax/microedition/lcdui/Item.LAYOUT_RIGHT", Value(2)},
        {"javax/microedition/lcdui/Item.LAYOUT_CENTER", Value(3)},
        {"javax/microedition/lcdui/Item.LAYOUT_TOP", Value(4)},
        {"javax/microedition/lcdui/Item.LAYOUT_BOTTOM", Value(8)},
        {"javax/microedition/lcdui/Item.LAYOUT_VCENTER", Value(12)},
        {"javax/microedition/lcdui/Item.LAYOUT_NEWLINE_BEFORE", Value(0x100)},
        {"javax/microedition/lcdui/Item.LAYOUT_NEWLINE_AFTER", Value(0x200)},
        {"javax/microedition/lcdui/Item.LAYOUT_SHRINK", Value(0x400)},
        {"javax/microedition/lcdui/Item.LAYOUT_EXPAND", Value(0x800)},
        {"javax/microedition/lcdui/Item.LAYOUT_VSHRINK", Value(0x1000)},
        {"javax/microedition/lcdui/Item.LAYOUT_VEXPAND", Value(0x2000)},
        {"javax/microedition/lcdui/Item.LAYOUT_2", Value(0x4000)},
        {"javax/microedition/lcdui/TextField.ANY", Value(0)},
        {"javax/microedition/lcdui/TextField.EMAILADDR", Value(1)},
        {"javax/microedition/lcdui/TextField.NUMERIC", Value(2)},
        {"javax/microedition/lcdui/TextField.PHONENUMBER", Value(3)},
        {"javax/microedition/lcdui/TextField.URL", Value(4)},
        {"javax/microedition/lcdui/TextField.DECIMAL", Value(5)},
        {"javax/microedition/lcdui/TextBox.ANY", Value(0)},
        {"javax/microedition/lcdui/TextBox.EMAILADDR", Value(1)},
        {"javax/microedition/lcdui/TextBox.NUMERIC", Value(2)},
        {"javax/microedition/lcdui/TextBox.PHONENUMBER", Value(3)},
        {"javax/microedition/lcdui/TextBox.URL", Value(4)},
        {"javax/microedition/lcdui/TextBox.DECIMAL", Value(5)},
        {"javax/microedition/lcdui/DateField.DATE", Value(1)},
        {"javax/microedition/lcdui/DateField.TIME", Value(2)},
        {"javax/microedition/lcdui/DateField.DATE_TIME", Value(3)},
        {"javax/microedition/lcdui/game/Sprite.TRANS_NONE", Value(0)},
        {"javax/microedition/lcdui/game/Sprite.TRANS_ROT90", Value(5)},
        {"javax/microedition/lcdui/game/Sprite.TRANS_ROT180", Value(3)},
        {"javax/microedition/lcdui/game/Sprite.TRANS_ROT270", Value(6)},
        {"javax/microedition/lcdui/game/Sprite.TRANS_MIRROR", Value(2)},
        {"javax/microedition/lcdui/game/Sprite.TRANS_MIRROR_ROT90", Value(7)},
        {"javax/microedition/lcdui/game/Sprite.TRANS_MIRROR_ROT180", Value(1)},
        {"javax/microedition/lcdui/game/Sprite.TRANS_MIRROR_ROT270", Value(4)},
    };
    auto it = constants.find(key);
    if (it != constants.end()) return it->second;
    return std::nullopt;
}

std::optional<Value> Javax::invoke_static(Vm& vm, const std::string& owner, const std::string& name,
                                          const std::string& desc, const std::vector<Value>& a) {
    const std::string sig = owner + "." + name + desc;
    if (sig == "javax/microedition/lcdui/Display.getDisplay(Ljavax/microedition/midlet/MIDlet;)Ljavax/microedition/lcdui/Display;") {
        static auto disp = std::make_shared<JDisplayHost>();
        return wrap("javax/microedition/lcdui/Display", disp);
    }
    if (sig == "javax/microedition/lcdui/Font.getDefaultFont()Ljavax/microedition/lcdui/Font;") {
        return wrap("javax/microedition/lcdui/Font", std::make_shared<Font>(Font::default_font()));
    }
    if (sig == "javax/microedition/lcdui/Font.getFont(I)Ljavax/microedition/lcdui/Font;" && !a.empty()) {
        return wrap("javax/microedition/lcdui/Font", std::make_shared<Font>(Font::get_font(as_int(a[0]))));
    }
    if (sig == "javax/microedition/lcdui/Font.getFont(III)Ljavax/microedition/lcdui/Font;" && a.size() >= 3) {
        return wrap("javax/microedition/lcdui/Font", std::make_shared<Font>(Font::get_font(as_int(a[0]), as_int(a[1]), as_int(a[2]))));
    }
    if (owner == "javax/microedition/lcdui/Image" && name == "createImage") {
        if (desc == "(Ljava/lang/String;)Ljavax/microedition/lcdui/Image;") {
            try {
                auto res = Image::from_resource(ascii_arg(a[0]));
                return res ? wrap("javax/microedition/lcdui/Image", std::const_pointer_cast<Image>(res)) : Value::null();
            } catch (const std::exception& e) {
                throw JavaThrow("java/io/IOException", e.what());
            }
        }
        if (desc == "([B)Ljavax/microedition/lcdui/Image;") {
            try {
                int len = -1;
                if (a[0].is_ref() && a[0].as_ref()) {
                    if (auto* ba = dynamic_cast<ByteArray*>(a[0].as_ref().get())) len = static_cast<int>(ba->data.size());
                    else if (auto* ao = dynamic_cast<ArrayObj*>(a[0].as_ref().get())) len = static_cast<int>(ao->length());
                }
                if (len < 0) throw JavaThrow("java/lang/NullPointerException", "createImage");
                auto bytes = bytes_from_value(a[0], 0, len);
                return wrap("javax/microedition/lcdui/Image", std::make_shared<Image>(Image::from_bytes(bytes.data(), bytes.size())));
            } catch (const JavaThrow&) {
                throw;
            } catch (const std::exception& e) {
                throw JavaThrow("java/lang/IllegalArgumentException", e.what());
            }
        }
        if (desc == "([BII)Ljavax/microedition/lcdui/Image;") {
            try {
                auto bytes = bytes_from_value(a[0], as_int(a[1]), as_int(a[2]));
                return wrap("javax/microedition/lcdui/Image", std::make_shared<Image>(Image::from_bytes(bytes.data(), bytes.size())));
            } catch (const JavaThrow&) {
                throw;
            } catch (const std::exception& e) {
                throw JavaThrow("java/lang/IllegalArgumentException", e.what());
            }
        }
        if (desc == "(II)Ljavax/microedition/lcdui/Image;") {
            return wrap("javax/microedition/lcdui/Image", std::make_shared<Image>(Image::create_mutable(as_int(a[0]), as_int(a[1]))));
        }
        if (desc == "(Ljavax/microedition/lcdui/Image;)Ljavax/microedition/lcdui/Image;") {
            if (auto* img = host_as<Image>(a[0])) return wrap("javax/microedition/lcdui/Image", std::make_shared<Image>(Image::copy_mutable(*img)));
        }
        if (desc == "(Ljavax/microedition/lcdui/Image;IIIII)Ljavax/microedition/lcdui/Image;") {
            if (auto* img = host_as<Image>(a[0])) {
                return wrap("javax/microedition/lcdui/Image", std::make_shared<Image>(
                    Image::region(*img, as_int(a[1]), as_int(a[2]), as_int(a[3]), as_int(a[4]), as_int(a[5]))));
            }
        }
    }
    if (sig == "javax/microedition/lcdui/Image.createRGBImage([IIIIIZ)Ljavax/microedition/lcdui/Image;") {
        int w = as_int(a[1]), h = as_int(a[2]);
        auto rgb = argb_from_value(a[0], 0, w * h);
        return wrap("javax/microedition/lcdui/Image", std::make_shared<Image>(Image::from_rgb(rgb, w, h, as_int(a[4]) != 0)));
    }
    if (owner == "javax/microedition/lcdui/Image" && name == "createRGBImage") {
        int w = a.size() >= 3 ? as_int(a[1]) : 1;
        int h = a.size() >= 4 ? as_int(a[2]) : 1;
        int off = a.size() >= 5 ? as_int(a[3]) : 0;
        bool alpha = a.size() >= 6 ? (as_int(a[4]) != 0) : false;
        int n = std::max(0, w * h);
        auto rgb = a.empty() ? std::vector<std::uint32_t>{} : argb_from_value(a[0], off, n);
        return wrap("javax/microedition/lcdui/Image", std::make_shared<Image>(Image::from_rgb(rgb, std::max(1, w), std::max(1, h), alpha)));
    }
    if (owner == "javax/microedition/m3g/Graphics3D" && name == "getInstance") {
        static auto g3d = std::make_shared<int>(1);
        return wrap("javax/microedition/m3g/Graphics3D", g3d);
    }
    if (sig == "javax/microedition/lcdui/AlertType.getAlertType(I)Ljavax/microedition/lcdui/AlertType;" ||
        name == "getAlertType" && owner == "javax/microedition/lcdui/AlertType") {
        return wrap("javax/microedition/lcdui/AlertType", std::make_shared<int>(as_int(a[0])));
    }
    if (owner == "javax/microedition/rms/RecordStore" && name == "openRecordStore") {
        // openRecordStore(String, boolean) or openRecordStore(String, boolean, int, boolean):
        // createIfNecessary is the second argument in both.
        std::string store = ascii_arg(a[0]);
        bool create = a.size() >= 2 && as_int(a[1]) != 0;
        return wrap("javax/microedition/rms/RecordStore",
                    RecordStores::instance().open(store, create));
    }
    if (owner == "javax/microedition/rms/RecordStore" && name == "deleteRecordStore") {
        RecordStores::instance().remove(ascii_arg(a[0]));
        return Value::null();
    }
    if (owner == "javax/microedition/rms/RecordStore" && name == "listRecordStores") {
        auto names = RecordStores::instance().list();
        if (names.empty()) return Value::null();  // MIDP: null, not an empty array
        auto arr = std::make_shared<RefArray>(names.size());
        for (std::size_t i = 0; i < names.size(); ++i) {
            arr->data[i] = make_jstring(java_format::from_utf8(names[i]));
        }
        return Value(Ref(arr));
    }
    if (owner == "javax/microedition/media/Manager" && name == "getSupportedContentTypes") {
        auto arr = std::make_shared<RefArray>(5);
        const char* types[] = {"audio/midi", "audio/wav", "audio/amr", "audio/mp3", "audio/ogg"};
        for (std::size_t i = 0; i < 5; ++i) arr->data[i] = make_jstring(java_format::from_utf8(types[i]));
        return Value(Ref(arr));
    }
    if (owner == "javax/microedition/media/Manager" && name == "createPlayer") {
        return wrap("javax/microedition/media/Player", std::make_shared<JStreamObj>(false));
    }
    if (owner == "javax/microedition/io/Connector" && name == "open") {
        std::string url = ascii_arg(a[0]);
        auto& loader = active_resource_loader();
        std::vector<std::uint8_t> data;
        std::string cls = "javax/microedition/io/Connection";
        if (loader) {
            std::string path = url;
            if (path.rfind("resource://", 0) == 0) path = path.substr(11);
            else if (path.rfind("file://", 0) == 0) path = path.substr(7);
            while (!path.empty() && path.front() == '/') path.erase(path.begin());
            if (auto bytes = loader(path)) data = *bytes;
        }
        return wrap(cls, std::make_shared<JConnectionObj>(cls, std::move(data)));
    }
    (void)vm;
    return std::nullopt;
}

Value Javax::new_lcdui(Vm& vm, const std::string& cls, const std::string& desc,
                       const std::vector<Value>& a) {
    if (cls == "javax/microedition/lcdui/Command") {
        return wrap(cls, std::make_shared<Command>(jstr_arg(a.at(0)), jstr_arg(a.at(1)),
                                                   a.size() > 2 ? as_int(a[2]) : 1,
                                                   a.size() > 3 ? as_int(a[3]) : 1));
    }
    if (cls == "javax/microedition/lcdui/Form") {
        return wrap(cls, std::make_shared<Form>(jstr_arg(a.empty() ? Value::null() : a[0])));
    }
    if (cls == "javax/microedition/lcdui/StringItem") {
        return wrap(cls, std::make_shared<StringItem>(jstr_arg(a.size() > 0 ? a[0] : Value::null()),
                                                      jstr_arg(a.size() > 1 ? a[1] : Value::null())));
    }
    if (cls == "javax/microedition/lcdui/ImageItem") {
        Image* img = a.empty() ? nullptr : host_as<Image>(a[0]);
        return wrap(cls, std::make_shared<ImageItem>(jstr_arg(a.size() > 1 ? a[1] : Value::null()),
                                                     img,
                                                     a.size() > 2 ? as_int(a[2]) : 0,
                                                     jstr_arg(a.size() > 3 ? a[3] : Value::null())));
    }
    if (cls == "javax/microedition/lcdui/Spacer") {
        return wrap(cls, std::make_shared<Spacer>(as_int(a.at(0)), as_int(a.at(1))));
    }
    if (cls == "javax/microedition/lcdui/TextField") {
        return wrap(cls, std::make_shared<TextField>(jstr_arg(a.at(0)), jstr_arg(a.size() > 1 ? a[1] : Value::null()),
                                                     a.size() > 2 ? as_int(a[2]) : 20,
                                                     a.size() > 3 ? as_int(a[3]) : 0));
    }
    if (cls == "javax/microedition/lcdui/TextBox") {
        return wrap(cls, std::make_shared<TextBox>(jstr_arg(a.at(0)), jstr_arg(a.size() > 1 ? a[1] : Value::null()),
                                                   a.size() > 2 ? as_int(a[2]) : 20,
                                                   a.size() > 3 ? as_int(a[3]) : 0));
    }
    if (cls == "javax/microedition/lcdui/Gauge") {
        // MIDP: Gauge(label, interactive, maxValue, initialValue)
        return wrap(cls, std::make_shared<Gauge>(jstr_arg(a.at(0)),
                                                 a.size() > 1 && as_int(a[1]) != 0,
                                                 a.size() > 2 ? as_int(a[2]) : 100,
                                                 a.size() > 3 ? as_int(a[3]) : 0));
    }
    if (cls == "javax/microedition/lcdui/DateField") {
        return wrap(cls, std::make_shared<DateField>(jstr_arg(a.at(0)), a.size() > 1 ? as_int(a[1]) : 1));
    }
    if (cls == "javax/microedition/lcdui/Ticker") {
        return wrap(cls, std::make_shared<Ticker>(jstr_arg(a.at(0))));
    }
    if (cls == "javax/microedition/lcdui/Alert") {
        auto alert = std::make_shared<Alert>(jstr_arg(a.at(0)));
        if (a.size() > 1) alert->set_text(jstr_arg(a[1]));
        if (a.size() > 2) alert->set_image(a[2].is_ref() ? host_as<Image>(a[2]) : nullptr);
        if (a.size() > 3) alert->set_timeout(as_int(a[3]));
        return wrap(cls, alert);
    }
    if (cls == "javax/microedition/lcdui/List") {
        int type = a.size() > 1 ? as_int(a[1]) : 2;
        return wrap(cls, std::make_shared<List>(jstr_arg(a.at(0)), type));
    }
    if (cls == "javax/microedition/lcdui/ChoiceGroup") {
        return wrap(cls, std::make_shared<ChoiceGroup>(jstr_arg(a.at(0)), a.size() > 1 ? as_int(a[1]) : 2));
    }
    if (cls == "javax/microedition/lcdui/game/Sprite") {
        Image* img = a.empty() ? nullptr : host_as<Image>(a[0]);
        if (!img) return Value::null();
        return wrap(cls, std::make_shared<Sprite>(*img, a.size() > 1 ? as_int(a[1]) : img->width(),
                                                  a.size() > 2 ? as_int(a[2]) : img->height()));
    }
    if (cls == "javax/microedition/lcdui/game/TiledLayer") {
        Image* img = a.size() > 2 ? host_as<Image>(a[2]) : nullptr;
        if (!img) return Value::null();
        return wrap(cls, std::make_shared<TiledLayer>(as_int(a.at(0)), as_int(a.at(1)), *img,
                                                      a.size() > 3 ? as_int(a[3]) : 0,
                                                      a.size() > 4 ? as_int(a[4]) : 0));
    }
    if (cls == "javax/microedition/lcdui/game/LayerManager") {
        return wrap(cls, std::make_shared<LayerManager>());
    }
    (void)vm;
    (void)desc;
    return Value::null();
}

Value Javax::new_interp_canvas(Vm& vm, const std::shared_ptr<JObject>& self,
                               const std::string& owner) {
    bool game = owner == "javax/microedition/lcdui/game/GameCanvas";
    auto canvas = std::make_shared<InterpCanvas>(vm, self, game);
    if (owner == "com/nokia/mid/ui/FullCanvas") canvas->set_full_screen_mode(true);
    return wrap("javax/microedition/lcdui/GameCanvas", std::static_pointer_cast<GameCanvas>(canvas));
}

Value Javax::new_midlet_host() {
    return wrap("javax/microedition/midlet/MIDlet", std::make_shared<MidletStateHost>());
}

std::optional<Value> Javax::invoke_on_host(Vm& vm, const Value& recv, const std::string& owner,
                                           const std::string& name, const std::string& desc,
                                           const std::vector<Value>& a) {
    if (!recv.is_ref()) return std::nullopt;
    auto* ho = dynamic_cast<HostObj*>(recv.as_ref().get());
    if (!ho) return std::nullopt;
    const std::string& cls = ho->runtime_class;
    const std::string sig = name + desc;

    // Canvas/Displayable listener callbacks have empty default bodies in MIDP. The host sends input
    // events to the canvas, so a host-level GameCanvas must accept them when the MIDlet overrides none.
    if (owner == "javax/microedition/lcdui/Canvas" || owner == "javax/microedition/lcdui/Displayable") {
        static const std::unordered_set<std::string> kEmptyListeners = {
            "keyPressed(I)V",        "keyReleased(I)V",       "keyRepeated(I)V",
            "pointerPressed(II)V",   "pointerReleased(II)V",  "pointerDragged(II)V",
            "showNotify()V",         "hideNotify()V",         "sizeChanged(II)V",
        };
        if (kEmptyListeners.count(sig)) return Value::null();
    }
    if (cls == "javax/microedition/m3g/World") {
        if (sig == "setBackground(Ljavax/microedition/m3g/Background;)V") {
            return Value::null();
        }
    }
    if (auto* gh = ho->as<JGraphicsHost>()) {
        if (Graphics* g = gh->resolve()) {
            return graphics_call(*g, name, desc, a);
        }
        return Value::null();
    }
    if (auto* img = ho->as<Image>()) return image_call(std::shared_ptr<Image>(img, [](Image*) {}), name, desc, a);
    if (auto* f = ho->as<Font>()) return font_call(std::shared_ptr<Font>(f, [](Font*) {}), name, desc, a);
    if (auto* disp = ho->as<JDisplayHost>()) {
        (void)disp;
        if (sig == "setCurrent(Ljavax/microedition/lcdui/Displayable;)V") {
            Displayable* d = nullptr;
            std::shared_ptr<void> keepalive;
            if (!a.empty() && a[0].is_ref()) {
                if (auto* dho = dynamic_cast<HostObj*>(a[0].as_ref().get())) {
                    d = dho->as<Displayable>();
                    keepalive = a[0].as_ref();
                }
                if (!d) {
                    auto* jo = dynamic_cast<JObject*>(a[0].as_ref().get());
                    if (jo && jo->host) {
                        if (auto* iho = std::static_pointer_cast<HostObj>(jo->host).get()) {
                            d = iho->as<Displayable>();
                            keepalive = a[0].as_ref();
                        }
                    }
                }
            }
            bind_display_current(d, std::move(keepalive));
            session_display().set_current(d);
            return Value::null();
        }
        if (sig == "setCurrent(Ljavax/microedition/lcdui/Alert;Ljavax/microedition/lcdui/Displayable;)V") {
            if (a.size() >= 2) {
                auto* alert = host_as<Alert>(a[0]);
                auto* next = host_as<Displayable>(a[1]);
                if (alert && next) {
                    bind_display_current(alert, a[0].as_ref());
                    session_display().set_current(*alert, *next);
                }
            }
            return Value::null();
        }
        if (sig == "setCurrentItem(Ljavax/microedition/lcdui/Item;)V") {
            return Value::null();
        }
        if (sig == "getCurrent()Ljavax/microedition/lcdui/Displayable;") {
            auto cur = resolve_display_current();
            return cur ? wrap("javax/microedition/lcdui/Displayable", std::move(cur))
                       : Value::null();
        }
        if (sig == "callSerially(Ljava/lang/Runnable;)V") { return Value::null(); }
        if (sig == "isColor()Z") return int_v(true);
        if (sig == "numColors()I") return Value(1 << 24);
        if (sig == "numAlphaLevels()I") return Value(256);
        if (sig == "vibrate(I)Z") return int_v(false);
        if (sig == "flashBacklight(I)Z") return int_v(false);
        return std::nullopt;
    }
    if (auto* d = ho->as<Displayable>()) {
        auto r = displayable_call(*d, name, desc, a);
        if (r) return r;
    }
    if (auto* c = ho->as<Canvas>()) {
        if (sig == "setFullScreenMode(Z)V") { c->set_full_screen_mode(as_int(a[0]) != 0); return Value::null(); }
        if (sig == "getGameAction(I)I") return Value(c->get_game_action(as_int(a[0])));
        if (sig == "getKeyCode(I)I") return Value(c->get_key_code(as_int(a[0])));
        if (sig == "getKeyName(I)Ljava/lang/String;") return make_jstring(java_format::from_utf8(c->get_key_name(as_int(a[0]))));
        if (sig == "hasPointerEvents()Z" || sig == "hasPointerMotionEvents()Z" ||
            sig == "hasRepeatEvents()Z" || sig == "isDoubleBuffered()Z") return int_v(true);
    }
    if (auto* gc = ho->as<GameCanvas>()) {
        if (sig == "getKeyStates()I") return Value(gc->get_key_states());
        if (sig == "flushGraphics()V") { gc->flush_graphics(); return Value::null(); }
        if (sig == "flushGraphics(IIII)V") {
            gc->flush_graphics(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3]));
            return Value::null();
        }
        if (auto* ic = dynamic_cast<InterpCanvas*>(gc)) {
            if (sig == "flushGraphics()V") ic->mark_flushed();
            if (sig == "getGraphics()Ljavax/microedition/lcdui/Graphics;") {
                Graphics& g = ic->graphics();
                return wrap("javax/microedition/lcdui/Graphics",
                            make_guarded_graphics_host(g, ic->self_weak()));
            }
        }
    }
    if (auto* it = ho->as<Item>()) {
        auto r = item_call(*it, name, desc, a);
        if (r) return r;
    }
    if (auto* cmd = ho->as<Command>()) {
        if (sig == "getLabel()Ljava/lang/String;") return make_jstring(cmd->label());
        if (sig == "getLongLabel()Ljava/lang/String;") return make_jstring(cmd->long_label());
        if (sig == "getShortLabel()Ljava/lang/String;") return make_jstring(cmd->short_label());
        if (sig == "getCommandType()I") return Value(cmd->command_type());
        if (sig == "getPriority()I") return Value(cmd->priority());
    }
    if (auto* f = ho->as<Form>()) {
        if (sig == "append(Ljavax/microedition/lcdui/Item;)I") {
            if (auto* item = a.empty() ? nullptr : host_as<Item>(a[0])) {
                return Value(f->append(*item));
            }
        }
        if (sig == "append(Ljava/lang/String;)I") {
            return Value(f->append(jstr_arg(a[0])));
        }
        if (sig == "append(Ljavax/microedition/lcdui/Image;)I") {
            auto* img = host_as<Image>(a[0]);
            return Value(f->append(std::make_unique<ImageItem>(u"", img, 0, u"")));
        }
        if (sig == "size()I") return Value(f->size());
        if (sig == "delete(I)V") { f->remove(as_int(a[0])); return Value::null(); }
        if (sig == "deleteAll()V") { f->delete_all(); return Value::null(); }
        if (sig == "get(I)Ljavax/microedition/lcdui/Item;") {
            return wrap("javax/microedition/lcdui/Item",
                        std::shared_ptr<Item>(&f->get(as_int(a[0])), [](Item*) {}));
        }
    }
    if (auto* l = ho->as<List>()) {
        if (sig == "append(Ljava/lang/String;Ljavax/microedition/lcdui/Image;)I") {
            return Value(l->append(jstr_arg(a[0]), a.size() > 1 ? host_as<Image>(a[1]) : nullptr));
        }
        if (sig == "delete(I)V") { l->remove(as_int(a[0])); return Value::null(); }
        if (sig == "deleteAll()V") { l->delete_all(); return Value::null(); }
        if (sig == "size()I") return Value(l->size());
        if (sig == "getSelectedIndex()I") return Value(l->selected_index());
        if (sig == "setSelectedIndex(IZ)V") { l->set_selected_index(as_int(a[0]), as_int(a[1]) != 0); return Value::null(); }
        if (sig == "isSelected(I)Z") return int_v(l->is_selected(as_int(a[0])));
        if (sig == "setSelectCommand(Ljavax/microedition/lcdui/Command;)V") { return Value::null(); }
    }
    if (auto* tb = ho->as<TextBox>()) {
        if (sig == "getString()Ljava/lang/String;") return make_jstring(tb->string());
        if (sig == "setString(Ljava/lang/String;)V") { tb->set_string(jstr_arg(a[0])); return Value::null(); }
        if (sig == "getMaxSize()I") return Value(tb->max_size());
        if (sig == "setMaxSize(I)V") { tb->set_max_size(as_int(a[0])); return Value::null(); }
        if (sig == "getCaretPosition()I") return Value(tb->caret_position());
        if (sig == "setCaretPosition(I)V") { tb->move_caret(as_int(a[0]) - tb->caret_position()); return Value::null(); }
    }
    if (auto* tf = ho->as<TextField>()) {
        if (sig == "getString()Ljava/lang/String;") return make_jstring(tf->string());
        if (sig == "setString(Ljava/lang/String;)V") { tf->set_string(jstr_arg(a[0])); return Value::null(); }
        if (sig == "getMaxSize()I") return Value(tf->max_size());
        if (sig == "setMaxSize(I)V") { tf->set_max_size(as_int(a[0])); return Value::null(); }
        if (sig == "getConstraints()I") return Value(tf->constraints());
        if (sig == "setConstraints(I)V") { tf->set_constraints(as_int(a[0])); return Value::null(); }
    }
    if (auto* g = ho->as<Gauge>()) {
        if (sig == "getValue()I") return Value(g->value());
        if (sig == "setValue(I)V") { g->set_value(as_int(a[0])); return Value::null(); }
        if (sig == "getMaxValue()I") return Value(g->max_value());
        if (sig == "setMaxValue(I)V") { g->set_max_value(as_int(a[0])); return Value::null(); }
        if (sig == "getLabel()Ljava/lang/String;") return make_jstring(g->label());
        if (sig == "setLabel(Ljava/lang/String;)V") { g->set_label(jstr_arg(a[0])); return Value::null(); }
    }
    if (auto* al = ho->as<Alert>()) {
        if (sig == "setString(Ljava/lang/String;)V") { al->set_text(jstr_arg(a[0])); return Value::null(); }
        if (sig == "getString()Ljava/lang/String;") return make_jstring(al->text());
        if (sig == "setTimeout(I)V") { al->set_timeout(as_int(a[0])); return Value::null(); }
        if (sig == "getTimeout()I") return Value(al->timeout());
    }
    if (auto* sp = ho->as<Sprite>()) {
        if (sig == "paint(Ljavax/microedition/lcdui/Graphics;)V") {
            if (auto* g = host_as<Graphics>(a[0])) sp->paint(*g);
            return Value::null();
        }
        if (sig == "setPosition(II)V") { sp->set_position(as_int(a[0]), as_int(a[1])); return Value::null(); }
        if (sig == "getX()I") return Value(sp->x());
        if (sig == "getY()I") return Value(sp->y());
        if (sig == "getWidth()I") return Value(sp->width());
        if (sig == "getHeight()I") return Value(sp->height());
        if (sig == "setFrame(I)V") { sp->set_frame(as_int(a[0])); return Value::null(); }
        if (sig == "getFrame()I") return Value(sp->frame());
        if (sig == "getFrameSequenceLength()I") return Value(sp->frame_sequence_length());
        if (sig == "nextFrame()V") { sp->next_frame(); return Value::null(); }
        if (sig == "prevFrame()V") { sp->prev_frame(); return Value::null(); }
        if (sig == "setFrameSequence([I)V") {
            auto* seq = dynamic_cast<ArrayObj*>(a[0].as_ref().get());
            if (seq && seq->component == 'I') {
                static std::mutex seq_mutex;
                static std::unordered_map<Sprite*, std::vector<int>> sequences;
                std::vector<int> v;
                for (const auto& e : seq->elements) v.push_back(as_int(e));
                std::lock_guard<std::mutex> lock(seq_mutex);
                sequences[sp] = std::move(v);
                sp->set_frame_sequence(&sequences[sp]);
            }
            return Value::null();
        }
        if (sig == "defineReferencePixel(II)V") { sp->define_reference_pixel(as_int(a[0]), as_int(a[1])); return Value::null(); }
        if (sig == "setRefPixelPosition(II)V") { sp->set_ref_pixel_position(as_int(a[0]), as_int(a[1])); return Value::null(); }
        if (sig == "getRefPixelX()I") return Value(sp->ref_pixel_x());
        if (sig == "getRefPixelY()I") return Value(sp->ref_pixel_y());
        if (sig == "setTransform(I)V") { sp->set_transform(as_int(a[0])); return Value::null(); }
        if (sig == "getTransform()I") return Value(sp->transform());
        if (sig == "collidesWith(Ljavax/microedition/lcdui/game/Sprite;Z)Z") {
            auto* o = host_as<Sprite>(a[0]);
            return int_v(o && sp->collides_with(*o, as_int(a[1]) != 0));
        }
        if (sig == "collidesWith(Ljavax/microedition/lcdui/game/TiledLayer;Z)Z") {
            auto* o = host_as<TiledLayer>(a[0]);
            return int_v(o && sp->collides_with(*o, as_int(a[1]) != 0));
        }
        if (sig == "collidesWith(Ljavax/microedition/lcdui/Image;IIZ)Z") {
            auto* o = host_as<Image>(a[0]);
            return int_v(o && sp->collides_with(*o, as_int(a[1]), as_int(a[2]), as_int(a[3]) != 0));
        }
        if (sig == "defineCollisionRectangle(IIII)V") {
            sp->define_collision_rectangle(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3]));
            return Value::null();
        }
        if (sig == "detectCollision([Z)Z") { return int_v(false); }
    }
    if (auto* tl = ho->as<TiledLayer>()) {
        if (sig == "paint(Ljavax/microedition/lcdui/Graphics;)V") {
            if (auto* g = host_as<Graphics>(a[0])) tl->paint(*g);
            return Value::null();
        }
        if (sig == "setPosition(II)V") { tl->set_position(as_int(a[0]), as_int(a[1])); return Value::null(); }
        if (sig == "getX()I") return Value(tl->x());
        if (sig == "getY()I") return Value(tl->y());
        if (sig == "getWidth()I") return Value(tl->width());
        if (sig == "getHeight()I") return Value(tl->height());
        if (sig == "setCell(IIIII)V") { return Value::null(); }
        if (sig == "getCell(I)I") return Value(0);
        if (sig == "fillCells(IIIIII)V") { return Value::null(); }
        if (sig == "setAnimatedTile(II)V") { return Value::null(); }
        if (sig == "getAnimatedTile(I)I") return Value(0);
    }
    if (auto* lm = ho->as<LayerManager>()) {
        if (sig == "append(Ljavax/microedition/lcdui/game/Layer;)V") {
            if (auto* l = host_as<Layer>(a[0])) lm->append(*l);
            return Value::null();
        }
        if (sig == "remove(Ljavax/microedition/lcdui/game/Layer;)V") {
            if (auto* l = host_as<Layer>(a[0])) lm->remove(*l);
            return Value::null();
        }
        if (sig == "insert(Ljavax/microedition/lcdui/game/Layer;I)V") { return Value::null(); }
        if (sig == "paint(Ljavax/microedition/lcdui/Graphics;II)V") {
            if (auto* g = host_as<Graphics>(a[0])) lm->paint(*g, as_int(a[1]), as_int(a[2]));
            return Value::null();
        }
        if (sig == "setViewWindow(IIII)V") { lm->set_view_window(as_int(a[0]), as_int(a[1]), as_int(a[2]), as_int(a[3])); return Value::null(); }
        if (sig == "getLayerAt(I)Ljavax/microedition/lcdui/game/Layer;") {
            return wrap("javax/microedition/lcdui/game/Layer",
                        std::shared_ptr<Layer>(&lm->get_layer_at(as_int(a[0])), [](Layer*) {}));
        }
        if (sig == "getSize()I") return Value(lm->size());
    }
    if (cls == "javax/microedition/rms/RecordStore") {
        auto handle = std::static_pointer_cast<JRecordStoreHandle>(ho->payload);
        if (!handle) return std::nullopt;
        if (sig == "closeRecordStore()V") { handle->close(); return Value::null(); }
        if (sig == "getName()Ljava/lang/String;") return make_jstring(java_format::from_utf8(handle->name()));
        // Everything below needs an open handle; a closed one throws RecordStoreNotOpenException.
        auto store = handle->store();
        if (sig == "getNumRecords()I") return Value(store->num_records());
        if (sig == "getSize()I") return Value(store->size());
        if (sig == "getSizeAvailable()I") return Value(store->size_available());
        if (sig == "getNextRecordID()I") return Value(store->next_record_id());
        if (sig == "getVersion()I") return Value(store->version());
        if (sig == "getLastModified()J") return Value(static_cast<std::int64_t>(store->last_modified()));
        if (sig == "getRecord(I)[B") return byte_array_value(store->get_record(as_int(a[0])));
        if (sig == "getRecord(I[BI)I") {
            auto rec = store->get_record(as_int(a[0]));
            if (a[1].is_null()) throw JavaThrow("java/lang/NullPointerException", "buf");
            auto* buf = dynamic_cast<ByteArray*>(a[1].as_ref().get());
            if (!buf) return Value(0);
            const int off = as_int(a[2]);
            if (off < 0 || static_cast<std::size_t>(off) + rec.size() > buf->data.size())
                throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", "buf");
            for (std::size_t i = 0; i < rec.size(); ++i) buf->data[static_cast<std::size_t>(off) + i] = static_cast<std::int8_t>(rec[i]);
            return Value(static_cast<std::int32_t>(rec.size()));
        }
        if (sig == "getRecordSize(I)I") return Value(store->record_size(as_int(a[0])));
        if (sig == "addRecord([BII)I") {
            auto bytes = bytes_from_value(a[0], as_int(a[1]), as_int(a[2]));
            return Value(store->add_record(&bytes, 0, static_cast<int>(bytes.size())));
        }
        if (sig == "setRecord(I[BII)V") {
            auto bytes = bytes_from_value(a[1], as_int(a[2]), as_int(a[3]));
            store->set_record(as_int(a[0]), &bytes, 0, static_cast<int>(bytes.size()));
            return Value::null();
        }
        if (sig == "deleteRecord(I)V") { store->delete_record(as_int(a[0])); return Value::null(); }
        if (sig == "addRecordListener(Ljavax/microedition/rms/RecordListener;)V") {
            if (a[0].is_null()) throw JavaThrow("java/lang/NullPointerException", "listener");
            // The observer runs MIDlet code; like the other canvas callbacks, its exceptions are dropped.
            handle->add_listener(a[0].as_ref().get(), [&vm, listener = a[0], self = recv](RecordEvent ev, int id) {
                const char* method = ev == RecordEvent::Added     ? "recordAdded"
                                     : ev == RecordEvent::Changed ? "recordChanged"
                                                                  : "recordDeleted";
                try {
                    vm.invoke_virtual_internal(182, listener, "javax/microedition/rms/RecordListener", method,
                                               "(Ljavax/microedition/rms/RecordStore;I)V", {self, Value(id)});
                } catch (const JavaThrow&) {
                } catch (const std::exception&) {
                }
            });
            return Value::null();
        }
        if (sig == "removeRecordListener(Ljavax/microedition/rms/RecordListener;)V") {
            if (!a[0].is_null()) handle->remove_listener(a[0].as_ref().get());
            return Value::null();
        }
        if (sig == "enumerateRecords(Ljavax/microedition/rms/RecordFilter;Ljavax/microedition/rms/RecordComparator;Z)Ljavax/microedition/rms/RecordEnumeration;") {
            JRecordEnumeration::Filter filter;
            JRecordEnumeration::Comparator comparator;
            if (!a[0].is_null()) {
                filter = [&vm, f = a[0]](const RecordBytes& r) {
                    return vm.invoke_virtual_internal(182, f, "javax/microedition/rms/RecordFilter", "matches",
                                                      "([B)Z", {byte_array_value(r)})
                               .as_int() != 0;
                };
            }
            if (!a[1].is_null()) {
                comparator = [&vm, c = a[1]](const RecordBytes& x, const RecordBytes& y) {
                    return vm.invoke_virtual_internal(182, c, "javax/microedition/rms/RecordComparator", "compare",
                                                      "([B[B)I", {byte_array_value(x), byte_array_value(y)})
                        .as_int();
                };
            }
            return wrap("javax/microedition/rms/RecordEnumeration",
                        std::make_shared<JRecordEnumeration>(store, std::move(filter), std::move(comparator),
                                                             as_int(a[2]) != 0, handle->alive()));
        }
    }
    if (cls == "javax/microedition/rms/RecordEnumeration") {
        auto en = std::static_pointer_cast<JRecordEnumeration>(ho->payload);
        if (!en) return std::nullopt;
        if (sig == "hasNextElement()Z") return int_v(en->has_next());
        if (sig == "hasPreviousElement()Z") return int_v(en->has_previous());
        if (sig == "nextRecordId()I") return Value(en->next_record_id());
        if (sig == "nextRecord()[B") return byte_array_value(en->next_record());
        if (sig == "previousRecordId()I") return Value(en->previous_record_id());
        if (sig == "previousRecord()[B") return byte_array_value(en->previous_record());
        if (sig == "numRecords()I") return Value(en->num_records());
        if (sig == "reset()V") { en->reset(); return Value::null(); }
        if (sig == "rebuild()V") { en->rebuild(); return Value::null(); }
        if (sig == "isKeptUpdated()Z") return int_v(en->is_kept_updated());
        if (sig == "keepUpdated(Z)V") { en->set_keep_updated(as_int(a[0]) != 0); return Value::null(); }
        if (sig == "destroy()V") { en->destroy(); return Value::null(); }
    }
    if ((cls.rfind("javax/microedition/io/", 0) == 0 || cls.rfind("java/io/", 0) == 0) &&
        (ho->as<JConnectionObj>() || ho->as<JStreamObj>())) {
        Value r;
        if (Libraries::try_invoke_virtual(recv, owner, name, desc, a, r)) return r;
    }
    if (auto* mid = ho->as<MidletStateHost>()) {
        if (sig == "notifyDestroyed()V") { mid->destroyed = true; return Value::null(); }
        if (sig == "notifyPaused()V") return Value::null();
        if (sig == "resumeRequest()V") return Value::null();
        if (sig == "getAppProperty(Ljava/lang/String;)Ljava/lang/String;") {
            if (a.empty() || a[0].is_null()) return Value::null();
            std::string key = ascii_arg(a[0]);
            const auto& props = active_app_properties();
            auto it = props.find(key);
            if (it == props.end()) {
                for (const auto& kv : props) {
                    if (kv.first.size() == key.size() &&
                        std::equal(kv.first.begin(), kv.first.end(), key.begin(),
                                   [](char x, char y) {
                                       return std::tolower(static_cast<unsigned char>(x)) ==
                                              std::tolower(static_cast<unsigned char>(y));
                                   })) {
                        return make_jstring(java_format::from_utf8(kv.second));
                    }
                }
                return Value::null();
            }
            return make_jstring(java_format::from_utf8(it->second));
        }
    }
    (void)vm;
    return std::nullopt;
}

}  // namespace microemu::interp
