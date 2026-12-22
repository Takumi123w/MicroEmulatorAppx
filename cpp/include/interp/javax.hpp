// Port of uwp-template/Interp/Javax.cs: bridges interpreted javax.microedition.* calls to the
// native C++ lcdui, media, rms and io implementations.
#pragma once

#include <cstdint>
#include <functional>
#include <map>
#include <optional>
#include <string>
#include <vector>

#include "interp/runtime_objects.hpp"

namespace microemu::lcdui {
class Display;
}

namespace microemu::interp {

class Vm;

class Javax {
public:
    static bool is_host_class(const std::string& cls);
    static bool is_host(const Value& v);
    static microemu::lcdui::Display& display();

    // Installs the resource loader for the active jar (wired to Image::set_resource_loader too).
    using ResourceLoader = std::function<std::optional<std::vector<std::uint8_t>>(std::string_view)>;
    static void set_resource_loader(ResourceLoader loader);
    static const ResourceLoader& resource_loader();

    // Manifest / JAD application properties for MIDlet.getAppProperty(String).
    static void set_app_properties(std::map<std::string, std::string> props);
    static const std::map<std::string, std::string>& app_properties();

    static std::optional<Value> get_static(const std::string& owner, const std::string& name);
    static std::optional<Value> invoke_static(Vm& vm, const std::string& owner, const std::string& name,
                                              const std::string& desc, const std::vector<Value>& args);
    static Value new_lcdui(Vm& vm, const std::string& cls, const std::string& desc,
                           const std::vector<Value>& args);
    // Native peer for an interpreted Canvas / GameCanvas subclass.
    static Value new_interp_canvas(Vm& vm, const std::shared_ptr<JObject>& self,
                                   const std::string& owner);
    // Native peer for an interpreted MIDlet subclass.
    static Value new_midlet_host();
    static std::optional<Value> invoke_on_host(Vm& vm, const Value& recv, const std::string& owner,
                                               const std::string& name, const std::string& desc,
                                               const std::vector<Value>& args);
};

}  // namespace microemu::interp
