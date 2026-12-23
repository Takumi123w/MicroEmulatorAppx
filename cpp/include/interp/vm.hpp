// Port of uwp-template/Interp/Vm.cs: class table, class init, objects, fields, method lookup and
// invocation entry points. Bytecode execution is in exec.hpp.
//
// Not ported yet (deferred, see the port notes): the interpreter lock and dual-core threading,
// per-object Java monitors, and the level-load diagnostics. The VM currently assumes a single thread.
#pragma once

#include <cstdint>
#include <functional>
#include <memory>
#include <stdexcept>
#include <string>
#include <unordered_map>
#include <vector>

#include "interp/class_model.hpp"
#include "interp/java_throw.hpp"
#include "interp/object_model.hpp"
#include "interp/value.hpp"

namespace microemu::interp {

// Thrown to stop the VM. Not catchable by Java exception handlers.
class VmStoppedException : public std::runtime_error {
public:
    VmStoppedException() : std::runtime_error("VM stopped") {}
};

class ClassTable {
public:
    void add(std::shared_ptr<JClass> c);
    std::shared_ptr<JClass> get(const std::string& name) const;
    // Resolves the superclass of every class added so far. Call after adding a batch of classes.
    void link();

private:
    std::unordered_map<std::string, std::shared_ptr<JClass>> classes_;
};

// The library side: javax.microedition, java.lang and friends that are not interpreted from class
// files. Implemented by the host layer (HostBridge/Libraries in C#, not yet ported).
class HostBridge {
public:
    virtual ~HostBridge() = default;

    // `new X` of a library class followed by its <init>. Returns the constructed host object.
    // Built object of a library class. Boxed Integer/Long/Float/Double come back as primitive values.
    virtual Value new_library(Vm& vm, const std::string& cls, const std::string& desc, const std::vector<Value>& args) = 0;
    virtual Value invoke_static(Vm& vm, const std::string& owner, const std::string& name, const std::string& desc,
                                const std::vector<Value>& args) = 0;
    virtual Value invoke_virtual(Vm& vm, const Value& recv, const std::string& owner, const std::string& name,
                                 const std::string& desc, const std::vector<Value>& args) = 0;
    // Method on an interpreted object that is not defined by an interpreted class (library superclass methods).
    virtual Value invoke_virtual_on_object(Vm& vm, JObject& recv, const std::string& owner, const std::string& name,
                                           const std::string& desc, const std::vector<Value>& args) = 0;
    // <init> of a library superclass of an interpreted object.
    virtual void init_library_super(Vm& vm, JObject& recv, const std::string& owner, const std::string& desc,
                                    const std::vector<Value>& args) = 0;
    virtual Value get_static_field(Vm& vm, const std::string& owner, const std::string& name) = 0;
    virtual bool is_host_instance(const Value& o, const std::string& cn) = 0;
    // Internal name of the runtime class of a host or interpreted value.
    virtual std::string runtime_class_name(const Value& o) = 0;
    // Whether a library class named `lib` is a subtype of `cn`.
    virtual bool library_is_a(const std::string& lib, const std::string& cn) = 0;
};

class Vm {
public:
    Vm(ClassTable& classes, HostBridge& host);
    ~Vm();
    Vm(const Vm&) = delete;
    Vm& operator=(const Vm&) = delete;

    ClassTable& classes() noexcept { return classes_; }
    ClassTable& class_table() noexcept { return classes_; }
    HostBridge& host() noexcept { return host_; }

    // Library-facing process state, as in the C# static Vm. `current` is the innermost live Vm.
    static Vm* current;
    // Diagnostics sink for library output (System.out, thread messages). Empty means discard.
    static std::function<void(const std::string&)> log_sink;
    static void log(const std::string& msg);
    // The core has no interpreter lock, so these are no-ops. They are kept so the library
    // layer can call them unchanged.
    static void release_gil_while_blocked() {}
    static void reacquire_gil_after_blocking() {}
    static void yield_thread() {}
    // Set while the library runs code whose yields must be suppressed (see javax.cpp).
    static bool suppress_yield;
    // "name:desc" key for a field that is not scoped to a class.
    static std::string field_key(const std::string& name, const std::string& desc);

    bool stopped() const noexcept { return stopped_; }
    void stop() noexcept { stopped_ = true; }

    // Entry points (C# InvokeStatic / NewInstance / InvokeVirtualInternal).
    Value invoke_static(const std::string& owner, const std::string& name, const std::string& desc,
                        const std::vector<Value>& args);
    Value invoke_static_internal(const std::string& owner, const std::string& name, const std::string& desc,
                                 const std::vector<Value>& args);
    std::shared_ptr<JObject> new_instance(const std::string& class_name, const std::string& desc,
                                          const std::vector<Value>& args);
    Value invoke_virtual_internal(int op, const Value& recv, const std::string& owner, const std::string& name,
                                  const std::string& desc, const std::vector<Value>& args);

    // Class initialisation (JVM spec 5.5), single-threaded.
    void ensure_init(const std::shared_ptr<JClass>& c);

    // Method lookup: superclasses first, then interface default methods. Null if not found.
    // Results are cached on the class.
    JMethod* find_method(JClass& c, const std::string& name, const std::string& desc);
    static JMethod* find_declared(JClass& c, const std::string& name, const std::string& desc);

    // Field access on objects (C# Vm.GetField / PutField / ResolveFieldOwner / ResolveFieldSlot).
    // An empty owner or desc means "unspecified" (the C# passes null).
    std::string resolve_field_owner(const std::string& owner, const std::string& name, const std::string& desc);
    int resolve_field_slot(const std::string& decl_owner, const std::string& scoped_key);
    Value get_field(const Value& recv, const std::string& owner, const std::string& name, const std::string& desc);
    void put_field(const Value& recv, const std::string& owner, const std::string& name, const std::string& desc,
                   const Value& v);

    // Static field access (C# GetStatic / PutStatic / ResolveStaticField).
    Value get_static(const std::string& owner, const std::string& name, const std::string& desc);
    void put_static(const std::string& owner, const std::string& name, const std::string& desc, const Value& v);

    // Type tests (C# IsInstance / IsSubclassName).
    bool is_instance(const Value& o, const std::string& cn);
    bool is_subclass_name(JClass& c, const std::string& cn);

    // Handler pc for an exception thrown at byte pc `at`, or -1.
    int find_handler(const JMethod& m, int at, const Ref& ex);

    // Replaces every reference to `old_ref` in the stack prefix and locals (uninitialised `new` placeholders).
    static void replace_ref(std::vector<Value>& stack, std::size_t sp, std::vector<Value>& locals, const Ref& old_ref,
                            const Value& new_value);

private:
    ClassTable& classes_;
    HostBridge& host_;
    Vm* previous_current_ = nullptr;
    bool stopped_ = false;
};

// Locals for a call: receiver (if any) then arguments, with long and double taking two slots.
// `recv` is null for static methods.
std::vector<Value> make_locals(const JMethod& m, const Value* recv, const std::vector<Value>& args);

}  // namespace microemu::interp
