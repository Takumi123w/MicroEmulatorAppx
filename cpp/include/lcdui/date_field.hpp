// Port of uwp-template/Lcdui/DateField.cs: javax.microedition.lcdui.DateField, a date, a time or
// both, edited inside a Form. LEFT and RIGHT choose the field; UP and DOWN change it.
#pragma once

#include <cstdint>
#include <string>

#include "lcdui/item.hpp"

namespace microemu::lcdui {

// Local date and time without a time zone. Month and year arithmetic clamps the day of month to
// the length of the target month, as .NET DateTime.AddMonths does.
struct CivilDateTime {
    int year = 1970;
    int month = 1;
    int day = 1;
    int hour = 0;
    int minute = 0;

    static CivilDateTime from_epoch_minutes(long long minutes);
    long long to_epoch_minutes() const;
    CivilDateTime add_days(long long n) const;
    CivilDateTime add_months(int n) const;
    CivilDateTime add_years(int n) const { return add_months(12 * n); }
    CivilDateTime add_hours(long long n) const;
    CivilDateTime add_minutes(long long n) const;
    static CivilDateTime now_local();
};

class DateField : public Item {
public:
    static constexpr int DATE = 1;
    static constexpr int TIME = 2;
    static constexpr int DATE_TIME = 3;

    // Throws std::invalid_argument for an unknown input mode.
    DateField(std::u16string label, int mode);

    Kind kind() const noexcept override { return Kind::DateField; }

    CivilDateTime date() const noexcept { return value_; }
    void set_date(const CivilDateTime& date);

    int input_mode() const noexcept { return mode_; }
    void set_input_mode(int mode);

    bool interactive() const override { return true; }
    void handle_tap(int local_x, int local_body_y, int width) override;
    bool handle_key(int key_code) override;

    int body_height(int width) const override;
    void paint_body(Graphics& g, int y, int width, bool focused) override;

private:
    static constexpr int PADDING = 3;

    int field_count() const noexcept { return mode_ == DATE ? 3 : (mode_ == TIME ? 2 : 5); }
    void adjust(int delta);
    CivilDateTime normalise(const CivilDateTime& v) const;
    std::u16string text() const;
    int field_start(int n) const;
    int field_length(int n) const;

    int mode_ = DATE;
    CivilDateTime value_;
    int field_ = 0;
};

}  // namespace microemu::lcdui
