// Port of uwp-template/Interp/Monitors.cs: per-object Java monitors for monitorenter/monitorexit
// and Object.wait/notify/notifyAll. Releases the VM interpreter lock while blocked so threads
// cannot deadlock on it.
#pragma once

#include <condition_variable>
#include <cstdint>
#include <memory>
#include <mutex>
#include <string>
#include <thread>
#include <unordered_map>
#include <vector>

#include "interp/runtime_objects.hpp"

namespace microemu::interp {

class Monitors {
public:
    static void enter(const Value& obj);
    static void exit(const Value& obj);

    static bool is_monitor_call(const std::string& name, const std::string& desc);
    static Value call(const Value& recv, const std::string& name, const std::vector<Value>& args);

    struct Monitor {
        std::mutex mutex;
        std::condition_variable cv;
        std::thread::id owner{};
        int depth = 0;
    };

private:

    static std::shared_ptr<Monitor> get_monitor(const Value& obj);
};

}  // namespace microemu::interp
