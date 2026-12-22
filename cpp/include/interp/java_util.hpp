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

class JTimerObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/Timer"; }
    explicit JTimerObj(std::string name = "Timer", bool is_daemon = false);
    ~JTimerObj() override;

    void schedule(const Value& task, std::int64_t delay_ms, std::int64_t period_ms,
                  bool fixed_rate, Vm* vm);
    void cancel();
    int purge();

    std::string name;
    bool is_daemon = false;

private:
    struct ScheduledTask {
        Value task;
        std::chrono::steady_clock::time_point next_run;
        std::chrono::milliseconds period{0};
        bool fixed_rate = false;
        bool cancelled = false;
        bool executing = false;
        std::uint64_t seq = 0;
    };

    void worker_loop();
    void invoke_task_run(const Value& task, Vm* vm);

    std::mutex mutex_;
    std::condition_variable cv_;
    std::vector<ScheduledTask> tasks_;
    std::uint64_t next_seq_ = 0;
    bool cancelled_ = false;
    bool stopped_ = false;
    bool thread_started_ = false;
    std::thread worker_;
    Vm* vm_ = nullptr;
};

class JTimerTaskObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/TimerTask"; }
    JTimerTaskObj() = default;

    bool cancel();
    std::int64_t scheduled_execution_time() const noexcept;

    Value runnable;
    std::int64_t scheduled_time_ms = 0;
    bool cancelled = false;
    bool scheduled = false;
    mutable std::mutex mutex;
};

class JBitSetObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/BitSet"; }
    explicit JBitSetObj(std::size_t nbits = 64) : bits_(nbits, false) {}

    void ensure_bit(std::size_t idx) {
        if (idx >= bits_.size()) bits_.resize(idx + 1, false);
    }

    std::vector<bool> bits_;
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
