#include "lcdui/text_editor.hpp"

#include <algorithm>
#include <stdexcept>
#include <string_view>

#include "lcdui/game_action.hpp"

namespace microemu::lcdui {

namespace {

constexpr long long MULTI_TAP_TIMEOUT_MS = 1000;

// Characters for keys 0-9, in tap order.
constexpr std::u16string_view TAPS[] = {
    u" 0", u".,?!'\"-()@/:_1", u"abc2", u"def3", u"ghi4",
    u"jkl5", u"mno6", u"pqrs7", u"tuv8", u"wxyz9",
};

bool allowed_in(int mode, char16_t c) {
    bool digit = c >= u'0' && c <= u'9';
    switch (mode) {
        case TextEditor::NUMERIC: return digit;
        case TextEditor::DECIMAL: return digit || c == u'.' || c == u'-';
        case TextEditor::PHONENUMBER: return digit || c == u'+' || c == u'*' || c == u'#';
        default: return true;
    }
}

}  // namespace

TextEditor::TextEditor(std::u16string text, int max_size, int constraints)
    : text_(), max_size_(max_size), constraints_(constraints) {
    if (max_size <= 0) throw std::invalid_argument("maxSize must be positive");
    check_constraints(constraints);
    set_text(std::move(text));
}

void TextEditor::check_constraints(int constraints) {
    int mode = constraints & CONSTRAINT_MASK;
    if (mode > DECIMAL) throw std::invalid_argument("bad constraints");
}

bool TextEditor::allowed(char16_t c) const {
    return allowed_in(constraints_ & CONSTRAINT_MASK, c);
}

void TextEditor::set_text(std::u16string text) {
    if (text.size() > static_cast<std::size_t>(max_size_)) {
        throw std::invalid_argument("text is longer than the maximum size");
    }
    for (char16_t c : text) {
        if (!allowed(c)) throw std::invalid_argument("character not allowed");
    }
    text_ = std::move(text);
    caret_ = static_cast<int>(text_.size());
    reset_tap();
}

void TextEditor::insert(std::u16string_view src, int position) {
    if (position < 0 || position > static_cast<int>(text_.size())) throw std::out_of_range("position");
    if (text_.size() + src.size() > static_cast<std::size_t>(max_size_)) {
        throw std::invalid_argument("text would exceed the maximum size");
    }
    for (char16_t c : src) {
        if (!allowed(c)) throw std::invalid_argument("character not allowed");
    }
    text_.insert(static_cast<std::size_t>(position), src);
    if (caret_ >= position) caret_ += static_cast<int>(src.size());
    reset_tap();
}

void TextEditor::remove(int offset, int length) {
    if (offset < 0 || length < 0 || offset + length > static_cast<int>(text_.size())) {
        throw std::out_of_range("offset");
    }
    text_.erase(static_cast<std::size_t>(offset), static_cast<std::size_t>(length));
    if (caret_ > static_cast<int>(text_.size())) caret_ = static_cast<int>(text_.size());
    else if (caret_ > offset) caret_ = std::max(offset, caret_ - length);
    reset_tap();
}

void TextEditor::set_max_size(int max_size) {
    if (max_size <= 0) throw std::invalid_argument("maxSize must be positive");
    max_size_ = max_size;
    if (static_cast<int>(text_.size()) > max_size) text_.resize(static_cast<std::size_t>(max_size));
    if (caret_ > static_cast<int>(text_.size())) caret_ = static_cast<int>(text_.size());
}

void TextEditor::set_constraints(int constraints) {
    check_constraints(constraints);
    int mode = constraints & CONSTRAINT_MASK;
    for (char16_t c : text_) {
        if (!allowed_in(mode, c)) throw std::invalid_argument("current text does not fit the new constraints");
    }
    constraints_ = constraints;
}

void TextEditor::move_caret(int delta) {
    caret_ = std::max(0, std::min(static_cast<int>(text_.size()), caret_ + delta));
    reset_tap();
}

void TextEditor::set_caret(int position) {
    if (position < 0 || position > static_cast<int>(text_.size())) throw std::out_of_range("position");
    caret_ = position;
    reset_tap();
}

void TextEditor::advance(long long ms) {
    if (since_tap_ < 0x7FFFFFFFFFFFFFFFLL - ms) since_tap_ += ms;
}

bool TextEditor::type(int key_code) {
    std::u16string_view seq;
    if (key_code >= GameAction::KEY_NUM0 && key_code <= GameAction::KEY_NUM9) {
        seq = TAPS[key_code - GameAction::KEY_NUM0];
    } else if (key_code == GameAction::KEY_STAR) {
        seq = u"*";
    } else if (key_code == GameAction::KEY_POUND) {
        seq = u"#";
    } else {
        return false;
    }

    std::u16string chars;
    for (char16_t c : seq) {
        if (allowed(c)) chars.push_back(c);
    }
    if (chars.empty()) return false;

    if (key_code == last_key_ && since_tap_ < MULTI_TAP_TIMEOUT_MS && caret_ > 0) {
        tap_index_ = (tap_index_ + 1) % static_cast<int>(chars.size());
        text_[static_cast<std::size_t>(caret_ - 1)] = chars[static_cast<std::size_t>(tap_index_)];
        since_tap_ = 0;
        return true;
    }
    if (static_cast<int>(text_.size()) >= max_size_) return false;
    text_.insert(text_.begin() + caret_, chars[0]);
    ++caret_;
    last_key_ = key_code;
    tap_index_ = 0;
    since_tap_ = 0;
    return true;
}

bool TextEditor::apply_host_text(std::u16string_view raw, int caret_pos) {
    if ((constraints_ & UNEDITABLE) != 0) return false;
    std::u16string filtered;
    for (char16_t c : raw) {
        if (allowed(c) && static_cast<int>(filtered.size()) < max_size_) filtered.push_back(c);
    }
    int clamped = std::max(0, std::min(static_cast<int>(filtered.size()), caret_pos));
    bool changed = filtered != text_;
    text_ = std::move(filtered);
    caret_ = clamped;
    reset_tap();
    return changed;
}

bool TextEditor::insert_char(char16_t c) {
    if ((constraints_ & UNEDITABLE) != 0) return false;
    if (!allowed(c) || static_cast<int>(text_.size()) >= max_size_) return false;
    text_.insert(text_.begin() + caret_, c);
    ++caret_;
    reset_tap();
    return true;
}

bool TextEditor::backspace() {
    if ((constraints_ & UNEDITABLE) != 0) return false;
    if (caret_ <= 0 || text_.empty()) return false;
    text_.erase(static_cast<std::size_t>(caret_ - 1), 1);
    --caret_;
    reset_tap();
    return true;
}

std::u16string TextEditor::display() const {
    if ((constraints_ & PASSWORD) != 0) return std::u16string(text_.size(), u'*');
    return text_;
}

}  // namespace microemu::lcdui
