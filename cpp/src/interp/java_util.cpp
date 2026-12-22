#include "interp/java_util.hpp"

#include <algorithm>
#include <charconv>
#include <chrono>
#include <cstdlib>
#include <sstream>

#include "interp/java_format.hpp"
#include "interp/java_throw.hpp"
#include "interp/libraries.hpp"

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
    // UWP/Windows Phone devices run in UTC in the emulator; local offset is read from the CRT.
    // Portable offset (localtime_r and tm_gmtoff are not available on MSVC): the UTC wall-clock
    // fields of `now`, read back as local time, differ from `now` by the local UTC offset.
    std::time_t now = std::time(nullptr);
    std::tm gm = *std::gmtime(&now);
    const std::tm lt = *std::localtime(&now);
    gm.tm_isdst = lt.tm_isdst;
    const std::time_t gm_as_local = std::mktime(&gm);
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
        case 5: return static_cast<int>(cd.day);
        case 6: return day_of_year(cd.year, cd.month, cd.day);
        case 7: return day_of_week(days);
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
        case 10: h = (h >= 12 ? 12 : 0) + (value % 12); break;
        case 11: h = value; break;
        case 12: mi = value; break;
        case 13: s = value; break;
        case 14: ms = value; break;
        case 9: h = (value == 1 ? 12 : 0) + (h % 12); break;
        default: break;
    }
    set_fields(y, mo - 1, d, h, mi, s, ms);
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

void JPropertiesObj::load(const std::vector<std::uint8_t>& bytes) {
    std::istringstream iss(std::string(reinterpret_cast<const char*>(bytes.data()), bytes.size()));
    std::string line;
    while (std::getline(iss, line)) {
        if (!line.empty() && line.back() == '\r') line.pop_back();
        std::size_t a = line.find_first_not_of(" \t\f");
        if (a == std::string::npos || line[a] == '#' || line[a] == '!') continue;
        std::size_t eq = line.find_first_of("=:", a);
        std::string key, val;
        if (eq == std::string::npos) {
            key = line.substr(a);
        } else {
            std::size_t b = line.find_last_not_of(" \t\f", eq);
            key = b == std::string::npos ? "" : line.substr(a, b - a + 1);
            std::size_t v = line.find_first_not_of(" \t\f", eq + 1);
            val = v == std::string::npos ? "" : line.substr(v);
        }
        entries[java_format::from_utf8(key)] = java_format::from_utf8(val);
    }
}

std::optional<std::int32_t> JavaUtil::get_static_field(const std::string& owner,
                                                       const std::string& name) {
    if (owner == "java/util/Calendar" || owner == "java/util/GregorianCalendar") {
        auto it = calendar_constants().find(name);
        if (it != calendar_constants().end()) return it->second;
    }
    return std::nullopt;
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
    return Value::null();
}

namespace {
bool arrays_call(const std::string& name, const std::vector<Value>& args, Value& result) {
    if (args.empty() || !args.at(0).is_ref()) return false;
    auto* arr = dynamic_cast<ArrayObj*>(args.at(0).as_ref().get());
    if (!arr) return false;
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
            if (a.is_int()) return as_int(a) < as_int(b);
            if (a.is_long()) return as_long(a) < as_long(b);
            if (a.is_float()) return as_float(a) < as_float(b);
            if (a.is_double()) return as_double(a) < as_double(b);
            return value_equal(a, b) ? false : value_hash(a) < value_hash(b);
        });
        return true;
    }
    if (name == "binarySearch") {
        if (args.size() < 2) return false;
        const Value& key = args.at(1);
        auto cmp = [](const Value& a, const Value& b) -> int {
            if (a.is_int()) { auto x = as_int(a), y = as_int(b); return x < y ? -1 : (x > y ? 1 : 0); }
            if (a.is_long()) { auto x = as_long(a), y = as_long(b); return x < y ? -1 : (x > y ? 1 : 0); }
            if (a.is_float()) { auto x = as_float(a), y = as_float(b); return x < y ? -1 : (x > y ? 1 : 0); }
            if (a.is_double()) { auto x = as_double(a), y = as_double(b); return x < y ? -1 : (x > y ? 1 : 0); }
            if (value_equal(a, b)) return 0;
            return value_hash(a) < value_hash(b) ? -1 : 1;
        };
        int lo = 0;
        int hi = static_cast<int>(arr->length()) - 1;
        while (lo <= hi) {
            int mid = lo + (hi - lo) / 2;
            int c = cmp(arr->elements[static_cast<std::size_t>(mid)], key);
            if (c < 0) lo = mid + 1;
            else if (c > 0) hi = mid - 1;
            else { result = Value(static_cast<std::int32_t>(mid)); return true; }
        }
        result = Value(static_cast<std::int32_t>(-(lo + 1)));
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
    if (name == "reverse" && !args.empty() && args.at(0).is_ref()) {
        if (auto* l = dynamic_cast<JArrayListObj*>(args.at(0).as_ref().get())) {
            std::reverse(l->items.begin(), l->items.end());
            return true;
        }
        if (auto* v = dynamic_cast<JVectorObj*>(args.at(0).as_ref().get())) {
            std::reverse(v->items.begin(), v->items.end());
            return true;
        }
    }
    if (name == "sort" && !args.empty() && args.at(0).is_ref()) {
        auto less = [](const Value& a, const Value& b) {
            if (a.is_int()) return as_int(a) < as_int(b);
            if (a.is_long()) return as_long(a) < as_long(b);
            if (a.is_float()) return as_float(a) < as_float(b);
            if (a.is_double()) return as_double(a) < as_double(b);
            return value_equal(a, b) ? false : value_hash(a) < value_hash(b);
        };
        if (auto* l = dynamic_cast<JArrayListObj*>(args.at(0).as_ref().get())) {
            std::sort(l->items.begin(), l->items.end(), less);
            return true;
        }
        if (auto* v = dynamic_cast<JVectorObj*>(args.at(0).as_ref().get())) {
            std::sort(v->items.begin(), v->items.end(), less);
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
        if (sig == "clear(I)V") { return true; }
        if (sig == "isSet(I)Z") { result = Value(static_cast<std::int32_t>(1)); return true; }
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
            auto v = pr->get_property(jstring_value(args.at(0)));
            result = v ? make_jstring(*v) : Value::null();
            return true;
        }
        if (sig == "getProperty(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/String;") {
            auto v = pr->get_property(jstring_value(args.at(0)), jstring_value(args.at(1)));
            result = v ? make_jstring(*v) : Value::null();
            return true;
        }
        if (sig == "setProperty(Ljava/lang/String;Ljava/lang/String;)Ljava/lang/Object;" ||
            sig == "put(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;") {
            auto prev = pr->set_property(jstring_value(args.at(0)), jstring_value(args.at(1)));
            result = prev ? make_jstring(*prev) : Value::null();
            return true;
        }
        if (sig == "propertyNames()Ljava/util/Enumeration;" || sig == "keys()Ljava/util/Enumeration;") {
            std::vector<Value> keys;
            for (const auto& kv : pr->entries) keys.push_back(make_jstring(kv.first));
            result = Value(std::make_shared<JEnumerationObj>(std::move(keys)));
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
                if (auto* stream = dynamic_cast<JStreamObj*>(args.at(0).as_ref().get())) {
                    if (stream->pos < stream->data.size()) {
                        std::vector<std::uint8_t> rest(stream->data.begin() + static_cast<std::ptrdiff_t>(stream->pos),
                                                       stream->data.end());
                        stream->pos = stream->data.size();
                        pr->load(rest);
                    }
                } else if (auto* ho = dynamic_cast<HostObj*>(args.at(0).as_ref().get())) {
                    if (auto* bytes = ho->as<std::vector<std::uint8_t>>()) pr->load(*bytes);
                }
            }
            return true;
        }
        if (sig == "get(Ljava/lang/Object;)Ljava/lang/Object;") {
            auto v = pr->get_property(jstring_value(args.at(0)));
            result = v ? make_jstring(*v) : Value::null();
            return true;
        }
        if (sig == "containsKey(Ljava/lang/Object;)Z") {
            result = Value(static_cast<std::int32_t>(pr->entries.count(jstring_value(args.at(0))) != 0));
            return true;
        }
        if (sig == "size()I") { result = Value(static_cast<std::int32_t>(pr->entries.size())); return true; }
        if (sig == "isEmpty()Z") { result = Value(static_cast<std::int32_t>(pr->entries.empty())); return true; }
        if (sig == "clear()V") { pr->entries.clear(); return true; }
        return false;
    }
    return false;
}

}  // namespace microemu::interp
