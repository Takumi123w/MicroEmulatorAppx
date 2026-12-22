// Object monitors for interpreted code (monitorenter/monitorexit and Object.wait/notify/notifyAll).
// Port of uwp-template/Interp/Monitors.cs.
//
// Differences from the C# version: there is no interpreter GIL in the C++ core, so a blocked
// thread simply waits on the monitor's own condition variable. Monitor records are reference
// counted and erased once no thread holds or waits on them, so locked objects do not leak.
#pragma once

#include <cstddef>
#include <string>
#include <vector>

#include "interp/value.hpp"

namespace microemu::interp {

class Monitors {
public:
    // monitorenter. Throws NullPointerException for a null reference.
    static void enter(const Ref& obj);
    // monitorexit. Throws IllegalMonitorStateException if the calling thread is not the owner.
    static void exit(const Ref& obj);

    // True for the Object methods that must go through Monitors::call (wait/notify family).
    static bool is_monitor_call(const std::string& name, const std::string& desc);
    // Runs wait/notify/notifyAll on recv. args carries the wait timeout (long ms, int ns) when present.
    static Value call(const Ref& recv, const std::string& name, const std::vector<Value>& args);

    // Number of monitor records currently alive (diagnostics and tests).
    static std::size_t live_count();
};

}  // namespace microemu::interp
