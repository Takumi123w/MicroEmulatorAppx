// Port of uwp-template/Interp/ClassModel.cs: class-file model and parser.
// Constant-pool entries are a tagged struct rather than the C# object array; see CpEntry.
#pragma once

#include <array>
#include <atomic>
#include <condition_variable>
#include <cstddef>
#include <cstdint>
#include <map>
#include <memory>
#include <mutex>
#include <optional>
#include <stdexcept>
#include <string>
#include <unordered_map>
#include <vector>

#include "interp/value.hpp"

namespace microemu::interp {

class ClassFormatException : public std::runtime_error {
public:
    using std::runtime_error::runtime_error;
};

// One constant-pool slot. Which fields are meaningful depends on `tag`:
//   1 Utf8: utf8                       3 Integer: i32          4 Float: f32
//   5 Long: i64                        6 Double: f64
//   7 Class, 8 String, 16 MethodType, 19 Module, 20 Package: a = index (u16)
//   9-12 field/method/interface/NameAndType refs, 17 Dynamic, 18 InvokeDynamic: a, b (u16 each)
//   15 MethodHandle: a = reference kind (u8), b = index (u16)
struct CpEntry {
    std::uint8_t tag = 0;
    std::string utf8;
    std::int32_t i32 = 0;
    std::int64_t i64 = 0;
    float f32 = 0;
    double f64 = 0;
    std::uint16_t a = 0;
    std::uint16_t b = 0;
};

struct JClass;

struct JMethod {
    JClass* owner = nullptr;
    std::string name;
    std::string desc;
    bool is_static = false;
    bool is_synchronized = false;
    int max_locals = 0;
    int max_stack = 0;
    std::vector<std::uint8_t> code;
    // {start, end, handler, catch_type_cp_index}
    std::vector<std::array<int, 4>> handlers;
    std::vector<std::string> params;
    std::string ret;
    // Resolved constant-pool references, indexed by cp index (filled by the interpreter).
    std::vector<Value> cp_refs;
    // Decoded instruction stream (populated by Exec when the port reaches it).
    std::shared_ptr<void> decoded_code;
    // Tiered JIT state (populated by Jit when the port reaches it).
    int jit_call_count = 0;
    int jit_state = 0;
};

struct JClass : public std::enable_shared_from_this<JClass> {
    explicit JClass(std::string n) : name(std::move(n)) {}

    std::string name;
    std::optional<std::string> super_name;
    std::shared_ptr<JClass> super;
    std::vector<std::string> interfaces;
    std::vector<CpEntry> cp;
    std::vector<std::pair<std::string, std::string>> inst_fields;  // {name, desc}

    // Static storage: by simple name (Statics) and by "name:desc" key (TypedStatics), plus a flat
    // slot array addressed through static_slot_map.
    std::map<std::string, Value> statics;
    std::map<std::string, Value> typed_statics;
    std::map<std::string, std::size_t> static_slot_map;
    std::vector<Value> static_slots;
    mutable std::mutex statics_mutex;

    std::vector<std::shared_ptr<JMethod>> methods;
    std::vector<std::vector<int>> bootstrap_methods;  // {method_handle, args...}

    bool is_interface = false;
    bool is_abstract = false;
    bool is_enum = false;
    std::atomic<bool> initialized{false};

    // Class-init state (JVM spec 5.5): 0 uninitialised, 1 initialising, 2 initialised.
    std::atomic<int> init_state{0};
    std::atomic<int> init_thread_id{-1};
    std::mutex init_mutex;
    std::condition_variable init_cv;

    // Interpreter caches. method_cache maps "name+desc" to a method (nullptr means none).
    std::mutex cache_mutex;
    std::unordered_map<std::string, JMethod*> method_cache;
    std::unordered_map<std::string, bool> subtype_cache;

    // Instance field slot layout across the superclass chain, built once per class.
    void ensure_field_slots();
    bool field_slots_ready() const noexcept { return field_slot_ready_.load(); }
    std::map<std::string, std::size_t> field_slot_map;
    std::vector<Value> default_slot_values;
    std::size_t inst_slot_count = 0;

private:
    std::atomic<bool> field_slot_ready_{false};
    std::mutex slot_map_mutex_;
};

class ClassParser {
public:
    // Parses a class file. Throws ClassFormatException for malformed input.
    static std::shared_ptr<JClass> parse(const std::uint8_t* data, std::size_t size);
    static std::shared_ptr<JClass> parse(const std::vector<std::uint8_t>& bytes) {
        return parse(bytes.data(), bytes.size());
    }

    // Internal class name for a CONSTANT_Class entry at idx.
    static const std::string& class_name(const std::vector<CpEntry>& cp, std::size_t idx);

    // Value of a ConstantValue attribute or an ldc of an int, long, float, double or String entry.
    // Class constants are resolved by the VM (they need java.lang.Class objects) and are rejected here.
    static Value constant(const std::vector<CpEntry>& cp, std::size_t idx);

    static Value default_value(const std::string& desc);

    // Parameter descriptors, e.g. "(I[Ljava/lang/String;)V" -> {"I", "[Ljava/lang/String;"}.
    static std::vector<std::string> param_descs(const std::string& desc);

    static bool is_wide_desc(const std::string& d) { return d == "J" || d == "D"; }
};

}  // namespace microemu::interp
