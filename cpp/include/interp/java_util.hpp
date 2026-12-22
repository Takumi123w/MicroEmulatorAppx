// Port of uwp-template/Interp/JavaUtil.cs: host implementations of java.util.Calendar,
// TimeZone, StringTokenizer, Properties, Arrays and Collections.
#pragma once

#include <cstdint>
#include <map>
#include <optional>
#include <string>
#include <vector>

#include "interp/java_collections.hpp"
#include "interp/runtime_objects.hpp"

namespace microemu::interp {

class JTimeZoneObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/TimeZone"; }
    JTimeZoneObj(std::string id, std::int32_t raw_offset_ms);
    static std::shared_ptr<JTimeZoneObj> default_zone();
    static std::shared_ptr<JTimeZoneObj> from_id(const std::string& id);

    std::string id;
    std::int32_t raw_offset_ms;
};

class JCalendarObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/GregorianCalendar"; }
    explicit JCalendarObj(std::shared_ptr<JTimeZoneObj> zone = nullptr);

    int get_field(int field) const;
    void set_field(int field, int value);
    void set_fields(int year, int month0, int day, int hour, int minute, int second, int millis = 0);
    void add(int field, int amount);
    void roll(int field, int amount);
    int get_minimum(int field) const;
    int get_maximum(int field) const;
    int get_actual_maximum(int field) const;

    std::int64_t time_millis;
    std::shared_ptr<JTimeZoneObj> zone;
};

class JStringTokenizerObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/StringTokenizer"; }
    JStringTokenizerObj(std::u16string str, std::u16string delims, bool ret_delims);

    bool has_more_tokens();
    std::u16string next_token();
    std::u16string next_token(const std::u16string& delims);
    int count_tokens() const;

private:
    bool is_delim(char16_t c) const;
    std::size_t skip_delims(std::size_t start) const;

    std::u16string str_;
    std::u16string delims_;
    bool ret_delims_;
    std::size_t pos_ = 0;
};

class JPropertiesObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/Properties"; }
    explicit JPropertiesObj(std::shared_ptr<JPropertiesObj> defaults = nullptr);

    std::optional<std::u16string> get_property(const std::u16string& key,
                                               const std::optional<std::u16string>& def = std::nullopt) const;
    std::optional<std::u16string> set_property(const std::u16string& key, const std::u16string& value);
    void load(const std::vector<std::uint8_t>& bytes);
    std::vector<std::uint8_t> store(const std::u16string& comments = u"") const;

    std::map<std::u16string, std::u16string> entries;
    std::shared_ptr<JPropertiesObj> defaults;
};

class JavaUtil {
public:
    static std::optional<std::int32_t> get_static_field(const std::string& owner, const std::string& name);
    static Value new_instance(const std::string& cls, const std::vector<Value>& args);
    static bool try_invoke_static(const std::string& owner, const std::string& name, const std::string& desc,
                                  const std::vector<Value>& args, Value& result);
    static bool try_invoke_virtual(const Value& recv, const std::string& name, const std::string& desc,
                                   const std::vector<Value>& args, Value& result);
};

}  // namespace microemu::interp
