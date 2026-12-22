#include <atomic>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <fstream>
#include <iostream>
#include <memory>
#include <string>
#include <thread>
#include <vector>

#include "interp/class_table.hpp"
#include "interp/host_bridge.hpp"
#include "interp/java_throw.hpp"
#include "interp/javax.hpp"
#include "interp/vm.hpp"
#include "jar/jar_reader.hpp"
#include "lcdui/display.hpp"

using namespace microemu::interp;

static std::vector<std::uint8_t> read_file(const std::string& path) {
    std::ifstream f(path, std::ios::binary | std::ios::ate);
    if (!f) throw std::runtime_error("cannot open: " + path);
    const auto sz = f.tellg();
    std::vector<std::uint8_t> buf(static_cast<std::size_t>(sz));
    f.seekg(0);
    if (sz > 0) f.read(reinterpret_cast<char*>(buf.data()), sz);
    return buf;
}

static std::string to_internal(std::string s) {
    for (char& c : s) {
        if (c == '.') c = '/';
    }
    return s;
}

int main(int argc, char** argv) {
    if (argc < 2) {
        std::fprintf(stderr, "Usage: %s <jar-path> [--rt <rt.jar>] [--timeout <sec>]\n", argv[0]);
        return 2;
    }

    std::string jar_path = argv[1];
    std::string rt_path = "uwp-template/Runtime/rt.jar";
    int timeout_sec = 5;

    for (int i = 2; i < argc; ++i) {
        std::string a = argv[i];
        if (a == "--rt" && i + 1 < argc) {
            rt_path = argv[++i];
        } else if (a == "--timeout" && i + 1 < argc) {
            timeout_sec = std::atoi(argv[++i]);
        }
    }

    try {
        auto jar_bytes = read_file(jar_path);
        std::vector<std::uint8_t> rt_bytes;
        const std::vector<std::uint8_t>* rt_ptr = nullptr;
        {
            std::ifstream check(rt_path, std::ios::binary);
            if (check) {
                rt_bytes = read_file(rt_path);
                rt_ptr = &rt_bytes;
            }
        }

        auto info = microemu::jar::read_jar(jar_bytes);
        std::printf("[JAR] %s | name=%s | entries=%zu | midlets=%zu\n",
                    jar_path.c_str(),
                    info.name.value_or("(none)").c_str(),
                    info.entries.size(),
                    info.midlets.size());

        std::string main_cls;
        if (!info.midlets.empty() && !info.midlets[0].class_name.empty()) {
            main_cls = to_internal(info.midlets[0].class_name);
        } else if (info.midlet_main_class.has_value()) {
            main_cls = to_internal(*info.midlet_main_class);
        }
        if (main_cls.empty()) {
            std::printf("[ERR] No MIDlet-1 or Main-Class found in manifest\n");
            return 1;
        }
        std::printf("[MIDLET] %s\n", main_cls.c_str());

        auto classes = JarClassLoader::load(rt_ptr, jar_bytes.data(), jar_bytes.size());
        Javax::set_resource_loader(JarClassLoader::resource_loader(jar_bytes));
        Javax::set_app_properties(info.attributes);

        LibraryHost host;
        Vm vm(*classes, host);
        Vm::log_sink = [](const std::string& msg) {
            std::printf("[LOG] %s\n", msg.c_str());
        };

        std::atomic<bool> done{false};
        std::thread watchdog([&]() {
            for (int i = 0; i < timeout_sec * 20; ++i) {
                if (done.load()) return;
                std::this_thread::sleep_for(std::chrono::milliseconds(50));
            }
            if (!done.load()) {
                std::printf("[TIMEOUT] Stopping VM after %ds\n", timeout_sec);
                vm.stop();
            }
        });

        try {
            std::printf("[STAGE] new %s.<init>()\n", main_cls.c_str());
            auto midlet = vm.new_instance(main_cls, "()V", {});
            std::printf("[STAGE] startApp()\n");
            vm.invoke_virtual_internal(182, Value(midlet), main_cls, "startApp", "()V", {});
            std::printf("[OK] startApp() returned cleanly\n");
        } catch (const VmStoppedException&) {
            std::printf("[STOP] VM stopped (timeout or notifyDestroyed)\n");
        } catch (const JavaThrow& t) {
            std::printf("[THROW] %s: %s\n", t.class_name().c_str(), t.what());
            done.store(true);
            watchdog.join();
            return 1;
        } catch (const std::exception& e) {
            std::printf("[ERR] std::exception: %s\n", e.what());
            done.store(true);
            watchdog.join();
            return 1;
        }

        done.store(true);
        watchdog.join();
        return 0;
    } catch (const std::exception& e) {
        std::printf("[LOAD-ERR] %s\n", e.what());
        return 1;
    }
}
