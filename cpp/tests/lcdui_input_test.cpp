// Checks for TextEditor / TextField / TextBox, ChoiceGroup and DateField (calendar arithmetic).
#include "lcdui/choice_group.hpp"
#include "lcdui/date_field.hpp"
#include "lcdui/game_action.hpp"
#include "lcdui/text_editor.hpp"
#include "lcdui/text_field.hpp"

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
static bool throws_any(F f) {
    try {
        f();
    } catch (const std::exception&) {
        return true;
    }
    return false;
}

namespace {

void test_multi_tap() {
    TextEditor e(u"", 20, TextEditor::ANY);
    CHECK(e.type(GameAction::KEY_NUM2));        // 'a'
    CHECK(e.text() == u"a");
    CHECK(e.type(GameAction::KEY_NUM2));        // repeat within 1s cycles to 'b'
    CHECK(e.text() == u"b");
    e.advance(1500);                            // timeout passed, so the next press types a new char
    CHECK(e.type(GameAction::KEY_NUM2));
    CHECK(e.text() == u"ba");
}

void test_constraints() {
    TextEditor n(u"12", 10, TextEditor::NUMERIC);
    CHECK(!n.insert_char(u'a'));                // letters refused under NUMERIC
    CHECK(n.insert_char(u'3'));
    CHECK(n.text() == u"123");
    CHECK(!n.type(GameAction::KEY_STAR));       // '*' not allowed under NUMERIC
    CHECK(throws_any([] { TextEditor bad(u"abc", 10, TextEditor::NUMERIC); }));
    CHECK(throws_any([] { TextEditor bad(u"1", 10, 99); }));  // unknown constraint mode
    TextEditor locked(u"x", 10, TextEditor::UNEDITABLE);
    CHECK(!locked.insert_char(u'y'));
    CHECK(!locked.backspace());
    TextEditor pw(u"secret", 10, TextEditor::PASSWORD);
    CHECK(pw.display() == u"******");
    CHECK(pw.text() == u"secret");
    CHECK(throws_any([&] { n.set_constraints(TextEditor::NUMERIC); }) == false);  // digits fit
    TextEditor mixed(u"ab", 10, TextEditor::ANY);
    CHECK(throws_any([&] { mixed.set_constraints(TextEditor::NUMERIC); }));
}

void test_text_field_host_text() {
    TextField f(u"name", u"", 5, TextEditor::ANY);
    CHECK(f.apply_host_text(u"hello world", 3));  // clamped to max size 5, caret 3
    CHECK(f.string() == u"hello");
    CHECK(f.caret_position() == 3);
    CHECK(f.is_editable());
    TextField ro(u"ro", u"x", 5, TextField::UNEDITABLE);
    CHECK(!ro.is_editable());
}

void test_calendar() {
    CivilDateTime epoch = CivilDateTime::from_epoch_minutes(0);
    CHECK(epoch.year == 1970 && epoch.month == 1 && epoch.day == 1 && epoch.hour == 0);
    // Day of month clamps when the target month is shorter (.NET AddMonths behaviour).
    CivilDateTime jan31{2026, 1, 31, 0, 0};
    CHECK(jan31.add_months(1).month == 2 && jan31.add_months(1).day == 28);
    // Leap day clamps on a non-leap year (AddYears).
    CivilDateTime leap{2024, 2, 29, 0, 0};
    CHECK(leap.add_years(1).year == 2025 && leap.add_years(1).day == 28);
    // Adding hours carries into the next day.
    CivilDateTime late{2026, 12, 31, 23, 30};
    CivilDateTime carried = late.add_hours(1);
    CHECK(carried.year == 2027 && carried.month == 1 && carried.day == 1 && carried.hour == 0 && carried.minute == 30);
    // Round trip through epoch minutes, including dates before 1970.
    CivilDateTime before{1969, 12, 31, 12, 0};
    CHECK(CivilDateTime::from_epoch_minutes(before.to_epoch_minutes()).day == 31);
    CHECK(CivilDateTime::from_epoch_minutes(before.to_epoch_minutes()).hour == 12);
}

void test_date_field_modes() {
    DateField d(u"when", DateField::DATE);
    CHECK(d.input_mode() == DateField::DATE);
    CHECK(throws_any([] { DateField bad(u"x", 9); }));
    d.set_date(CivilDateTime{2026, 3, 15, 10, 45});
    CHECK(d.date().hour == 0 && d.date().minute == 0);  // DATE drops the time part
    DateField t(u"at", DateField::TIME);
    t.set_date(CivilDateTime{2026, 3, 15, 10, 45});
    CHECK(t.date().year == 1970 && t.date().hour == 10 && t.date().minute == 45);
}

void test_choice_group_selection() {
    ChoiceGroup radio(u"r", ChoiceGroup::EXCLUSIVE);
    radio.append(u"a", nullptr);
    radio.append(u"b", nullptr);
    radio.set_selected_index(0, true);
    radio.set_selected_index(1, true);
    CHECK(!radio.is_selected(0) && radio.is_selected(1));  // EXCLUSIVE clears the others
    CHECK(radio.selected_index() == 1);

    ChoiceGroup multi(u"m", ChoiceGroup::MULTIPLE);
    multi.append(u"x", nullptr);
    multi.append(u"y", nullptr);
    multi.set_selected_index(0, true);
    multi.set_selected_index(1, true);
    CHECK(multi.is_selected(0) && multi.is_selected(1));  // MULTIPLE keeps both
    CHECK(throws_any([&] { (void)multi.selected_index(); }));
    CHECK(throws_any([&] { (void)radio.get_string(9); }));
}

}  // namespace

int main() {
    test_multi_tap();
    test_constraints();
    test_text_field_host_text();
    test_calendar();
    test_date_field_modes();
    test_choice_group_selection();
    if (failures == 0) std::puts("lcdui input checks passed");
    return failures == 0 ? 0 : 1;
}
