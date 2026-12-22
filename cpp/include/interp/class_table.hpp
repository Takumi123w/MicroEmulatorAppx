// Port of uwp-template/Interp/JarClassLoader.cs: ClassTable and jar class/resource loading.
#pragma once

#include <cstdint>
#include <functional>
#include <map>
#include <memory>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "interp/class_model.hpp"
#include "jar/jar_reader.hpp"

namespace microemu::interp {

class ClassTable {
public:
    // Returns nullptr when the class is absent.
    JClass* get(const std::string& internal_name) const;
    void add(const std::shared_ptr<JClass>& c);
    const std::map<std::string, std::shared_ptr<JClass>>& all() const noexcept { return classes_; }
    void resolve_supers();

private:
    std::map<std::string, std::shared_ptr<JClass>> classes_;
};

class JarClassLoader {
public:
    // Registers rt.jar (the Java CLDC runtime) followed by the MIDlet jar.
    // Classes from later jars replace earlier ones with the same name.
    static void add_jar(ClassTable& table, const std::uint8_t* data, std::size_t size);
    static void add_jar(ClassTable& table, const std::vector<std::uint8_t>& bytes) {
        add_jar(table, bytes.data(), bytes.size());
    }
    static std::shared_ptr<ClassTable> load(const std::vector<std::uint8_t>* runtime_jar,
                                            const std::uint8_t* jar_data, std::size_t size);

    // Resolves exact, case-insensitive and "loose" (ignoring case, spaces, '_' and '-') names.
    // Returns a callable suitable for Image.createImage and Class.getResourceAsStream.
    static std::function<std::optional<std::vector<std::uint8_t>>(std::string_view)> resource_loader(
        const std::vector<std::uint8_t>& jar_bytes);

    // Logs the detected real audio format of every sound-like resource in a jar.
    static void log_audio_resources(const std::vector<std::uint8_t>& jar_bytes,
                                    const std::function<void(const std::string&)>& log);

    static std::string loose_resource_key(std::string_view name);
};

}  // namespace microemu::interp
