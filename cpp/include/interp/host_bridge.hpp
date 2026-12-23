// Port of uwp-template/Interp/HostBridge.cs: dispatch to host-implemented java.lang, java.util,
// javax.microedition and library exception classes.
#pragma once

#include <optional>
#include <string>
#include <vector>

#include "interp/runtime_objects.hpp"
#include "interp/vm.hpp"

namespace microemu::interp {

class Vm;

class HostLibrary {
public:
    static bool is_throwable_name(const std::string& cn);
    static bool library_is_a(const std::string& cn, const std::string& target);
    static std::string runtime_class_name(const Value& v);
    static bool is_host_instance(const Value& v, const std::string& cn);

    // Returns std::nullopt when the field is not a known host static.
    static std::optional<Value> get_static_field(const std::string& owner, const std::string& name);

    static Value invoke_static(Vm& vm, const std::string& owner, const std::string& name,
                               const std::string& desc, const std::vector<Value>& args);
    static Value new_library(Vm& vm, const std::string& cls, const std::string& desc,
                             const std::vector<Value>& args);
    static void init_library_super(Vm& vm, JObject& obj, const std::string& owner,
                                   const std::string& desc, const std::vector<Value>& args);
    static Value invoke_virtual_on_object(Vm& vm, JObject& obj, const std::string& owner,
                                          const std::string& name, const std::string& desc,
                                          const std::vector<Value>& args);
    static Value invoke_virtual(Vm& vm, const Value& recv, const std::string& owner,
                                const std::string& name, const std::string& desc,
                                const std::vector<Value>& args);
};

// The VM's HostBridge, backed by the ported library layer (HostLibrary).
class LibraryHost final : public HostBridge {
public:
    Value new_library(Vm& vm, const std::string& cls, const std::string& desc, const std::vector<Value>& args) override;
    Value invoke_static(Vm& vm, const std::string& owner, const std::string& name, const std::string& desc,
                        const std::vector<Value>& args) override;
    Value invoke_virtual(Vm& vm, const Value& recv, const std::string& owner, const std::string& name,
                         const std::string& desc, const std::vector<Value>& args) override;
    Value invoke_virtual_on_object(Vm& vm, JObject& recv, const std::string& owner, const std::string& name,
                                   const std::string& desc, const std::vector<Value>& args) override;
    void init_library_super(Vm& vm, JObject& recv, const std::string& owner, const std::string& desc,
                            const std::vector<Value>& args) override;
    Value get_static_field(Vm& vm, const std::string& owner, const std::string& name) override;
    bool is_host_instance(const Value& o, const std::string& cn) override;
    std::string runtime_class_name(const Value& o) override;
    bool library_is_a(const std::string& lib, const std::string& cn) override;
};

}  // namespace microemu::interp
