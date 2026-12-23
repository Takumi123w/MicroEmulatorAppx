#include "interp/java_util.hpp"

#include <algorithm>
#include <charconv>
#include <chrono>
#include <cstdlib>
#include <sstream>

#include "interp/java_format.hpp"
#include "interp/java_throw.hpp"
#include "interp/libraries.hpp"
#include "interp/vm.hpp"

namespace microemu::interp {

namespace {

// Days since 1970-01-01 (Howard Hinnant's civil calendar algorithms, valid for all Java years).
std::int64_t days_from_civil(int y, unsigned m, unsigned d) noexcept {
    y -= m <= 2;
    const std::int64_t era = (y >= 0 ? y : y - 399) / 400;
    const unsigned yoe = static_cast<unsigned>(y - era * 400);
    const unsigned doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
    const unsigned doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    return era * 146097 + static_cast<std::int64_t>(doe) - 719468;
}

struct CivilDate {
    int year;
    unsigned month;
    unsigned day;
};

CivilDate civil_from_days(std::int64_t z) noexcept {
    z += 719468;
    const std::int64_t era = (z >= 0 ? z : z - 146096) / 146097;
    const unsigned doe = static_cast<unsigned>(z - era * 146097);
    const unsigned yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
    const std::int64_t y = static_cast<std::int64_t>(yoe) + era * 400;
    const unsigned doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    const unsigned mp = (5 * doy + 2) / 153;
    const unsigned d = doy - (153 * mp + 2) / 5 + 1;
    const unsigned m = mp + (mp < 10 ? 3 : -9);
    return {static_cast<int>(y + (m <= 2)), m, d};
}

int day_of_week(std::int64_t days_since_epoch) noexcept {
    // 1970-01-01 was Thursday (4 in Java's SUNDAY=1..SATURDAY=7).
    return static_cast<int>(((days_since_epoch + 4) % 7 + 7) % 7) + 1;
}

int day_of_year(int y, unsigned m, unsigned d) noexcept {
    return static_cast<int>(days_from_civil(y, m, d) - days_from_civil(y, 1, 1)) + 1;
}

bool is_leap_year(int y) noexcept {
    return (y % 4 == 0 && y % 100 != 0) || (y % 400 == 0);
}

int days_in_month(int y, unsigned m) noexcept {
    static const int kDays[12] = {31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31};
    if (m == 2 && is_leap_year(y)) return 29;
    return (m >= 1 && m <= 12) ? kDays[m - 1] : 30;
}

std::int64_t current_time_millis() {
    return std::chrono::duration_cast<std::chrono::milliseconds>(
               std::chrono::system_clock::now().time_since_epoch()).count();
}

std::int64_t make_time(int y, unsigned mo, unsigned d, int h, int mi, int s, int ms) noexcept {
    return days_from_civil(y, mo, d) * 86400000LL +
           (static_cast<std::int64_t>(h) * 3600000LL + static_cast<std::int64_t>(mi) * 60000LL +
            static_cast<std::int64_t>(s) * 1000LL + ms);
}

const std::map<std::string, int>& calendar_constants() {
    static const std::map<std::string, int> k = {
        {"ERA", 0}, {"YEAR", 1}, {"MONTH", 2}, {"WEEK_OF_YEAR", 3}, {"WEEK_OF_MONTH", 4},
        {"DATE", 5}, {"DAY_OF_MONTH", 5}, {"DAY_OF_YEAR", 6}, {"DAY_OF_WEEK", 7},
        {"DAY_OF_WEEK_IN_MONTH", 8}, {"AM_PM", 9}, {"HOUR", 10}, {"HOUR_OF_DAY", 11},
        {"MINUTE", 12}, {"SECOND", 13}, {"MILLISECOND", 14}, {"ZONE_OFFSET", 15}, {"DST_OFFSET", 16},
        {"SUNDAY", 1}, {"MONDAY", 2}, {"TUESDAY", 3}, {"WEDNESDAY", 4}, {"THURSDAY", 5},
        {"FRIDAY", 6}, {"SATURDAY", 7},
        {"JANUARY", 0}, {"FEBRUARY", 1}, {"MARCH", 2}, {"APRIL", 3}, {"MAY", 4}, {"JUNE", 5},
        {"JULY", 6}, {"AUGUST", 7}, {"SEPTEMBER", 8}, {"OCTOBER", 9}, {"NOVEMBER", 10},
        {"DECEMBER", 11}, {"UNDECIMBER", 12}, {"AM", 0}, {"PM", 1},
    };
    return k;
}

bool parse_int_part(const std::string& s, int& out) {
    int v = 0;
    auto [ptr, ec] = std::from_chars(s.data(), s.data() + s.size(), v);
    if (ec != std::errc{} || ptr != s.data() + s.size()) return false;
    out = v;
    return true;
}

}  // namespace

JTimeZoneObj::JTimeZoneObj(std::string tz_id, std::int32_t offset_ms)
    : id(tz_id.empty() ? "UTC" : std::move(tz_id)), raw_offset_ms(offset_ms) {}

std::shared_ptr<JTimeZoneObj> JTimeZoneObj::default_zone() {
    std::time_t now = std::time(nullptr);
    std::tm gm_buf{};
    std::tm lt_buf{};
#if defined(_WIN32)
    gmtime_s(&gm_buf, &now);
    localtime_s(&lt_buf, &now);
#else
    gmtime_r(&now, &gm_buf);
    localtime_r(&now, &lt_buf);
#endif
    gm_buf.tm_isdst = lt_buf.tm_isdst;
    const std::time_t gm_as_local = std::mktime(&gm_buf);
    std::int32_t offset = static_cast<std::int32_t>(now - gm_as_local) * 1000;
    return std::make_shared<JTimeZoneObj>("UTC", offset);
}

std::shared_ptr<JTimeZoneObj> JTimeZoneObj::from_id(const std::string& tz_id) {
    if (tz_id.empty() || tz_id == "UTC" || tz_id == "GMT") {
        return std::make_shared<JTimeZoneObj>("GMT", 0);
    }
    if (tz_id.rfind("GMT+", 0) == 0 || tz_id.rfind("GMT-", 0) == 0) {
        int sign = tz_id[3] == '-' ? -1 : 1;
        std::string rest = tz_id.substr(4);
        int hrs = 0, mins = 0;
        auto colon = rest.find(':');
        if (colon != std::string::npos) {
            parse_int_part(rest.substr(0, colon), hrs);
            parse_int_part(rest.substr(colon + 1), mins);
        } else {
            parse_int_part(rest, hrs);
        }
        return std::make_shared<JTimeZoneObj>(tz_id, sign * (hrs * 60 + mins) * 60000);
    }
    return std::make_shared<JTimeZoneObj>(tz_id, 0);
}

JCalendarObj::JCalendarObj(std::shared_ptr<JTimeZoneObj> tz)
    : time_millis(current_time_millis()), zone(tz ? std::move(tz) : JTimeZoneObj::default_zone()) {}

int JCalendarObj::get_field(int field) const {
    std::int64_t local_ms = time_millis + zone->raw_offset_ms;
    std::int64_t days = local_ms / 86400000LL;
    std::int64_t rem = local_ms % 86400000LL;
    if (rem < 0) { rem += 86400000LL; --days; }
    int h = static_cast<int>(rem / 3600000LL);
    int mi = static_cast<int>((rem / 60000LL) % 60);
    int s = static_cast<int>((rem / 1000LL) % 60);
    int ms = static_cast<int>(rem % 1000LL);
    CivilDate cd = civil_from_days(days);
    switch (field) {
        case 0: return 1;  // ERA = AD
        case 1: return cd.year;
        case 2: return static_cast<int>(cd.month) - 1;
        case 3: {  // WEEK_OF_YEAR (first day = Sunday, minimal = 1)
            int doy = day_of_year(cd.year, cd.month, cd.day);
            int jan1_dow = day_of_week(days_from_civil(cd.year, 1, 1));
            return (doy + jan1_dow - 2) / 7 + 1;
        }
        case 4: {  // WEEK_OF_MONTH
            int dom = static_cast<int>(cd.day);
            int first_dow = day_of_week(days_from_civil(cd.year, cd.month, 1));
            return (dom + first_dow - 2) / 7 + 1;
        }
        case 5: return static_cast<int>(cd.day);
        case 6: return day_of_year(cd.year, cd.month, cd.day);
        case 7: return day_of_week(days);
        case 8: return (static_cast<int>(cd.day) - 1) / 7 + 1;  // DAY_OF_WEEK_IN_MONTH
        case 9: return h >= 12 ? 1 : 0;
        case 10: return h % 12;
        case 11: return h;
        case 12: return mi;
        case 13: return s;
        case 14: return ms;
        case 15: return zone->raw_offset_ms;
        case 16: return 0;
        default: return 0;
    }
}

void JCalendarObj::set_field(int field, int value) {
    std::int64_t local_ms = time_millis + zone->raw_offset_ms;
    std::int64_t days = local_ms / 86400000LL;
    std::int64_t rem = local_ms % 86400000LL;
    if (rem < 0) { rem += 86400000LL; --days; }
    CivilDate cd = civil_from_days(days);
    int y = cd.year, mo = static_cast<int>(cd.month), d = static_cast<int>(cd.day);
    int h = static_cast<int>(rem / 3600000LL);
    int mi = static_cast<int>((rem / 60000LL) % 60);
    int s = static_cast<int>((rem / 1000LL) % 60);
    int ms = static_cast<int>(rem % 1000LL);
    switch (field) {
        case 1: y = value; break;
        case 2: mo = value + 1; break;
        case 5: d = value; break;
        case 6: {  // DAY_OF_YEAR
            CivilDate ncd = civil_from_days(days_from_civil(y, 1, 1) + (value - 1));
            y = ncd.year; mo = static_cast<int>(ncd.month); d = static_cast<int>(ncd.day);
            break;
        }
        case 7: {  // DAY_OF_WEEK
            int cur_dow = day_of_week(days);
            CivilDate ncd = civil_from_days(days + (value - cur_dow));
            y = ncd.year; mo = static_cast<int>(ncd.month); d = static_cast<int>(ncd.day);
            break;
        }
        case 10: h = (h >= 12 ? 12 : 0) + (value % 12); break;
        case 11: h = value; break;
        case 12: mi = value; break;
        case 13: s = value; break;
        case 14: ms = value; break;
        case 9: h = (value == 1 ? 12 : 0) + (h % 12); break;
        case 15:  // ZONE_OFFSET
            zone = std::make_shared<JTimeZoneObj>(zone->id, value);
            return;
        default: break;
    }
    set_fields(y, mo - 1, d, h, mi, s, ms);
}

void JCalendarObj::add(int field, int amount) {
    if (amount == 0) return;
    switch (field) {
        case 1: {  // YEAR
            int y = get_field(1) + amount;
            int mo = get_field(2) + 1;
            int d = std::min(get_field(5), days_in_month(y, static_cast<unsigned>(mo)));
            set_fields(y, mo - 1, d, get_field(11), get_field(12), get_field(13), get_field(14));
            break;
        }
        case 2: {  // MONTH
            int total = get_field(1) * 12 + get_field(2) + amount;
            int y = total >= 0 ? total / 12 : (total - 11) / 12;
            int mo0 = total - y * 12;
            int d = std::min(get_field(5), days_in_month(y, static_cast<unsigned>(mo0 + 1)));
            set_fields(y, mo0, d, get_field(11), get_field(12), get_field(13), get_field(14));
            break;
        }
        case 3:
        case 4:
        case 8: time_millis += static_cast<std::int64_t>(amount) * 7LL * 86400000LL; break;
        case 5:
        case 6:
        case 7: time_millis += static_cast<std::int64_t>(amount) * 86400000LL; break;
        case 9: time_millis += static_cast<std::int64_t>(amount) * 12LL * 3600000LL; break;
        case 10:
        case 11: time_millis += static_cast<std::int64_t>(amount) * 3600000LL; break;
        case 12: time_millis += static_cast<std::int64_t>(amount) * 60000LL; break;
        case 13: time_millis += static_cast<std::int64_t>(amount) * 1000LL; break;
        case 14: time_millis += static_cast<std::int64_t>(amount); break;
        default: break;
    }
}

void JCalendarObj::roll(int field, int amount) {
    if (amount == 0) return;
    int min_v = get_minimum(field);
    int max_v = get_actual_maximum(field);
    int range = max_v - min_v + 1;
    if (range <= 0) return;
    int cur = get_field(field);
    int next = min_v + (((cur - min_v + amount) % range) + range) % range;
    set_field(field, next);
}

int JCalendarObj::get_minimum(int field) const {
    switch (field) {
        case 0: return 0;
        case 1: return 1;
        case 2: return 0;
        case 3: case 4: case 5: case 6: case 7: case 8: return 1;
        case 9: case 10: case 11: case 12: case 13: case 14: return 0;
        case 15: return -12 * 3600000;
        case 16: return 0;
        default: return 0;
    }
}

int JCalendarObj::get_maximum(int field) const {
    switch (field) {
        case 0: return 1;
        case 1: return 9999;
        case 2: return 11;
        case 3: return 53;
        case 4: return 6;
        case 5: return 31;
        case 6: return 366;
        case 7: return 7;
        case 8: return 5;
        case 9: return 1;
        case 10: return 11;
        case 11: return 23;
        case 12: return 59;
        case 13: return 59;
        case 14: return 999;
        case 15: return 14 * 3600000;
        case 16: return 3600000;
        default: return 0;
    }
}

int JCalendarObj::get_actual_maximum(int field) const {
    switch (field) {
        case 5: return days_in_month(get_field(1), static_cast<unsigned>(get_field(2) + 1));
        case 6: return is_leap_year(get_field(1)) ? 366 : 365;
        case 8: return (days_in_month(get_field(1), static_cast<unsigned>(get_field(2) + 1)) - 1) / 7 + 1;
        default: return get_maximum(field);
    }
}

void JCalendarObj::set_fields(int y, int m0, int d, int h, int mi, int s, int ms) {
    int mo = m0 + 1;
    int extra_years = (mo - 1) / 12;
    int norm_month = ((mo - 1) % 12) + 1;
    if (norm_month <= 0) { norm_month += 12; --extra_years; }
    int norm_year = std::clamp(y + extra_years, 1, 9999);
    std::int64_t local_ms = make_time(norm_year, static_cast<unsigned>(norm_month), 1, 0, 0, 0, 0) +
                            static_cast<std::int64_t>(d - 1) * 86400000LL +
                            static_cast<std::int64_t>(h) * 3600000LL +
                            static_cast<std::int64_t>(mi) * 60000LL +
                            static_cast<std::int64_t>(s) * 1000LL + ms;
    time_millis = local_ms - zone->raw_offset_ms;
}

JStringTokenizerObj::JStringTokenizerObj(std::u16string str, std::u16string delims, bool ret_delims)
    : str_(std::move(str)),
      delims_(delims.empty() ? u" \t\n\r\f" : std::move(delims)),
      ret_delims_(ret_delims) {}

bool JStringTokenizerObj::is_delim(char16_t c) const {
    return delims_.find(c) != std::u16string::npos;
}
std::size_t JStringTokenizerObj::skip_delims(std::size_t start) const {
    std::size_t p = start;
    while (!ret_delims_ && p < str_.size() && is_delim(str_[p])) ++p;
    return p;
}
bool JStringTokenizerObj::has_more_tokens() {
    pos_ = skip_delims(pos_);
    return pos_ < str_.size();
}
std::u16string JStringTokenizerObj::next_token() {
    pos_ = skip_delims(pos_);
    if (pos_ >= str_.size()) {
        throw JavaThrow("java/util/NoSuchElementException", "no more tokens");
    }
    std::size_t start = pos_;
    if (ret_delims_ && is_delim(str_[pos_])) {
        ++pos_;
        return str_.substr(start, 1);
    }
    while (pos_ < str_.size() && !is_delim(str_[pos_])) ++pos_;
    return str_.substr(start, pos_ - start);
}
std::u16string JStringTokenizerObj::next_token(const std::u16string& delims) {
    delims_ = delims.empty() ? u" \t\n\r\f" : delims;
    return next_token();
}
int JStringTokenizerObj::count_tokens() const {
    int count = 0;
    std::size_t p = pos_;
    while (p < str_.size()) {
        while (!ret_delims_ && p < str_.size() && is_delim(str_[p])) ++p;
        if (p >= str_.size()) break;
        if (ret_delims_ && is_delim(str_[p])) { ++p; ++count; continue; }
        while (p < str_.size() && !is_delim(str_[p])) ++p;
        ++count;
    }
    return count;
}

JPropertiesObj::JPropertiesObj(std::shared_ptr<JPropertiesObj> def)
    : defaults(std::move(def)) {}

std::optional<std::u16string> JPropertiesObj::get_property(
    const std::u16string& key, const std::optional<std::u16string>& def) const {
    auto it = entries.find(key);
    if (it != entries.end()) return it->second;
    return defaults ? defaults->get_property(key, def) : def;
}

std::optional<std::u16string> JPropertiesObj::set_property(const std::u16string& key,
                                                           const std::u16string& value) {
    auto it = entries.find(key);
    std::optional<std::u16string> prev = it == entries.end() ? std::nullopt
                                                             : std::optional<std::u16string>(it->second);
    entries[key] = value;
    return prev;
}

namespace {
int hex_digit(char c) {
    if (c >= '0' && c <= '9') return c - '0';
    if (c >= 'a' && c <= 'f') return c - 'a' + 10;
    if (c >= 'A' && c <= 'F') return c - 'A' + 10;
    return -1;
}

std::u16string unescape_prop(const std::string& raw) {
    std::u16string out;
    out.reserve(raw.size());
    for (std::size_t i = 0; i < raw.size(); ++i) {
        char c = raw[i];
        if (c == '\\' && i + 1 < raw.size()) {
            char next = raw[++i];
            switch (next) {
                case 't': out.push_back(u'\t'); break;
                case 'r': out.push_back(u'\r'); break;
                case 'n': out.push_back(u'\n'); break;
                case 'f': out.push_back(u'\f'); break;
                case 'u':
                    if (i + 4 < raw.size()) {
                        int d0 = hex_digit(raw[i + 1]), d1 = hex_digit(raw[i + 2]);
                        int d2 = hex_digit(raw[i + 3]), d3 = hex_digit(raw[i + 4]);
                        if (d0 >= 0 && d1 >= 0 && d2 >= 0 && d3 >= 0) {
                            out.push_back(static_cast<char16_t>((d0 << 12) | (d1 << 8) | (d2 << 4) | d3));
                            i += 4;
                            break;
                        }
                    }
                    out.push_back(u'u');
                    break;
                default: out.push_back(static_cast<char16_t>(static_cast<unsigned char>(next))); break;
            }
        } else {
            out.push_back(static_cast<char16_t>(static_cast<unsigned char>(c)));
        }
    }
    return out;
}

std::string escape_prop(const std::u16string& s, bool escape_space) {
    std::string out;
    out.reserve(s.size());
    for (std::size_t i = 0; i < s.size(); ++i) {
        char16_t c = s[i];
        switch (c) {
            case u'\\': out += "\\\\"; break;
            case u'\t': out += "\\t"; break;
            case u'\n': out += "\\n"; break;
            case u'\r': out += "\\r"; break;
            case u'\f': out += "\\f"; break;
            case u'=': out += "\\="; break;
            case u':': out += "\\:"; break;
            case u'#': out += "\\#"; break;
            case u'!': out += "\\!"; break;
            case u' ':
                if (escape_space || i == 0) out += "\\ ";
                else out.push_back(' ');
                break;
            default:
                if (c < 0x20 || c > 0x7E) {
                    char buf[8];
                    std::snprintf(buf, sizeof(buf), "\\u%04x", static_cast<unsigned>(c));
                    out += buf;
                } else {
                    out.push_back(static_cast<char>(c));
                }
                break;
        }
    }
    return out;
}

bool ends_with_unescaped_backslash(const std::string& line) {
    std::size_t bs = 0;
    for (std::size_t i = line.size(); i > 0 && line[i - 1] == '\\'; --i) ++bs;
    return (bs % 2) == 1;
}
}  // namespace

void JPropertiesObj::load(const std::vector<std::uint8_t>& bytes) {
    std::istringstream iss(std::string(reinterpret_cast<const char*>(bytes.data()), bytes.size()));
    std::string line;
    std::string logical;
    while (std::getline(iss, line)) {
        if (!line.empty() && line.back() == '\r') line.pop_back();
        if (logical.empty()) {
            std::size_t a = line.find_first_not_of(" \t\f");
            if (a == std::string::npos || line[a] == '#' || line[a] == '!') continue;
            logical = line.substr(a);
        } else {
            std::size_t a = line.find_first_not_of(" \t\f");
            logical += (a == std::string::npos ? "" : line.substr(a));
        }
        if (ends_with_unescaped_backslash(logical)) {
            logical.pop_back();
            continue;
        }
        std::size_t pos = 0;
        std::string key, val;
        bool escaped = false;
        while (pos < logical.size()) {
            char c = logical[pos];
            if (escaped) {
                escaped = false;
                ++pos;
                continue;
            }
            if (c == '\\') { escaped = true; ++pos; continue; }
            if (c == '=' || c == ':' || c == ' ' || c == '\t' || c == '\f') break;
            ++pos;
        }
        key = logical.substr(0, pos);
        while (pos < logical.size() && (logical[pos] == ' ' || logical[pos] == '\t' || logical[pos] == '\f')) ++pos;
        if (pos < logical.size() && (logical[pos] == '=' || logical[pos] == ':')) {
            ++pos;
            while (pos < logical.size() && (logical[pos] == ' ' || logical[pos] == '\t' || logical[pos] == '\f')) ++pos;
        }
        val = pos < logical.size() ? logical.substr(pos) : "";
        entries[unescape_prop(key)] = unescape_prop(val);
        logical.clear();
    }
}

std::vector<std::uint8_t> JPropertiesObj::store(const std::u16string& comments) const {
    std::string out;
    if (!comments.empty()) {
        out += "#" + java_format::to_utf8(comments) + "\n";
    }
    for (const auto& kv : entries) {
        out += escape_prop(kv.first, true) + "=" + escape_prop(kv.second, false) + "\n";
    }
    return std::vector<std::uint8_t>(out.begin(), out.end());
}

std::optional<std::int32_t> JavaUtil::get_static_field(const std::string& owner,
                                                       const std::string& name) {
    if (owner == "java/util/Calendar" || owner == "java/util/GregorianCalendar") {
        auto it = calendar_constants().find(name);
        if (it != calendar_constants().end()) return it->second;
    }
    return std::nullopt;
}

JTimerObj::JTimerObj(std::string timer_name, bool daemon)
    : name(std::move(timer_name)), is_daemon(daemon), vm_(Vm::current) {}

JTimerObj::~JTimerObj() {
    cancel();
    {
        std::lock_guard<std::mutex> lock(mutex_);
        stopped_ = true;
        cv_.notify_all();
    }
    if (worker_.joinable()) {
        worker_.join();
    }
}

// The TimerTask state of a task: the JTimerTaskObj itself, or the one a user subclass carries as host.
JTimerTaskObj* timer_task_state(const Value& task) {
    if (!task.is_ref() || !task.as_ref()) return nullptr;
    if (auto* tt = dynamic_cast<JTimerTaskObj*>(task.as_ref().get())) return tt;
    if (auto* jo = dynamic_cast<JObject*>(task.as_ref().get())) {
        return dynamic_cast<JTimerTaskObj*>(jo->host.get());
    }
    return nullptr;
}

void JTimerObj::invoke_task_run(const Value& task_arg, Vm* vm) {
    Value task = task_arg;
    if (task.is_null() || !task.is_ref()) return;
    if (auto* tt = dynamic_cast<JTimerTaskObj*>(task.as_ref().get())) {
        std::lock_guard<std::mutex> lock(tt->mutex);
        if (tt->cancelled) return;
        if (!tt->runnable.is_null()) {
            task = tt->runnable;
        } else {
            return;
        }
    }
    if (auto* st = timer_task_state(task)) {
        std::lock_guard<std::mutex> lock(st->mutex);
        if (st->cancelled) return;
    }
    if (!vm || vm->stopped()) return;
    try {
        std::string owner = task.as_ref() ? std::string(task.as_ref()->java_class_name())
                                          : "java/lang/Runnable";
        vm->invoke_virtual_internal(182, task, owner, "run", "()V", {});
    } catch (const JavaThrow& e) {
        Vm::log(std::string("TimerTask stopped: ") + e.what());
    } catch (const std::exception& e) {
        Vm::log(std::string("TimerTask stopped: ") + e.what());
    }
}

void JTimerObj::worker_loop() {
    while (true) {
        Value task_to_run;
        Vm* run_vm = nullptr;
        std::size_t task_idx = static_cast<std::size_t>(-1);
        std::uint64_t task_seq = 0;
        bool task_one_shot = false;

        {
            std::unique_lock<std::mutex> lock(mutex_);
            cv_.wait(lock, [&] {
                if (stopped_ || cancelled_) return true;
                for (const auto& t : tasks_) {
                    if (!t.cancelled && !t.executing) return true;
                }
                return false;
            });
            if (stopped_ || cancelled_) return;

            auto now = std::chrono::steady_clock::now();
            std::optional<std::chrono::steady_clock::time_point> earliest;
            for (std::size_t i = 0; i < tasks_.size(); ++i) {
                const auto& t = tasks_[i];
                if (t.cancelled || t.executing) continue;
                if (!earliest || t.next_run < *earliest) {
                    earliest = t.next_run;
                    task_idx = i;
                }
            }
            if (task_idx == static_cast<std::size_t>(-1) || !earliest) continue;
            if (*earliest > now) {
                cv_.wait_until(lock, *earliest, [&] { return stopped_ || cancelled_; });
                continue;
            }
            tasks_[task_idx].executing = true;
            task_to_run = tasks_[task_idx].task;
            task_seq = tasks_[task_idx].seq;
            task_one_shot = tasks_[task_idx].period.count() <= 0;
            run_vm = vm_ ? vm_ : Vm::current;
        }

        if (task_to_run.is_ref()) {
            if (auto* tt = timer_task_state(task_to_run)) {
                std::lock_guard<std::mutex> tlock(tt->mutex);
                tt->scheduled_time_ms = current_time_millis();
                // A one-shot task is no longer scheduled once it is due (Timer.java sets nextTime to 0),
                // so it may be scheduled again and cancel() returns false while it runs.
                if (task_one_shot) tt->scheduled = false;
            }
        }

        invoke_task_run(task_to_run, run_vm);

        {
            std::lock_guard<std::mutex> lock(mutex_);
            for (auto& t : tasks_) {
                if (t.seq == task_seq) {
                    t.executing = false;
                    if (t.cancelled || cancelled_ || t.period.count() <= 0) {
                        t.cancelled = true;
                    } else if (t.fixed_rate) {
                        t.next_run += t.period;
                    } else {
                        t.next_run = std::chrono::steady_clock::now() + t.period;
                    }
                    break;
                }
            }
            cv_.notify_all();
        }
    }
}

void JTimerObj::schedule(const Value& task, std::int64_t delay_ms, std::int64_t period_ms,
                         bool fixed_rate, Vm* vm) {
    // Checks and messages follow Runtime/src/java/util/Timer.java.
    if (delay_ms < 0) throw JavaThrow("java/lang/IllegalArgumentException", "Negative delay.");
    if (period_ms < 0) throw JavaThrow("java/lang/IllegalArgumentException", "Non-positive period.");
    std::lock_guard<std::mutex> lock(mutex_);
    if (cancelled_ || stopped_) {
        throw JavaThrow("java/lang/IllegalStateException", "Timer already cancelled.");
    }
    if (task.is_null() || !task.is_ref()) {
        throw JavaThrow("java/lang/NullPointerException", "TimerTask is null");
    }
    if (vm) vm_ = vm;

    if (auto* tt = timer_task_state(task)) {
        std::lock_guard<std::mutex> tlock(tt->mutex);
        if (tt->cancelled || tt->scheduled) {
            throw JavaThrow("java/lang/IllegalStateException", "Task already scheduled or cancelled");
        }
        tt->scheduled = true;
        tt->scheduled_time_ms = current_time_millis() + delay_ms;
    }

    ScheduledTask entry;
    entry.task = task;
    entry.next_run = std::chrono::steady_clock::now() + std::chrono::milliseconds(delay_ms);
    entry.period = std::chrono::milliseconds(std::max<std::int64_t>(0, period_ms));
    entry.fixed_rate = fixed_rate;
    entry.seq = ++next_seq_;
    tasks_.push_back(std::move(entry));

    if (!thread_started_) {
        thread_started_ = true;
        worker_ = std::thread(&JTimerObj::worker_loop, this);
    }
    cv_.notify_all();
}

void JTimerObj::cancel() {
    std::lock_guard<std::mutex> lock(mutex_);
    cancelled_ = true;
    for (auto& t : tasks_) {
        t.cancelled = true;
        if (t.task.is_ref()) {
            if (auto* tt = timer_task_state(t.task)) {
                std::lock_guard<std::mutex> tlock(tt->mutex);
                tt->cancelled = true;
            }
        }
    }
    cv_.notify_all();
}

int JTimerObj::purge() {
    std::lock_guard<std::mutex> lock(mutex_);
    int removed = 0;
    auto it = tasks_.begin();
    while (it != tasks_.end()) {
        bool task_cancelled = it->cancelled;
        if (!task_cancelled && it->task.is_ref()) {
            if (auto* tt = dynamic_cast<JTimerTaskObj*>(it->task.as_ref().get())) {
                std::lock_guard<std::mutex> tlock(tt->mutex);
                task_cancelled = tt->cancelled;
            }
        }
        if (task_cancelled && !it->executing) {
            it = tasks_.erase(it);
            ++removed;
        } else {
            ++it;
        }
    }
    return removed;
}

bool JTimerTaskObj::cancel() {
    // TimerTask.cancel (Runtime/src): true only when the task was scheduled and not yet cancelled.
    std::lock_guard<std::mutex> lock(mutex);
    const bool was_scheduled = !cancelled && scheduled;
    cancelled = true;
    return was_scheduled;
}

std::int64_t JTimerTaskObj::scheduled_execution_time() const noexcept {
    std::lock_guard<std::mutex> lock(mutex);
    return scheduled_time_ms;
}

Value JavaUtil::new_instance(const std::string& cls, const std::vector<Value>& args) {
    if (cls == "java/util/Calendar" || cls == "java/util/GregorianCalendar") {
        return Value(std::make_shared<JCalendarObj>());
    }
    if (cls == "java/util/StringTokenizer") {
        std::u16string delims = args.size() > 1 ? jstring_value(args.at(1)) : u" \t\n\r\f";
        bool ret_delims = args.size() > 2 && as_int(args.at(2)) != 0;
        return Value(std::make_shared<JStringTokenizerObj>(jstring_value(args.at(0)), delims, ret_delims));
    }
    if (cls == "java/util/Properties") {
        std::shared_ptr<JPropertiesObj> def;
        if (!args.empty() && args.at(0).is_ref()) {
            def = std::dynamic_pointer_cast<JPropertiesObj>(args.at(0).as_ref());
        }
        return Value(std::make_shared<JPropertiesObj>(std::move(def)));
    }
    if (cls == "java/util/Timer") {
        std::string tname = "Timer";
        bool daemon = false;
        if (!args.empty() && args.at(0).is_ref()) {
            if (auto* s = dynamic_cast<StringObj*>(args.at(0).as_ref().get())) {
                tname = java_format::to_utf8(s->value);
                if (args.size() > 1) daemon = as_int(args.at(1)) != 0;
            } else {
                daemon = as_int(args.at(0)) != 0;
            }
        }
        return Value(std::make_shared<JTimerObj>(std::move(tname), daemon));
    }
    if (cls == "java/util/TimerTask") {
        auto tt = std::make_shared<JTimerTaskObj>();
        if (!args.empty() && !args.at(0).is_null()) {
            tt->runnable = args.at(0);
        }
        return Value(tt);
    }
    if (cls == "java/util/BitSet") {
        std::size_t nbits = 64;
        if (!args.empty() && args.at(0).is_int()) {
            std::int32_t v = as_int(args.at(0));
            if (v < 0) throw JavaThrow("java/lang/NegativeArraySizeException", "BitSet size < 0");
            nbits = static_cast<std::size_t>(v);
        }
        return Value(std::make_shared<JBitSetObj>(nbits));
    }
    return Value::null();
}

namespace {
int compare_values(const Value& a, const Value& b) {
    if (a.is_int() && b.is_int()) { auto x = as_int(a), y = as_int(b); return x < y ? -1 : (x > y ? 1 : 0); }
    if (a.is_long() && b.is_long()) { auto x = as_long(a), y = as_long(b); return x < y ? -1 : (x > y ? 1 : 0); }
    if (a.is_float() && b.is_float()) {
        auto x = as_float(a), y = as_float(b);
        return x < y ? -1 : (x > y ? 1 : 0);
    }
    if (a.is_double() && b.is_double()) {
        auto x = as_double(a), y = as_double(b);
        return x < y ? -1 : (x > y ? 1 : 0);
    }
    if (a.is_ref() && b.is_ref()) {
        auto* sa = dynamic_cast<StringObj*>(a.as_ref().get());
        auto* sb = dynamic_cast<StringObj*>(b.as_ref().get());
        if (sa && sb) return java_format::compare_to(sa->value, sb->value);
        auto* ba = dynamic_cast<JBoxedObj*>(a.as_ref().get());
        auto* bb = dynamic_cast<JBoxedObj*>(b.as_ref().get());
        if (ba && bb && ba->kind() == bb->kind()) {
            return ba->value() < bb->value() ? -1 : (ba->value() > bb->value() ? 1 : 0);
        }
        auto* da = dynamic_cast<JDateObj*>(a.as_ref().get());
        auto* db = dynamic_cast<JDateObj*>(b.as_ref().get());
        if (da && db) {
            return da->time_millis < db->time_millis ? -1 : (da->time_millis > db->time_millis ? 1 : 0);
        }
    }
    if (value_equal(a, b)) return 0;
    return value_hash(a) < value_hash(b) ? -1 : 1;
}

std::vector<Value>* mutable_list_items(const Value& v) {
    if (!v.is_ref()) return nullptr;
    if (auto* l = dynamic_cast<JArrayListObj*>(v.as_ref().get())) return &l->items;
    if (auto* vec = dynamic_cast<JVectorObj*>(v.as_ref().get())) return &vec->items;
    return nullptr;
}

bool arrays_call(const std::string& name, const std::vector<Value>& args, Value& result) {
    if (args.empty() || !args.at(0).is_ref()) return false;
    auto* arr = dynamic_cast<ArrayObj*>(args.at(0).as_ref().get());
    if (!arr) return false;
    if (name == "asList") {
        auto list = std::make_shared<JArrayListObj>();
        list->items = arr->elements;
        result = Value(list);
        return true;
    }
    if (name == "fill") {
        int off = args.size() == 4 ? as_int(args.at(1)) : 0;
        int end = args.size() == 4 ? as_int(args.at(2)) : static_cast<int>(arr->length());
        const Value& val = args.size() == 4 ? args.at(3) : args.at(1);
        for (int i = off; i < end; ++i) {
            if (i >= 0 && static_cast<std::size_t>(i) < arr->elements.size()) {
                arr->elements[static_cast<std::size_t>(i)] = val;
            }
        }
        return true;
    }
    if (name == "sort") {
        int off = args.size() == 3 ? as_int(args.at(1)) : 0;
        int len = args.size() == 3 ? as_int(args.at(2)) - off : static_cast<int>(arr->length());
        auto begin = arr->elements.begin() + std::clamp(off, 0, static_cast<int>(arr->length()));
        auto end = arr->elements.begin() + std::clamp(off + len, 0, static_cast<int>(arr->length()));
        std::sort(begin, end, [](const Value& a, const Value& b) {
            return compare_values(a, b) < 0;
        });
        return true;
    }
    if (name == "binarySearch") {
        if (args.size() < 2) return false;
        int lo = args.size() == 4 ? as_int(args.at(1)) : 0;
        int hi = (args.size() == 4 ? as_int(args.at(2)) : static_cast<int>(arr->length())) - 1;
        const Value& key = args.size() == 4 ? args.at(3) : args.at(1);
        lo = std::max(0, lo);
        hi = std::min(hi, static_cast<int>(arr->length()) - 1);
        while (lo <= hi) {
            int mid = lo + (hi - lo) / 2;
            int c = compare_values(arr->elements[static_cast<std::size_t>(mid)], key);
            if (c < 0) lo = mid + 1;
            else if (c > 0) hi = mid - 1;
            else { result = Value(static_cast<std::int32_t>(mid)); return true; }
        }
        result = Value(static_cast<std::int32_t>(-(lo + 1)));
        return true;
    }
    if (name == "hashCode") {
        std::int32_t h = 1;
        for (const auto& el : arr->elements) h = 31 * h + static_cast<std::int32_t>(value_hash(el));
        result = Value(h);
        return true;
    }
    if (name == "toString") {
        std::string out = "[";
        for (std::size_t i = 0; i < arr->length(); ++i) {
            if (i > 0) out += ", ";
            out += java_format::to_utf8(Libraries::str(arr->elements[i]));
        }
        out += "]";
        result = make_jstring(java_format::from_utf8(out));
        return true;
    }
    if (name == "copyOf" || name == "copyOfRange") {
        int from = name == "copyOfRange" ? as_int(args.at(1)) : 0;
        int to = name == "copyOfRange" ? as_int(args.at(2)) : as_int(args.at(1));
        int new_len = name == "copyOfRange" ? std::max(0, to - from) : std::max(0, to);
        auto dst = std::make_shared<ArrayObj>(arr->component, static_cast<std::size_t>(new_len));
        for (int i = 0; i < new_len && from + i < static_cast<int>(arr->length()); ++i) {
            if (from + i >= 0) dst->elements[static_cast<std::size_t>(i)] = arr->elements[static_cast<std::size_t>(from + i)];
        }
        result = Value(dst);
        return true;
    }
    if (name == "equals") {
        if (args.size() < 2 || !args.at(1).is_ref()) return false;
        auto* other = dynamic_cast<ArrayObj*>(args.at(1).as_ref().get());
        bool eq = other && other->component == arr->component && other->length() == arr->length();
        if (eq) {
            for (std::size_t i = 0; i < arr->length(); ++i) {
                if (!value_equal(arr->elements[i], other->elements[i])) { eq = false; break; }
            }
        }
        result = Value(static_cast<std::int32_t>(eq));
        return true;
    }
    return false;
}

bool collections_call(const std::string& name, const std::vector<Value>& args, Value& result) {
    if (name == "emptyList") { result = Value(std::make_shared<JArrayListObj>()); return true; }
    if (name == "emptyMap") { result = Value(std::make_shared<JHashMapObj>()); return true; }
    if (name == "emptySet") { result = Value(std::make_shared<JHashSetObj>()); return true; }
    if (name == "singletonList") {
        auto l = std::make_shared<JArrayListObj>();
        if (!args.empty()) l->items.push_back(args.at(0));
        result = Value(l);
        return true;
    }
    if (name == "singleton") {
        auto s = std::make_shared<JHashSetObj>();
        if (!args.empty()) s->items.insert(args.at(0));
        result = Value(s);
        return true;
    }
    if (name == "nCopies" && args.size() >= 2) {
        int n = std::max(0, as_int(args.at(0)));
        auto l = std::make_shared<JArrayListObj>();
        l->items.assign(static_cast<std::size_t>(n), args.at(1));
        result = Value(l);
        return true;
    }
    if (name == "list" && !args.empty() && args.at(0).is_ref()) {
        auto l = std::make_shared<JArrayListObj>();
        if (auto* en = dynamic_cast<JEnumerationObj*>(args.at(0).as_ref().get())) {
            while (en->has_more_elements()) l->items.push_back(en->next_element());
            result = Value(l);
            return true;
        }
        if (auto* tok = dynamic_cast<JStringTokenizerObj*>(args.at(0).as_ref().get())) {
            while (tok->has_more_tokens()) l->items.push_back(make_jstring(tok->next_token()));
            result = Value(l);
            return true;
        }
    }
    if (name == "enumeration" && !args.empty() && args.at(0).is_ref()) {
        if (auto* items = mutable_list_items(args.at(0))) {
            result = Value(std::make_shared<JEnumerationObj>(*items));
            return true;
        }
        if (auto* s = dynamic_cast<JHashSetObj*>(args.at(0).as_ref().get())) {
            std::vector<Value> vals(s->items.begin(), s->items.end());
            result = Value(std::make_shared<JEnumerationObj>(std::move(vals)));
            return true;
        }
    }
    if (name == "reverse" && !args.empty()) {
        if (auto* items = mutable_list_items(args.at(0))) {
            std::reverse(items->begin(), items->end());
            return true;
        }
    }
    if (name == "sort" && !args.empty()) {
        if (auto* items = mutable_list_items(args.at(0))) {
            std::sort(items->begin(), items->end(), [](const Value& a, const Value& b) {
                return compare_values(a, b) < 0;
            });
            return true;
        }
    }
    if (name == "binarySearch" && args.size() >= 2) {
        if (auto* items = mutable_list_items(args.at(0))) {
            int lo = 0, hi = static_cast<int>(items->size()) - 1;
            const Value& key = args.at(1);
            while (lo <= hi) {
                int mid = lo + (hi - lo) / 2;
                int c = compare_values((*items)[static_cast<std::size_t>(mid)], key);
                if (c < 0) lo = mid + 1;
                else if (c > 0) hi = mid - 1;
                else { result = Value(static_cast<std::int32_t>(mid)); return true; }
            }
            result = Value(static_cast<std::int32_t>(-(lo + 1)));
            return true;
        }
    }
    if (name == "swap" && args.size() >= 3) {
        if (auto* items = mutable_list_items(args.at(0))) {
            int i = as_int(args.at(1)), j = as_int(args.at(2));
            if (i < 0 || j < 0 || static_cast<std::size_t>(i) >= items->size() ||
                static_cast<std::size_t>(j) >= items->size()) {
                throw JavaThrow("java/lang/IndexOutOfBoundsException", "Collections.swap");
            }
            std::swap((*items)[static_cast<std::size_t>(i)], (*items)[static_cast<std::size_t>(j)]);
            return true;
        }
    }
    if (name == "fill" && args.size() >= 2) {
        if (auto* items = mutable_list_items(args.at(0))) {
            std::fill(items->begin(), items->end(), args.at(1));
            return true;
        }
    }
    if (name == "copy" && args.size() >= 2) {
        auto* dst = mutable_list_items(args.at(0));
        auto* src = mutable_list_items(args.at(1));
        if (dst && src) {
            if (dst->size() < src->size()) {
                throw JavaThrow("java/lang/IndexOutOfBoundsException", "Source does not fit in dest");
            }
            for (std::size_t i = 0; i < src->size(); ++i) (*dst)[i] = (*src)[i];
            return true;
        }
    }
    if (name == "rotate" && args.size() >= 2) {
        if (auto* items = mutable_list_items(args.at(0))) {
            int n = static_cast<int>(items->size());
            if (n == 0) return true;
            int dist = as_int(args.at(1)) % n;
            if (dist < 0) dist += n;
            std::rotate(items->begin(), items->end() - dist, items->end());
            return true;
        }
    }
    if ((name == "min" || name == "max") && !args.empty() && args.at(0).is_ref()) {
        std::vector<Value> vals;
        if (auto* items = mutable_list_items(args.at(0))) vals = *items;
        else if (auto* s = dynamic_cast<JHashSetObj*>(args.at(0).as_ref().get())) {
            vals.assign(s->items.begin(), s->items.end());
        } else return false;
        if (vals.empty()) throw JavaThrow("java/util/NoSuchElementException", name);
        const Value* best = &vals[0];
        for (std::size_t i = 1; i < vals.size(); ++i) {
            int c = compare_values(vals[i], *best);
            if ((name == "min" && c < 0) || (name == "max" && c > 0)) best = &vals[i];
        }
        result = *best;
        return true;
    }
    if (name == "replaceAll" && args.size() >= 3) {
        if (auto* items = mutable_list_items(args.at(0))) {
            bool changed = false;
            for (auto& el : *items) {
                if (value_equal(el, args.at(1))) { el = args.at(2); changed = true; }
            }
            result = Value(static_cast<std::int32_t>(changed));
            return true;
        }
    }
    if (name == "frequency" && args.size() >= 2 && args.at(0).is_ref()) {
        std::int32_t count = 0;
        if (auto* items = mutable_list_items(args.at(0))) {
            for (const auto& el : *items) if (value_equal(el, args.at(1))) ++count;
            result = Value(count);
            return true;
        }
        if (auto* s = dynamic_cast<JHashSetObj*>(args.at(0).as_ref().get())) {
            count = s->items.count(args.at(1)) ? 1 : 0;
            result = Value(count);
            return true;
        }
    }
    if (name == "disjoint" && args.size() >= 2 && args.at(0).is_ref() && args.at(1).is_ref()) {
        std::vector<Value> a_vals, b_vals;
        if (auto* ia = mutable_list_items(args.at(0))) a_vals = *ia;
        else if (auto* sa = dynamic_cast<JHashSetObj*>(args.at(0).as_ref().get())) a_vals.assign(sa->items.begin(), sa->items.end());
        else return false;
        if (auto* ib = mutable_list_items(args.at(1))) b_vals = *ib;
        else if (auto* sb = dynamic_cast<JHashSetObj*>(args.at(1).as_ref().get())) b_vals.assign(sb->items.begin(), sb->items.end());
        else return false;
        std::unordered_set<Value, ValueHash, ValueEqual> seen(a_vals.begin(), a_vals.end());
        bool disj = true;
        for (const auto& v : b_vals) if (seen.count(v) != 0) { disj = false; break; }
        result = Value(static_cast<std::int32_t>(disj));
        return true;
    }
    if (name == "addAll" && args.size() >= 2 && args.at(1).is_ref()) {
        auto* arr = dynamic_cast<ArrayObj*>(args.at(1).as_ref().get());
        if (!arr) return false;
        if (auto* items = mutable_list_items(args.at(0))) {
            for (const auto& el : arr->elements) items->push_back(el);
            result = Value(static_cast<std::int32_t>(!arr->elements.empty()));
            return true;
        }
        if (auto* s = dynamic_cast<JHashSetObj*>(args.at(0).as_ref().get())) {
            bool changed = false;
            for (const auto& el : arr->elements) changed |= s->items.insert(el).second;
            result = Value(static_cast<std::int32_t>(changed));
            return true;
        }
    }
    return false;
}
}  // namespace

bool JavaUtil::try_invoke_static(const std::string& owner, const std::string& name,
                                 const std::string&, const std::vector<Value>& args, Value& result) {
    result = Value::null();
    if (owner == "java/util/Calendar") {
        if (name == "getInstance") {
            std::shared_ptr<JTimeZoneObj> tz;
            if (!args.empty() && args.at(0).is_ref()) {
                tz = std::dynamic_pointer_cast<JTimeZoneObj>(args.at(0).as_ref());
            }
            result = Value(std::make_shared<JCalendarObj>(std::move(tz)));
            return true;
        }
        return false;
    }
    if (owner == "java/util/TimeZone") {
        if (name == "getDefault") { result = Value(JTimeZoneObj::default_zone()); return true; }
        if (name == "getTimeZone") {
            result = Value(JTimeZoneObj::from_id(args.empty() ? "" : java_format::to_utf8(jstring_value(args.at(0)))));
            return true;
        }
        if (name == "getAvailableIDs") {
            auto arr = std::make_shared<ArrayObj>('L', 2);
            arr->elements[0] = make_jstring(u"GMT");
            arr->elements[1] = make_jstring(u"UTC");
            result = Value(arr);
            return true;
        }
        return false;
    }
    if (owner == "java/util/Arrays") return arrays_call(name, args, result);
    if (owner == "java/util/Collections") return collections_call(name, args, result);
    return false;
}

bool JavaUtil::try_invoke_virtual(const Value& recv, const std::string& name, const std::string& desc,
                                  const std::vector<Value>& args, Value& result) {
    result = Value::null();
    if (!recv.is_ref()) return false;
    const auto& obj = recv.as_ref();
    const std::string sig = name + desc;

    if (auto* cal = dynamic_cast<JCalendarObj*>(obj.get())) {
        if (sig == "get(I)I") { result = Value(static_cast<std::int32_t>(cal->get_field(as_int(args.at(0))))); return true; }
        if (sig == "set(II)V") { cal->set_field(as_int(args.at(0)), as_int(args.at(1))); return true; }
        if (sig == "set(III)V") { cal->set_fields(as_int(args.at(0)), as_int(args.at(1)), as_int(args.at(2)), 0, 0, 0); return true; }
        if (sig == "set(IIIII)V") { cal->set_fields(as_int(args.at(0)), as_int(args.at(1)), as_int(args.at(2)), as_int(args.at(3)), as_int(args.at(4)), 0); return true; }
        if (sig == "set(IIIIII)V") { cal->set_fields(as_int(args.at(0)), as_int(args.at(1)), as_int(args.at(2)), as_int(args.at(3)), as_int(args.at(4)), as_int(args.at(5))); return true; }
        if (sig == "getTime()Ljava/util/Date;") { result = Value(std::make_shared<JDateObj>(cal->time_millis)); return true; }
        if (sig == "setTime(Ljava/util/Date;)V") {
            if (!args.empty() && args.at(0).is_ref()) {
                if (auto* d = dynamic_cast<JDateObj*>(args.at(0).as_ref().get())) cal->time_millis = d->time_millis;
            }
            return true;
        }
        if (sig == "getTimeInMillis()J") { result = Value(cal->time_millis); return true; }
        if (sig == "setTimeInMillis(J)V") { cal->time_millis = as_long(args.at(0)); return true; }
        if (sig == "getTimeZone()Ljava/util/TimeZone;") { result = Value(cal->zone); return true; }
        if (sig == "setTimeZone(Ljava/util/TimeZone;)V") {
            if (!args.empty() && args.at(0).is_ref()) {
                cal->zone = std::dynamic_pointer_cast<JTimeZoneObj>(args.at(0).as_ref());
            }
            return true;
        }
        if (sig == "clear()V") { cal->time_millis = 0; return true; }
        if (sig == "clear(I)V") { cal->set_field(as_int(args.at(0)), cal->get_minimum(as_int(args.at(0)))); return true; }
        if (sig == "isSet(I)Z") { result = Value(static_cast<std::int32_t>(1)); return true; }
        if (sig == "add(II)V") { cal->add(as_int(args.at(0)), as_int(args.at(1))); return true; }
        if (sig == "roll(IZ)V") { cal->roll(as_int(args.at(0)), as_int(args.at(1)) != 0 ? 1 : -1); return true; }
        if (sig == "roll(II)V") { cal->roll(as_int(args.at(0)), as_int(args.at(1))); return true; }
        if (sig == "getMinimum(I)I" || sig == "getActualMinimum(I)I") {
            result = Value(static_cast<std::int32_t>(cal->get_minimum(as_int(args.at(0)))));
            return true;
        }
        if (sig == "getMaximum(I)I") {
            result = Value(static_cast<std::int32_t>(cal->get_maximum(as_int(args.at(0)))));
            return true;
        }
        if (sig == "getActualMaximum(I)I") {
            result = Value(static_cast<std::int32_t>(cal->get_actual_maximum(as_int(args.at(0)))));
            return true;
        }
        if (sig == "compareTo(Ljava/util/Calendar;)I" || sig == "compareTo(Ljava/lang/Object;)I") {
            auto* o = (!args.empty() && args.at(0).is_ref()) ? dynamic_cast<JCalendarObj*>(args.at(0).as_ref().get()) : nullptr;
            if (!o) throw JavaThrow("java/lang/NullPointerException", "Calendar.compareTo");
            result = Value(static_cast<std::int32_t>(
                cal->time_millis < o->time_millis ? -1 : (cal->time_millis > o->time_millis ? 1 : 0)));
            return true;
        }
        if (sig == "before(Ljava/lang/Object;)Z" || sig == "after(Ljava/lang/Object;)Z" ||
            sig == "equals(Ljava/lang/Object;)Z") {
            std::int64_t other_ms = 0;
            if (!args.empty() && args.at(0).is_ref()) {
                if (auto* o = dynamic_cast<JCalendarObj*>(args.at(0).as_ref().get())) other_ms = o->time_millis;
                else return false;
            } else return false;
            bool cmp = sig[0] == 'b' ? cal->time_millis < other_ms
                     : sig[0] == 'a' ? cal->time_millis > other_ms
                                     : cal->time_millis == other_ms;
            result = Value(static_cast<std::int32_t>(cmp));
            return true;
        }
        if (sig == "hashCode()I") {
            result = Value(static_cast<std::int32_t>(cal->time_millis ^ (cal->time_millis >> 32)));
            return true;
        }
        if (sig == "toString()Ljava/lang/String;") {
            result = make_jstring(java_format::from_utf8("java.util.Calendar[time=" +
                                 std::to_string(cal->time_millis) + "]"));
            return true;
        }
        return false;
    }
    if (auto* tz = dynamic_cast<JTimeZoneObj*>(obj.get())) {
        if (sig == "getID()Ljava/lang/String;") { result = make_jstring(java_format::from_utf8(tz->id)); return true; }
        if (sig == "getRawOffset()I" || sig == "getOffset(IIIIII)I") { result = Value(tz->raw_offset_ms); return true; }
        if (sig == "useDaylightTime()Z") { result = Value(static_cast<std::int32_t>(0)); return true; }
        if (sig == "equals(Ljava/lang/Object;)Z") {
            bool eq = false;
            if (!args.empty() && args.at(0).is_ref()) {
                if (auto* o = dynamic_cast<JTimeZoneObj*>(args.at(0).as_ref().get())) eq = o->id == tz->id;
            }
            result = Value(static_cast<std::int32_t>(eq));
            return true;
        }
        if (sig == "hashCode()I") {
            std::size_t h = std::hash<std::string>{}(tz->id);
            result = Value(static_cast<std::int32_t>(h));
            return true;
        }
        if (sig == "toString()Ljava/lang/String;") { result = make_jstring(java_format::from_utf8(tz->id)); return true; }
        return false;
    }
    if (auto* st = dynamic_cast<JStringTokenizerObj*>(obj.get())) {
        if (sig == "hasMoreTokens()Z" || sig == "hasMoreElements()Z") {
            result = Value(static_cast<std::int32_t>(st->has_more_tokens())); return true;
        }
        if (sig == "nextToken()Ljava/lang/String;" || sig == "nextElement()Ljava/lang/Object;") {
            result = make_jstring(st->next_token()); return true;
        }
        if (sig == "nextToken(Ljava/lang/String;)Ljava/lang/String;") {
            result = make_jstring(st->next_token(jstring_value(args.at(0)))); return true;
        }
        if (sig == "countTokens()I") { result = Value(st->count_tokens()); return true; }
        return false;
    }
    if (auto* pr = dynamic_cast<JPropertiesObj*>(obj.get())) {
        if (sig == "getProperty(Ljava/lang/String;)Ljava/lang/String;") {
            if (args.empty() || args.at(0).is_null()) { result = Value::null(); return true; }
            auto v = pr->get_property(jstring_value(args.at(0)));
            result = v ? make_jstring(*v) : Value::null();
            return true;
        }
        if (sig == "getProperty(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;") {
            if (args.empty() || args.at(0).is_null()) {
                result = args.size() > 1 ? args.at(1) : Value::null();
                return true;
            }
            auto v = pr->get_property(jstring_value(args.at(0)),
                                      args.size() > 1 && !args.at(1).is_null()
                                          ? std::optional<std::u16string>(jstring_value(args.at(1)))
                                          : std::nullopt);
            result = v ? make_jstring(*v) : Value::null();
            return true;
        }
        if (sig == "setProperty(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/Object;" ||
            sig == "put(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;") {
            if (args.size() < 2 || args.at(0).is_null() || args.at(1).is_null()) {
                throw JavaThrow("java/lang/NullPointerException", "Properties null key/value");
            }
            auto prev = pr->set_property(Libraries::str(args.at(0)), Libraries::str(args.at(1)));
            result = prev ? make_jstring(*prev) : Value::null();
            return true;
        }
        if (sig == "remove(Ljava/lang/Object;)Ljava/lang/Object;") {
            if (args.empty() || args.at(0).is_null()) { result = Value::null(); return true; }
            std::u16string key = Libraries::str(args.at(0));
            auto it = pr->entries.find(key);
            if (it == pr->entries.end()) { result = Value::null(); return true; }
            result = make_jstring(it->second);
            pr->entries.erase(it);
            return true;
        }
        if (sig == "propertyNames()Ljava/util/Enumeration;" || sig == "keys()Ljava/util/Enumeration;") {
            std::vector<Value> keys;
            for (const auto& kv : pr->entries) keys.push_back(make_jstring(kv.first));
            result = Value(std::make_shared<JEnumerationObj>(std::move(keys)));
            return true;
        }
        if (sig == "stringPropertyNames()Ljava/util/Set;") {
            auto set = std::make_shared<JHashSetObj>();
            for (const auto& kv : pr->entries) set->items.insert(make_jstring(kv.first));
            for (auto d = pr->defaults; d; d = d->defaults) {
                for (const auto& kv : d->entries) set->items.insert(make_jstring(kv.first));
            }
            result = Value(set);
            return true;
        }
        if (sig == "elements()Ljava/util/Enumeration;") {
            std::vector<Value> vals;
            for (const auto& kv : pr->entries) vals.push_back(make_jstring(kv.second));
            result = Value(std::make_shared<JEnumerationObj>(std::move(vals)));
            return true;
        }
        if (sig == "load(Ljava/io/InputStream;)V") {
            if (!args.empty() && args.at(0).is_ref()) {
                JStreamObj* stream = dynamic_cast<JStreamObj*>(args.at(0).as_ref().get());
                if (!stream) {
                    if (auto* ho = dynamic_cast<HostObj*>(args.at(0).as_ref().get())) {
                        stream = ho->as<JStreamObj>();
                        if (!stream) {
                            if (auto* bytes = ho->as<std::vector<std::uint8_t>>()) {
                                pr->load(*bytes);
                                return true;
                            }
                        }
                    }
                }
                if (stream && stream->pos < stream->data.size()) {
                    std::vector<std::uint8_t> rest(stream->data.begin() + static_cast<std::ptrdiff_t>(stream->pos),
                                                   stream->data.end());
                    stream->pos = stream->data.size();
                    pr->load(rest);
                }
            }
            return true;
        }
        if (sig == "store(Ljava/io/OutputStream;Ljava/lang/String;)V") {
            if (!args.empty() && args.at(0).is_ref()) {
                std::u16string comments = (args.size() > 1 && !args.at(1).is_null())
                                              ? jstring_value(args.at(1))
                                              : std::u16string();
                auto bytes = pr->store(comments);
                JStreamObj* stream = dynamic_cast<JStreamObj*>(args.at(0).as_ref().get());
                if (!stream) {
                    if (auto* ho = dynamic_cast<HostObj*>(args.at(0).as_ref().get())) {
                        stream = ho->as<JStreamObj>();
                    }
                }
                if (stream && stream->is_output) {
                    stream->data.insert(stream->data.end(), bytes.begin(), bytes.end());
                }
            }
            return true;
        }
        if (sig == "get(Ljava/lang/Object;)Ljava/lang/Object;") {
            if (args.empty() || args.at(0).is_null()) { result = Value::null(); return true; }
            auto v = pr->get_property(Libraries::str(args.at(0)));
            result = v ? make_jstring(*v) : Value::null();
            return true;
        }
        if (sig == "containsKey(Ljava/lang/Object;)Z") {
            if (args.empty() || args.at(0).is_null()) { result = Value(static_cast<std::int32_t>(0)); return true; }
            result = Value(static_cast<std::int32_t>(pr->entries.count(Libraries::str(args.at(0))) != 0));
            return true;
        }
        if (sig == "size()I") { result = Value(static_cast<std::int32_t>(pr->entries.size())); return true; }
        if (sig == "isEmpty()Z") { result = Value(static_cast<std::int32_t>(pr->entries.empty())); return true; }
        if (sig == "clear()V") { pr->entries.clear(); return true; }
        return false;
    }
    if (auto* tm = dynamic_cast<JTimerObj*>(obj.get())) {
        if (sig == "cancel()V") { tm->cancel(); return true; }
        if (sig == "purge()I") { result = Value(static_cast<std::int32_t>(tm->purge())); return true; }
        if (name == "schedule" || name == "scheduleAtFixedRate") {
            bool fixed_rate = (name == "scheduleAtFixedRate");
            if (args.empty()) throw JavaThrow("java/lang/NullPointerException", "Timer.schedule");
            Value task = args.at(0);
            std::int64_t delay_ms = 0;
            std::int64_t period_ms = 0;
            if (args.size() >= 2) {
                if (args.at(1).is_ref()) {
                    if (auto* d = dynamic_cast<JDateObj*>(args.at(1).as_ref().get())) {
                        delay_ms = std::max<std::int64_t>(0, d->time_millis - current_time_millis());
                    }
                    if (args.size() >= 3) period_ms = as_long(args.at(2));
                } else {
                    delay_ms = as_long(args.at(1));
                    if (args.size() >= 3) period_ms = as_long(args.at(2));
                }
            }
            tm->schedule(task, delay_ms, period_ms, fixed_rate, Vm::current);
            return true;
        }
        return false;
    }
    if (auto* tt = dynamic_cast<JTimerTaskObj*>(obj.get())) {
        if (sig == "cancel()Z") { result = Value(static_cast<std::int32_t>(tt->cancel() ? 1 : 0)); return true; }
        if (sig == "scheduledExecutionTime()J") { result = Value(tt->scheduled_execution_time()); return true; }
        if (sig == "run()V") {
            if (!tt->runnable.is_null() && Vm::current && !Vm::current->stopped()) {
                std::string owner = tt->runnable.as_ref()
                                        ? std::string(tt->runnable.as_ref()->java_class_name())
                                        : "java/lang/Runnable";
                Vm::current->invoke_virtual_internal(182, tt->runnable, owner, "run", "()V", {});
            }
            return true;
        }
        return false;
    }
    if (auto* bs = dynamic_cast<JBitSetObj*>(obj.get())) {
        auto bit_at = [&](std::size_t idx) -> bool {
            return idx < bs->bits_.size() ? bs->bits_[idx] : false;
        };
        auto set_range = [&](std::size_t from, std::size_t to, bool val) {
            if (from > to) throw JavaThrow("java/lang/IndexOutOfBoundsException", "BitSet range");
            if (to > 0) bs->ensure_bit(to - 1);
            for (std::size_t i = from; i < to; ++i) bs->bits_[i] = val;
        };
        auto flip_range = [&](std::size_t from, std::size_t to) {
            if (from > to) throw JavaThrow("java/lang/IndexOutOfBoundsException", "BitSet range");
            if (to > 0) bs->ensure_bit(to - 1);
            for (std::size_t i = from; i < to; ++i) bs->bits_[i] = !bs->bits_[i];
        };
        auto check_idx = [&](std::int32_t idx) -> std::size_t {
            if (idx < 0) throw JavaThrow("java/lang/IndexOutOfBoundsException", "BitSet index < 0");
            return static_cast<std::size_t>(idx);
        };
        auto other_bs = [&](const Value& v) -> JBitSetObj* {
            if (v.is_null() || !v.is_ref()) {
                throw JavaThrow("java/lang/NullPointerException", "BitSet operand is null");
            }
            auto* o = dynamic_cast<JBitSetObj*>(v.as_ref().get());
            if (!o) throw JavaThrow("java/lang/ClassCastException", "Expected BitSet");
            return o;
        };

        if (sig == "set(I)V") {
            std::size_t i = check_idx(as_int(args.at(0)));
            bs->ensure_bit(i);
            bs->bits_[i] = true;
            return true;
        }
        if (sig == "set(IZ)V") {
            std::size_t i = check_idx(as_int(args.at(0)));
            bool val = as_int(args.at(1)) != 0;
            bs->ensure_bit(i);
            bs->bits_[i] = val;
            return true;
        }
        if (sig == "set(II)V") {
            std::size_t from = check_idx(as_int(args.at(0)));
            std::size_t to = check_idx(as_int(args.at(1)));
            set_range(from, to, true);
            return true;
        }
        if (sig == "clear(I)V") {
            std::size_t i = check_idx(as_int(args.at(0)));
            if (i < bs->bits_.size()) bs->bits_[i] = false;
            return true;
        }
        if (sig == "clear(II)V") {
            std::size_t from = check_idx(as_int(args.at(0)));
            std::size_t to = check_idx(as_int(args.at(1)));
            if (from > to) throw JavaThrow("java/lang/IndexOutOfBoundsException", "BitSet range");
            std::size_t limit = std::min(to, bs->bits_.size());
            for (std::size_t i = from; i < limit; ++i) bs->bits_[i] = false;
            return true;
        }
        if (sig == "clear()V") {
            std::fill(bs->bits_.begin(), bs->bits_.end(), false);
            return true;
        }
        if (sig == "flip(I)V") {
            std::size_t i = check_idx(as_int(args.at(0)));
            bs->ensure_bit(i);
            bs->bits_[i] = !bs->bits_[i];
            return true;
        }
        if (sig == "flip(II)V") {
            std::size_t from = check_idx(as_int(args.at(0)));
            std::size_t to = check_idx(as_int(args.at(1)));
            flip_range(from, to);
            return true;
        }
        if (sig == "get(I)Z") {
            std::size_t i = check_idx(as_int(args.at(0)));
            result = Value(static_cast<std::int32_t>(bit_at(i) ? 1 : 0));
            return true;
        }
        if (sig == "cardinality()I") {
            std::int32_t count = 0;
            for (bool b : bs->bits_) if (b) ++count;
            result = Value(count);
            return true;
        }
        if (sig == "size()I") {
            result = Value(static_cast<std::int32_t>(bs->bits_.size()));
            return true;
        }
        if (sig == "length()I") {
            std::int32_t last = 0;
            for (std::size_t i = 0; i < bs->bits_.size(); ++i) {
                if (bs->bits_[i]) last = static_cast<std::int32_t>(i + 1);
            }
            result = Value(last);
            return true;
        }
        if (sig == "isEmpty()Z") {
            bool empty = true;
            for (bool b : bs->bits_) if (b) { empty = false; break; }
            result = Value(static_cast<std::int32_t>(empty ? 1 : 0));
            return true;
        }
        if (sig == "and(Ljava/util/BitSet;)V") {
            JBitSetObj* o = other_bs(args.at(0));
            std::size_t n = std::min(bs->bits_.size(), o->bits_.size());
            for (std::size_t i = 0; i < n; ++i) bs->bits_[i] = (bs->bits_[i] && o->bits_[i]);
            for (std::size_t i = n; i < bs->bits_.size(); ++i) bs->bits_[i] = false;
            return true;
        }
        if (sig == "or(Ljava/util/BitSet;)V") {
            JBitSetObj* o = other_bs(args.at(0));
            bs->ensure_bit(o->bits_.size() ? o->bits_.size() - 1 : 0);
            if (!o->bits_.empty()) {
                for (std::size_t i = 0; i < o->bits_.size(); ++i) {
                    if (o->bits_[i]) bs->bits_[i] = true;
                }
            }
            return true;
        }
        if (sig == "xor(Ljava/util/BitSet;)V") {
            JBitSetObj* o = other_bs(args.at(0));
            if (!o->bits_.empty()) {
                bs->ensure_bit(o->bits_.size() - 1);
                for (std::size_t i = 0; i < o->bits_.size(); ++i) {
                    bs->bits_[i] = (bs->bits_[i] != o->bits_[i]);
                }
            }
            return true;
        }
        if (sig == "andNot(Ljava/util/BitSet;)V") {
            JBitSetObj* o = other_bs(args.at(0));
            std::size_t n = std::min(bs->bits_.size(), o->bits_.size());
            for (std::size_t i = 0; i < n; ++i) {
                if (o->bits_[i]) bs->bits_[i] = false;
            }
            return true;
        }
        if (sig == "intersects(Ljava/util/BitSet;)Z") {
            JBitSetObj* o = other_bs(args.at(0));
            std::size_t n = std::min(bs->bits_.size(), o->bits_.size());
            bool hit = false;
            for (std::size_t i = 0; i < n; ++i) {
                if (bs->bits_[i] && o->bits_[i]) { hit = true; break; }
            }
            result = Value(static_cast<std::int32_t>(hit ? 1 : 0));
            return true;
        }
        if (sig == "equals(Ljava/lang/Object;)Z") {
            if (args.empty() || args.at(0).is_null() || !args.at(0).is_ref()) {
                result = Value(static_cast<std::int32_t>(0));
                return true;
            }
            auto* o = dynamic_cast<JBitSetObj*>(args.at(0).as_ref().get());
            if (!o) { result = Value(static_cast<std::int32_t>(0)); return true; }
            std::size_t n = std::max(bs->bits_.size(), o->bits_.size());
            bool eq = true;
            for (std::size_t i = 0; i < n; ++i) {
                if (bit_at(i) != (i < o->bits_.size() ? o->bits_[i] : false)) { eq = false; break; }
            }
            result = Value(static_cast<std::int32_t>(eq ? 1 : 0));
            return true;
        }
        if (sig == "hashCode()I") {
            std::int64_t h = 1234;
            for (std::size_t i = 0; i < bs->bits_.size(); ++i) {
                if (bs->bits_[i]) h ^= static_cast<std::int64_t>(i + 1) * 0x9e3779b97f4a7c15LL;
            }
            result = Value(static_cast<std::int32_t>(h ^ (h >> 32)));
            return true;
        }
        if (sig == "toString()Ljava/lang/String;") {
            std::string out = "{";
            bool first = true;
            for (std::size_t i = 0; i < bs->bits_.size(); ++i) {
                if (bs->bits_[i]) {
                    if (!first) out += ", ";
                    out += std::to_string(i);
                    first = false;
                }
            }
            out += "}";
            result = make_jstring(java_format::from_utf8(out));
            return true;
        }
        return false;
    }
    return false;
}

}  // namespace microemu::interp
