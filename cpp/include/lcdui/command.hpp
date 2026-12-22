// Port of uwp-template/Lcdui/Command.cs: javax.microedition.lcdui.Command (label, type, priority).
#pragma once

#include <string>

namespace microemu::lcdui {

class Displayable;
class Item;

class Command {
public:
    static constexpr int SCREEN = 1;
    static constexpr int BACK = 2;
    static constexpr int CANCEL = 3;
    static constexpr int OK = 4;
    static constexpr int HELP = 5;
    static constexpr int STOP = 6;
    static constexpr int EXIT = 7;
    static constexpr int ITEM = 8;

    Command(std::u16string label, int command_type, int priority)
        : Command(label, label, command_type, priority) {}

    Command(std::u16string short_label, std::u16string long_label, int command_type, int priority)
        : label_(std::move(short_label)), long_label_(std::move(long_label)),
          command_type_(command_type), priority_(priority) {}

    const std::u16string& label() const noexcept { return label_; }
    const std::u16string& short_label() const noexcept { return label_; }
    const std::u16string& long_label() const noexcept { return long_label_; }
    int command_type() const noexcept { return command_type_; }
    int priority() const noexcept { return priority_; }

private:
    std::u16string label_;
    std::u16string long_label_;
    int command_type_;
    int priority_;
};

// Screen-level command listener (MIDP CommandListener).
class CommandListener {
public:
    virtual ~CommandListener() = default;
    virtual void command_action(const Command& command, Displayable& displayable) = 0;
};

// Item-level command listener (MIDP ItemCommandListener).
class ItemCommandListener {
public:
    virtual ~ItemCommandListener() = default;
    virtual void command_action(const Command& command, Item& item) = 0;
};

// Item-level state listener (MIDP ItemStateListener).
class ItemStateListener {
public:
    virtual ~ItemStateListener() = default;
    virtual void item_state_changed(Item& item) = 0;
};

}  // namespace microemu::lcdui
