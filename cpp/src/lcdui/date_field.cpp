#include "lcdui/date_field.hpp"

#include <algorithm>
#include <cstdlib>
#include <ctime>
#include <stdexcept>

#include "lcdui/game_action.hpp"

namespace microemu::lcdui {

namespace {

constexpr std::uint32_t kBlack = 0xFF000000u;

bool is_leap(int y) { return (y % 4 == 0 && y % 100 != 0) || y % 400 == 0; }

int days_in_month(int y, int m) {
    static const int days[] = {31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31};
    return m == 2 && is_leap(y) ? 29 : days[m - 1];
}

// Days since 1970-01-01 for a civil date (Howard Hinnant's algorithm).
long long days_from_civil(long long y, unsigned m, unsigned d) {
    y -= m <= 2 ? 1 : 0;
    const long long era = (y >= 0 ? y : y - 399) / 400;
    const unsigned yoe = static_cast<unsigned>(y - era * 400);
    const unsigned doy = (153 * (m > 2 ? m - 3 : m + 9) + 2) / 5 + d - 1;
    const unsigned doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    return era * 146097 + static_cast<long long>(doe) - 719468;
}

void civil_from_days(long long z, int& y, int& m, int& d) {
    z += 719468;
    const long long era = (z >= 0 ? z : z - 146096) / 146097;
    const unsigned doe = static_cast<unsigned>(z - era * 146097);
    const unsigned yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
    const long long yy = static_cast<long long>(yoe) + era * 400;
    const unsigned doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    const unsigned mp = (5 * doy + 2) / 153;
    d = static_cast<int>(doy - (153 * mp + 2) / 5 + 1);
    m = static_cast<int>(mp < 10 ? mp + 3 : mp - 9);
    y = static_cast<int>(yy + (m <= 2 ? 1 : 0));
}

void pad(std::u16string& out, long long value, int width) {
    std::string digits = std::to_string(value < 0 ? -value : value);
    while (static_cast<int>(digits.size()) < width) digits.insert(digits.begin(), '0');
    for (char c : digits) out.push_back(static_cast<char16_t>(c));
}

}  // namespace

CivilDateTime CivilDateTime::from_epoch_minutes(long long minutes) {
    long long days = minutes >= 0 ? minutes / 1440 : (minutes - 1439) / 1440;
    long long rem = minutes - days * 1440;
    CivilDateTime out;
    civil_from_days(days, out.year, out.month, out.day);
    out.hour = static_cast<int>(rem / 60);
    out.minute = static_cast<int>(rem % 60);
    return out;
}

long long CivilDateTime::to_epoch_minutes() const {
    return days_from_civil(year, static_cast<unsigned>(month), static_cast<unsigned>(day)) * 1440 + hour * 60 + minute;
}

CivilDateTime CivilDateTime::add_days(long long n) const {
    return from_epoch_minutes(to_epoch_minutes() + n * 1440);
}

CivilDateTime CivilDateTime::add_months(int n) const {
    int total = year * 12 + (month - 1) + n;
    CivilDateTime out = *this;
    out.year = total >= 0 ? total / 12 : (total - 11) / 12;
    out.month = total - out.year * 12 + 1;
    int max_day = days_in_month(out.year, out.month);
    if (out.day > max_day) out.day = max_day;
    return out;
}

CivilDateTime CivilDateTime::add_hours(long long n) const {
    return from_epoch_minutes(to_epoch_minutes() + n * 60);
}

CivilDateTime CivilDateTime::add_minutes(long long n) const {
    return from_epoch_minutes(to_epoch_minutes() + n);
}

CivilDateTime CivilDateTime::now_local() {
    std::time_t t = std::time(nullptr);
    std::tm local{};
#if defined(_WIN32)
    localtime_s(&local, &t);
#else
    localtime_r(&t, &local);
#endif
    CivilDateTime out;
    out.year = local.tm_year + 1900;
    out.month = local.tm_mon + 1;
    out.day = local.tm_mday;
    out.hour = local.tm_hour;
    out.minute = local.tm_min;
    return out;
}

DateField::DateField(std::u16string label, int mode) : Item(std::move(label)) {
    set_input_mode(mode);
    value_ = normalise(CivilDateTime::now_local());
}

// Keeps only the parts the current mode shows: DATE drops the time, TIME pins the date to 1970-01-01.
CivilDateTime DateField::normalise(const CivilDateTime& v) const {
    CivilDateTime out = v;
    if (mode_ == DATE) {
        out.hour = 0;
        out.minute = 0;
    } else if (mode_ == TIME) {
        out.year = 1970;
        out.month = 1;
        out.day = 1;
    }
    return out;
}

void DateField::set_date(const CivilDateTime& date) {
    value_ = normalise(date);
    changed();
}

void DateField::set_input_mode(int mode) {
    if (mode != DATE && mode != TIME && mode != DATE_TIME) throw std::invalid_argument("bad input mode");
    mode_ = mode;
    field_ = 0;
    value_ = normalise(value_);
    changed();
}

std::u16string DateField::text() const {
    std::u16string out;
    if (mode_ == DATE || mode_ == DATE_TIME) {
        pad(out, value_.year, 4);
        out.push_back(u'-');
        pad(out, value_.month, 2);
        out.push_back(u'-');
        pad(out, value_.day, 2);
    }
    if (mode_ == DATE_TIME) out.push_back(u' ');
    if (mode_ == TIME || mode_ == DATE_TIME) {
        pad(out, value_.hour, 2);
        out.push_back(u':');
        pad(out, value_.minute, 2);
    }
    return out;
}

int DateField::field_start(int n) const {
    static const int date_starts[] = {8, 5, 0};
    static const int time_starts[] = {0, 3};
    static const int both_starts[] = {8, 5, 0, 11, 14};
    if (mode_ == DATE) return date_starts[n];
    if (mode_ == TIME) return time_starts[n];
    return both_starts[n];
}

int DateField::field_length(int n) const {
    // The year is the only four-character field, and it is the third date field in DATE mode too.
    return ((mode_ == DATE || mode_ == DATE_TIME) && n == 2) ? 4 : 2;
}

void DateField::handle_tap(int local_x, int local_body_y, int width) {
    (void)local_body_y;
    (void)width;
    const Font& font = Font::default_font();
    std::u16string t = text();
    int best = field_;
    int best_dist = 0x7FFFFFFF;
    for (int i = 0; i < field_count(); ++i) {
        int start = field_start(i);
        int end = start + field_length(i);
        int x0 = PADDING + 1 + font.string_width(std::u16string_view(t).substr(0, static_cast<std::size_t>(start)));
        int x1 = PADDING + 1 + font.string_width(std::u16string_view(t).substr(0, static_cast<std::size_t>(end)));
        int mid = (x0 + x1) / 2;
        int dist = std::abs(local_x - mid);
        if (dist < best_dist) {
            best_dist = dist;
            best = i;
        }
    }
    if (best != field_) {
        field_ = best;
        changed();
    }
}

bool DateField::handle_key(int key_code) {
    int ga = GameAction::FromKeyCode(key_code);
    if (ga == GameAction::LEFT) {
        if (field_ == 0) return false;
        --field_;
    } else if (ga == GameAction::RIGHT) {
        if (field_ >= field_count() - 1) return false;
        ++field_;
    } else if (ga == GameAction::UP || ga == GameAction::DOWN) {
        adjust(ga == GameAction::UP ? 1 : -1);
        notify_state_changed();
    } else {
        return false;
    }
    changed();
    return true;
}

void DateField::adjust(int delta) {
    CivilDateTime v = value_;
    if (mode_ == DATE) {
        if (field_ == 0) v = v.add_days(delta);
        else if (field_ == 1) v = v.add_months(delta);
        else v = v.add_years(delta);
    } else if (mode_ == TIME) {
        v = field_ == 0 ? v.add_hours(delta) : v.add_minutes(delta);
    } else {
        switch (field_) {
            case 0: v = v.add_days(delta); break;
            case 1: v = v.add_months(delta); break;
            case 2: v = v.add_years(delta); break;
            case 3: v = v.add_hours(delta); break;
            default: v = v.add_minutes(delta); break;
        }
    }
    value_ = normalise(v);
}

int DateField::body_height(int width) const {
    (void)width;
    return Font::default_font().height() + 2 * PADDING + 2;
}

void DateField::paint_body(Graphics& g, int y, int width, bool focused) {
    const Font& font = Font::default_font();
    int box_h = font.height() + 2 * PADDING;
    g.set_argb_color(kBlack);
    g.draw_rect(0, y, width - 1, box_h);
    g.set_font(font);
    std::u16string t = text();
    g.draw_string(t, PADDING + 1, y + PADDING, Graphics::LEFT | Graphics::TOP);
    if (focused) {
        // Underline the field being edited.
        int start = field_start(field_);
        int end = start + field_length(field_);
        int x0 = PADDING + 1 + font.string_width(std::u16string_view(t).substr(0, static_cast<std::size_t>(start)));
        int x1 = PADDING + 1 + font.string_width(std::u16string_view(t).substr(0, static_cast<std::size_t>(end)));
        g.fill_rect(x0, y + box_h - 2, std::max(1, x1 - x0), 1);
    }
}

}  // namespace microemu::lcdui
