// Port of uwp-template/Interp/Vm.cs: class initialisation, object/field storage, method lookup,
// invocation, Java value conversions, type tests, exception handlers and the interpreter lock.
#pragma once

#include <atomic>
#include <cstdint>
#include <functional>
#include <memory>
#include <mutex>
#include <optional>
#include <string>
#include <vector>

#include "interp/class_table.hpp"
#include "interp/host_sig.hpp"
#include "interp/runtime_objects.hpp"

namespace microemu::interp {

class Vm {
public:
    explicit Vm(std::shared_ptr<ClassTable> classes);
    ~Vm();

    // Most recently created VM: library code that calls back into interpreted code uses it.
    static Vm* current;
    static std::function<void(const std::string&)> log_sink;
    static void log(const std::string& msg);

    // MultiCore mirrors C# Vm.MultiCore (true by default). When false, the GIL serialises
    // interpreted code; when true, classes and objects use their own synchronisation.
    static bool multi_core;
    static thread_local int monitor_depth;

    const std::shared_ptr<ClassTable>& classes() const noexcept { return classes_; }
    ClassTable& class_table() const noexcept { return *classes_; }

    bool stopped() const noexcept { return stop_flag_.load(std::memory_order_acquire); }
    void set_stopped(bool v) noexcept { stop_flag_.store(v, std::memory_order_release); }
    static void stop_current();

    // ---------- entry points ----------
    Value invoke_static(const std::string& owner, const std::string& name, const std::string& desc,
                        const std::vector<Value>& args);
    std::shared_ptr<JObject> new_instance(const std::string& cls, const std::string& desc,
                                          const std::vector<Value>& args);

    // ---------- class init / objects ----------
    void ensure_init(JClass* c);
    void ensure_init(const std::string& name);
    std::shared_ptr<JObject> new_object(const std::shared_ptr<JClass>& c);

    static void replace_ref(std::vector<Value>& stack, std::size_t sp, std::vector<Value>& locals,
                            const Value& old_ref, const Value& new_ref);

    // ---------- method lookup ----------
    JMethod* find_method(JClass* c, const std::string& name, const std::string& desc);
    static JMethod* find_declared(JClass* c, const std::string& name, const std::string& desc);
    std::vector<Value> make_locals(JMethod* m, const Value& recv, const std::vector<Value>& args) const;

    // ---------- fields ----------
    static std::string field_key(const std::string& name, const std::string& desc) {
        return name + ":" + desc;
    }
    static std::string scoped_field_key(const std::string& owner, const std::string& name,
                                        const std::string& desc) {
        return owner + "." + name + ":" + desc;
    }
    std::string resolve_field_owner(const std::string& owner, const std::string& name,
                                    const std::string& desc) const;
    int resolve_field_slot(const std::string& decl_owner, const std::string& scoped_key);

    struct StaticFieldRef {
        JClass* decl = nullptr;
        std::string key;
        bool is_typed = false;
        int slot_index = -1;
        bool fully_init = false;
    };
    bool resolve_static_field(const std::string& owner, const std::string& name,
                              const std::string& desc, StaticFieldRef& out);

    Value get_static(const std::string& owner, const std::string& name,
                     const std::optional<std::string>& desc = std::nullopt);
    void put_static(const std::string& owner, const std::string& name, const Value& v);
    void put_static(const std::string& owner, const std::string& name, const std::string& desc,
                    const Value& v);

    static Value get_field(Vm* vm, const Value& obj, const std::string& owner,
                           const std::string& name, const std::string& desc);
    static void put_field(Vm* vm, const Value& obj, const std::string& owner,
                          const std::string& name, const std::string& desc, const Value& v);

    Value invoke_method_fast(JMethod* m, const Value& recv, const std::vector<Value>& args);
    Value invoke_static_internal(const std::string& owner, const std::string& name,
                                 const std::string& desc, const std::vector<Value>& args);
    Value invoke_virtual_internal(int op, const Value& recv, const std::string& owner,
                                  const std::string& name, const std::string& desc,
                                  const std::vector<Value>& args);
    bool try_invoke_virtual_internal(int timeout_ms, int op, const Value& recv,
                                     const std::string& owner, const std::string& name,
                                     const std::string& desc, const std::vector<Value>& args,
                                     Value& result);

    // ---------- type tests ----------
    bool is_instance(const Value& obj, const std::string& cn);
    bool is_subclass_name(JClass* c, const std::string& cn);
    int find_handler(JMethod* m, int at, const Value& ex);

    // ---------- interpreter lock ----------
    static void enter_gil();
    static void exit_gil();
    static bool try_enter_gil(int timeout_ms);
    static void yield_if_waiting();
    static void yield_thread();
    static void release_gil_while_blocked();
    static void reacquire_gil_after_blocking();
    static thread_local bool suppress_yield;

    // Converts boxed java.lang.Number/Boolean JObjects to a primitive when a host bridge needs one.
    std::int32_t unbox_int(const Value& v);
    std::int64_t unbox_long(const Value& v);
    float unbox_float(const Value& v);
    double unbox_double(const Value& v);
    void normalize_args(const std::string& desc, std::vector<Value>& args);

private:
    Value invoke_static_core(const std::string& owner, const std::string& name,
                             const std::string& desc, const std::vector<Value>& args);
    Value invoke_virtual_core(int op, const Value& recv, const std::string& owner,
                              const std::string& name, const std::string& desc,
                              const std::vector<Value>& args);
    JClass* static_owner(JClass* c, const std::string& name,
                         const std::optional<std::string>& desc) const;

    std::shared_ptr<ClassTable> classes_;
    std::atomic<bool> stop_flag_{false};
};

}  // namespace microemu::interp
