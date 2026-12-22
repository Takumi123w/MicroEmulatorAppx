#include "lcdui/form.hpp"

#include <algorithm>
#include <cstdlib>
#include <stdexcept>

#include "lcdui/game_action.hpp"
#include "lcdui/item.hpp"

namespace microemu::lcdui {

namespace {
constexpr int SCROLL_STEP = 16;
}  // namespace

Form::Form(std::u16string title) : Screen(std::move(title)) {}

Form::Form(std::u16string title, const std::vector<Item*>& items) : Screen(std::move(title)) {
    for (Item* item : items) {
        if (item != nullptr) append(*item);
    }
}

int Form::append(Item& item) {
    insert(static_cast<int>(items_.size()), item);
    return static_cast<int>(items_.size()) - 1;
}

int Form::append(std::unique_ptr<Item> item) {
    owned_.push_back(std::move(item));
    return append(*owned_.back());
}

int Form::append(std::u16string str) {
    return append(std::make_unique<StringItem>(u"", std::move(str)));
}

void Form::insert(int item_num, Item& item) {
    if (item.owner() != nullptr) throw std::invalid_argument("item already belongs to a Form");
    if (item_num < 0 || item_num > static_cast<int>(items_.size())) {
        throw std::out_of_range("itemNum");
    }
    items_.insert(items_.begin() + item_num, &item);
    adopt(item);
    if (focus_ >= item_num) ++focus_;
    if (focus_ < 0) focus_first_interactive();
    repaint();
}

void Form::remove(int item_num) {
    Item& item = get(item_num);
    item.set_focused(false);
    release(item);
    items_.erase(items_.begin() + item_num);
    if (focus_ == item_num) focus_ = -1;
    else if (focus_ > item_num) --focus_;
    if (focus_ < 0) focus_first_interactive();
    repaint();
}

void Form::delete_all() {
    for (Item* item : items_) release(*item);
    items_.clear();
    scroll_ = 0;
    focus_ = -1;
    repaint();
}

Item& Form::get(int item_num) const {
    if (item_num < 0 || item_num >= static_cast<int>(items_.size())) {
        throw std::out_of_range("itemNum");
    }
    return *items_[static_cast<std::size_t>(item_num)];
}

void Form::set(int item_num, Item& item) {
    Item& old = get(item_num);
    if (&item != &old && item.owner() != nullptr) throw std::invalid_argument("item already belongs to a Form");
    release(old);
    items_[static_cast<std::size_t>(item_num)] = &item;
    adopt(item);
    repaint();
}

void Form::notify_item_state_changed(Item& item) {
    if (item_state_listener_ != nullptr) item_state_listener_->item_state_changed(item);
}

void Form::adopt(Item& item) {
    item.set_owner(this);
    item.set_host(this);
}

void Form::release(Item& item) {
    item.set_owner(nullptr);
    item.set_host(nullptr);
}

void Form::focus_first_interactive() {
    for (std::size_t i = 0; i < items_.size(); ++i) {
        if (items_[i]->interactive()) {
            set_focus_index(static_cast<int>(i));
            return;
        }
    }
}

void Form::set_focus_index(int index) {
    if (focus_ >= 0 && focus_ < static_cast<int>(items_.size())) items_[static_cast<std::size_t>(focus_)]->set_focused(false);
    focus_ = index;
    if (focus_ >= 0 && focus_ < static_cast<int>(items_.size())) items_[static_cast<std::size_t>(focus_)]->set_focused(true);
}

void Form::show_notify() {
    if (focus_ < 0) focus_first_interactive();
}

// Lays items out for the current width; two columns for LAYOUT_2 pairs.
std::vector<Form::Placed> Form::layout() const {
    std::vector<Placed> placed;
    int width = this->width();
    int half = width / 2;
    int y = 0;
    Item* pending = nullptr;
    for (Item* item : items_) {
        bool two = (item->layout() & Item::LAYOUT_2) != 0;
        if (two && pending == nullptr) {
            pending = item;
            continue;
        }
        if (two) {
            int row_h = std::max(pending->measure_height(half), item->measure_height(half));
            placed.push_back({pending, 0, y, half, row_h});
            placed.push_back({item, half, y, width - half, row_h});
            y += row_h;
            pending = nullptr;
            continue;
        }
        if (pending != nullptr) {
            int row_h = pending->measure_height(half);
            placed.push_back({pending, 0, y, half, row_h});
            y += row_h;
            pending = nullptr;
        }
        int h = item->measure_height(width);
        placed.push_back({item, 0, y, width, h});
        y += h;
    }
    if (pending != nullptr) {
        placed.push_back({pending, 0, y, half, pending->measure_height(half)});
    }
    return placed;
}

int Form::content_height(const std::vector<Placed>& placed) const {
    int h = 0;
    for (const Placed& p : placed) h = std::max(h, p.y + p.h);
    return h;
}

void Form::ensure_focus_visible(const std::vector<Placed>& placed) {
    if (focus_ < 0) return;
    Item* focused = items_[static_cast<std::size_t>(focus_)];
    for (const Placed& p : placed) {
        if (p.item != focused) continue;
        if (p.y < scroll_) scroll_ = p.y;
        else if (p.y + p.h > scroll_ + height()) scroll_ = p.y + p.h - height();
        break;
    }
}

void Form::clamp_scroll(const std::vector<Placed>& placed) {
    int max = std::max(0, content_height(placed) - height());
    scroll_ = std::max(0, std::min(max, scroll_));
}

Item* Form::focused_item() const {
    return (focus_ >= 0 && focus_ < static_cast<int>(items_.size())) ? items_[static_cast<std::size_t>(focus_)] : nullptr;
}

bool Form::handle_key(int key_code) {
    std::vector<Placed> placed = layout();
    int ga = GameAction::FromKeyCode(key_code);
    Item* focused = focused_item();

    if (focused != nullptr && focused->handle_key(key_code)) {
        ensure_focus_visible(placed);
        repaint();
        return true;
    }
    if (ga == GameAction::UP || ga == GameAction::DOWN) {
        int step = ga == GameAction::UP ? -1 : 1;
        for (int i = focus_ + step; i >= 0 && i < static_cast<int>(items_.size()); i += step) {
            if (!items_[static_cast<std::size_t>(i)]->interactive()) continue;
            set_focus_index(i);
            ensure_focus_visible(placed);
            repaint();
            return true;
        }
        scroll_ += step * SCROLL_STEP;
        clamp_scroll(placed);
        repaint();
        return true;
    }
    if (ga == GameAction::FIRE && focused != nullptr && focused->default_command() != nullptr) {
        dispatch_item_command(*focused, *focused->default_command());
        return true;
    }
    return false;
}

void Form::on_tick(long long ms) {
    for (Item* item : items_) item->on_tick(ms);
}

std::vector<const Command*> Form::soft_key_commands() const {
    Item* focused = focused_item();
    if (focused == nullptr || focused->commands().empty()) return Displayable::soft_key_commands();
    std::vector<const Command*> all = focused->commands();
    std::vector<const Command*> base = Displayable::soft_key_commands();
    all.insert(all.end(), base.begin(), base.end());
    return sort_by_priority(all);
}

void Form::dispatch_command(const Command& c) {
    Item* focused = focused_item();
    if (focused != nullptr && std::find(focused->commands().begin(), focused->commands().end(), &c) != focused->commands().end()) {
        dispatch_item_command(*focused, c);
        return;
    }
    Displayable::dispatch_command(c);
}

void Form::dispatch_item_command(Item& item, const Command& c) {
    if (ItemCommandListener* l = item.command_listener()) l->command_action(c, item);
}

void Form::on_pointer_pressed(int x, int y) {
    pointer_down_x_ = x;
    pointer_down_y_ = y;
    drag_start_scroll_ = scroll_;
    dragging_ = false;
    pointer_item_ = nullptr;

    int content_y = y + scroll_;
    for (const Placed& p : layout()) {
        if (x >= p.x && x < p.x + p.w && content_y >= p.y && content_y < p.y + p.h) {
            pointer_item_ = p.item;
            pointer_item_x_ = p.x;
            pointer_item_y_ = p.y;
            pointer_item_w_ = p.w;
            if (p.item->kind() == Item::Kind::Custom && content_y >= p.y + p.item->label_height()) {
                p.item->dispatch_pointer_pressed(x - p.x, content_y - (p.y + p.item->label_height()));
            }
            break;
        }
    }
}

void Form::on_pointer_dragged(int x, int y) {
    if (pointer_item_ != nullptr && pointer_item_->kind() == Item::Kind::Custom) {
        pointer_item_->dispatch_pointer_dragged(x - pointer_item_x_,
                                                (y + scroll_) - (pointer_item_y_ + pointer_item_->label_height()));
        return;
    }
    if (pointer_item_ != nullptr && pointer_item_->kind() == Item::Kind::Gauge && pointer_item_->interactive() &&
        std::abs(x - pointer_down_x_) > std::abs(y - pointer_down_y_) && std::abs(x - pointer_down_x_) > 4) {
        dragging_ = true;
        pointer_item_->handle_tap(x - pointer_item_x_, 0, pointer_item_w_);
        return;
    }
    if (!dragging_ && std::abs(y - pointer_down_y_) > 4) dragging_ = true;
    if (dragging_) {
        scroll_ = drag_start_scroll_ - (y - pointer_down_y_);
        clamp_scroll(layout());
        repaint();
    }
}

void Form::on_pointer_released(int x, int y) {
    if (pointer_item_ != nullptr && pointer_item_->kind() == Item::Kind::Custom) {
        pointer_item_->dispatch_pointer_released(x - pointer_item_x_,
                                                 (y + scroll_) - (pointer_item_y_ + pointer_item_->label_height()));
        pointer_item_ = nullptr;
        return;
    }
    if (dragging_) {
        dragging_ = false;
        pointer_item_ = nullptr;
        return;
    }
    pointer_item_ = nullptr;

    std::vector<Placed> placed = layout();
    int content_y = y + scroll_;
    for (const Placed& p : placed) {
        if (x < p.x || x >= p.x + p.w || content_y < p.y || content_y >= p.y + p.h) continue;
        int local_x = x - p.x;
        int local_body_y = content_y - (p.y + p.item->label_height());
        Item::Kind k = p.item->kind();
        if (p.item->interactive()) {
            auto it = std::find(items_.begin(), items_.end(), p.item);
            if (it != items_.end()) set_focus_index(static_cast<int>(it - items_.begin()));
            p.item->handle_tap(local_x, local_body_y, p.w);
            if (p.item->is_editable()) request_text_input(p.item);
            else dismiss_text_input();
            if (p.item->default_command() != nullptr && k != Item::Kind::TextField && k != Item::Kind::ChoiceGroup &&
                k != Item::Kind::Gauge && k != Item::Kind::DateField) {
                dispatch_item_command(*p.item, *p.item->default_command());
            }
            ensure_focus_visible(placed);
            repaint();
        } else {
            dismiss_text_input();
            if (p.item->default_command() != nullptr) dispatch_item_command(*p.item, *p.item->default_command());
        }
        return;
    }
    dismiss_text_input();
}

void Form::paint(Graphics& g) {
    std::vector<Placed> placed = layout();
    clamp_scroll(placed);
    Item* focused = focused_item();
    for (const Placed& p : placed) {
        int y = p.y - scroll_;
        if (y + p.h <= 0 || y >= height()) continue;
        bool is_focused = focused != nullptr && p.item == focused;
        g.translate(p.x, 0);
        p.item->paint_at(g, y, p.w, is_focused);
        g.translate(-p.x, 0);
    }
}

}  // namespace microemu::lcdui
