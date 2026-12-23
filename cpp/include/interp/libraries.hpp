// Port of uwp-template/Interp/Libraries.cs: hand-written host implementations of the CLDC
// java.lang, java.util and java.io classes used by MIDlets, plus interpreted Java threads.
#pragma once

#include <chrono>
#include <condition_variable>
#include <cstdint>
#include <functional>
#include <map>
#include <memory>
#include <mutex>
#include <optional>
#include <random>
#include <string>
#include <utility>
#include <thread>
#include <unordered_map>
#include <vector>

#include "interp/java_collections.hpp"
#include "interp/object_model.hpp"
#include "interp/runtime_objects.hpp"

namespace microemu::interp {

class Vm;

class JVectorObj : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/Vector"; }
    std::vector<Value> items;
};

class JStackObj final : public JVectorObj {
public:
    const char* java_class_name() const noexcept override { return "java/util/Stack"; }
};

class JRandomObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/util/Random"; }
    JRandomObj();
    explicit JRandomObj(std::int64_t seed);
    std::int32_t next_int();
    std::int32_t next_int(std::int32_t bound);
    std::int64_t next_long();
    float next_float();
    double next_double();
    bool next_boolean();
    void set_seed(std::int64_t seed);
    void next_bytes(std::vector<std::int8_t>& out);
    // java.util.Random.next(int): protected in Java, reachable through dispatch.
    std::int32_t next(int bits);

private:
    std::mutex mutex_;
    // The JDK 48-bit linear congruential state (Runtime/src/java/util/Random.java).
    std::int64_t seed_ = 0;
    std::int32_t next_locked(int bits);
};

// java.util.Hashtable with the layout of Runtime/src/java/util/Hashtable.java: chained buckets
// indexed by key.hashCode() % length, the newest entry at the head of its chain (index 0), and a
// rehash to 2n+1 when the count reaches the table length. Iteration is bucket order, chain head
// first, so keys()/elements() come out in the same order as the rt.
class JHashtableObj final : public Object {
public:
    struct Entry {
        std::int32_t hash;
        Value key;
        Value value;
    };
    using Chain = std::vector<Entry>;

    explicit JHashtableObj(std::size_t capacity = 11) : table(capacity == 0 ? 1 : capacity) {}
    const char* java_class_name() const noexcept override { return "java/util/Hashtable"; }

    // (key, value) pairs in rt iteration order.
    std::vector<std::pair<Value, Value>> pairs() const {
        std::vector<std::pair<Value, Value>> out;
        out.reserve(count);
        for (const auto& chain : table) {
            for (const auto& e : chain) out.emplace_back(e.key, e.value);
        }
        return out;
    }

    std::vector<Chain> table;
    std::size_t count = 0;
};

class JPrintStreamObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/io/PrintStream"; }
    void print(const std::u16string& s);
    void println(const std::u16string& s);
};

class JRuntimeObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/lang/Runtime"; }
};

class JBoxedObj final : public Object {
public:
    JBoxedObj(std::string kind, std::int32_t value);
    const char* java_class_name() const noexcept override { return class_name_.c_str(); }
    std::int32_t value() const noexcept { return value_; }
    const std::string& kind() const noexcept { return kind_; }

private:
    std::string kind_;
    std::string class_name_;
    std::int32_t value_;
};

class JStringBuilderObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return "java/lang/StringBuilder"; }
    std::u16string value;
};

// A java.io.InputStream / OutputStream backed by a byte buffer, or an open Connection stream.
class JStreamObj final : public Object {
public:
    const char* java_class_name() const noexcept override {
        return is_output ? "java/io/OutputStream" : "java/io/InputStream";
    }
    JStreamObj(bool is_output, std::vector<std::uint8_t> data = {});

    std::vector<std::uint8_t> data;
    std::size_t pos = 0;
    bool is_output;
    bool closed = false;
    std::size_t mark_pos = 0;
    // InputStreamReader: low surrogate still to be returned by the next read.
    std::int32_t pending_low = -1;
    // Concrete rt stream class (ByteArrayInputStream, DataOutputStream, ...); empty for generic buffers.
    std::string java_class;
    // DataOutputStream.written (only bytes written through this filter, not pre-existing buffer data).
    std::size_t written = 0;
};

// A filter stream (DataInputStream, DataOutputStream, InputStreamReader) wrapping an interpreted
// java.io.InputStream / OutputStream. The byte-buffer fast path uses JStreamObj instead.
class JFilterStreamObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return java_class.c_str(); }
    JFilterStreamObj(std::string cls, Value inner) : java_class(std::move(cls)), inner(std::move(inner)) {}

    std::string java_class;
    Value inner;
    std::size_t written = 0;
    std::int32_t pending_low = -1;
};

// java.lang.Thread created or inherited by interpreted code.
class JThreadObj final : public std::enable_shared_from_this<JThreadObj>, public Object {
public:
    const char* java_class_name() const noexcept override { return "java/lang/Thread"; }
    explicit JThreadObj(Vm* vm);

    static std::shared_ptr<JThreadObj> current();
    static bool clear_interrupted();
    void interrupt();
    bool is_interrupted() const noexcept { return interrupted_.load(std::memory_order_acquire); }
    bool is_alive() const noexcept;
    void join(std::int64_t ms);
    void start(const Value& target, const Value& self);
    static void sleep(std::int64_t ms);

    std::string name = "Thread";
    std::int32_t priority = 5;
    bool daemon = false;

    // Runnable target and the Thread object itself, read by the thread start path.
    Value target_;
    Value self_;

private:
    Vm* vm_;
    std::thread thread_;
    std::atomic<bool> started_{false};
    std::atomic<bool> finished_{false};
    std::atomic<bool> interrupted_{false};
    std::mutex sleep_mutex_;
    std::condition_variable sleep_cv_;
};

// Connector resource / stream handle (javax.microedition.io).
class JConnectionObj final : public Object {
public:
    const char* java_class_name() const noexcept override { return connection_class.c_str(); }
    JConnectionObj(std::string connection_class, std::vector<std::uint8_t> data,
                   std::function<void(const std::string&, const std::vector<std::uint8_t>&)> on_flush = {})
        : connection_class(std::move(connection_class)),
          input(std::make_shared<JStreamObj>(false, std::move(data))),
          output(std::make_shared<JStreamObj>(true)),
          on_flush(std::move(on_flush)) {}

    std::string url;
    std::string connection_class;
    std::shared_ptr<JStreamObj> input;
    std::shared_ptr<JStreamObj> output;
    std::map<std::string, std::string> headers;
    int response_code = 200;
    std::function<void(const std::string&, const std::vector<std::uint8_t>&)> on_flush;
};

class Libraries {
public:
    // String.valueOf(Object) equivalent, returning UTF-16 Java text.
    static std::u16string str(const Value& v);

    static std::optional<Value> get_static_field(const std::string& owner, const std::string& name);
    static Value new_instance(Vm& vm, const std::string& cls, const std::string& desc,
                              const std::vector<Value>& args);
    static void init_super(Vm& vm, JObject& obj, const std::string& owner,
                           const std::string& desc, const std::vector<Value>& args);
    static bool try_invoke_static(const std::string& owner, const std::string& name,
                                  const std::string& desc, const std::vector<Value>& args,
                                  Value& result);
    static bool try_invoke_virtual(const Value& recv, const std::string& owner,
                                   const std::string& name, const std::string& desc,
                                   const std::vector<Value>& args, Value& result);
    // java.io.InputStreamReader over a byte stream: UTF-8 decoding as in Runtime/src/java/io.
    static bool try_invoke_reader(const std::shared_ptr<JStreamObj>& st, const std::string& name,
                                  const std::vector<Value>& args, Value& result);
    // Filter streams over an interpreted (user-defined) InputStream / OutputStream.
    static bool try_invoke_filter_stream(Vm& vm, const std::shared_ptr<JFilterStreamObj>& fs,
                                         const std::string& name, const std::string& desc,
                                         const std::vector<Value>& args, Value& result);
    // java.lang.Enum state of an enum constant (set by Enum.<init>, read by name()/ordinal()/...).
    static void enum_init(JObject& obj, const std::vector<Value>& args);
    static bool try_invoke_enum(JObject& obj, const std::string& name, const std::vector<Value>& args,
                                Value& result);
    static bool try_string(const std::u16string& s, const std::string& name,
                           const std::string& desc, const std::vector<Value>& args, Value& result);

    static std::shared_ptr<Value> unhandled();
};

}  // namespace microemu::interp
