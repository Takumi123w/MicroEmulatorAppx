#include "shell/text_key_map.hpp"

namespace microemu::shell {
namespace {

constexpr int kVkBack = 0x08;
constexpr int kVkEnter = 0x0D;
constexpr int kVkEscape = 0x1B;
constexpr int kVkSpace = 0x20;
constexpr int kVkLeft = 0x25;
constexpr int kVkRight = 0x27;
constexpr int kVkNumber0 = 0x30;
constexpr int kVkNumber9 = 0x39;
constexpr int kVkA = 0x41;
constexpr int kVkZ = 0x5A;
constexpr int kVkNumberPad0 = 0x60;
constexpr int kVkNumberPad9 = 0x69;

TextKeyAction cancel() { return {TextKeyKind::Cancel, 0}; }
TextKeyAction none() { return {TextKeyKind::None, 0}; }

}  // namespace

TextKeyAction text_key_action(int vk, bool shift_down) {
    if (vk == kVkEscape) return cancel();
    if (vk == kVkEnter) return {TextKeyKind::Enter, 0};
    if (vk == kVkBack) return {TextKeyKind::Backspace, 0};
    if (vk == kVkLeft) return {TextKeyKind::Left, 0};
    if (vk == kVkRight) return {TextKeyKind::Right, 0};
    if (vk == kVkSpace) return {TextKeyKind::Char, u' '};
    if (vk >= kVkA && vk <= kVkZ) {
        const char16_t base = shift_down ? u'A' : u'a';
        return {TextKeyKind::Char, static_cast<char16_t>(base + (vk - kVkA))};
    }
    if (vk >= kVkNumber0 && vk <= kVkNumber9) {
        return {TextKeyKind::Char, static_cast<char16_t>(u'0' + (vk - kVkNumber0))};
    }
    if (vk >= kVkNumberPad0 && vk <= kVkNumberPad9) {
        return {TextKeyKind::Char, static_cast<char16_t>(u'0' + (vk - kVkNumberPad0))};
    }
    return none();
}

}  // namespace microemu::shell
