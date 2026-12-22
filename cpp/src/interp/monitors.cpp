#include "interp/monitors.hpp"

#include <limits>

#include "interp/java_throw.hpp"
#include "interp/vm.hpp"

namespace microemu::interp {

namespace {
std::mutex& table_mutex() {
    static std::mutex m;
    return m;
}
std::unordered_map<const Object*, std::weak_ptr<Monitors::Monitor>>& table() {
    static std::unordered_map<const Object*, std::weak_ptr<Monitors::Monitor>> t;
    return t;
}
}  // namespace

std::shared_ptr<Monitors::Monitor> Monitors::get_monitor(const Value& obj) {
    if (obj.is_null()) {
        throw JavaThrow("java/lang/NullPointerException", "monitorenter/exit");
    }
    const Object* key = obj.as_ref().get();
    std::lock_guard<std::mutex> lock(table_mutex());
    auto& weak = table()[key];
    auto mon = weak.lock();
    if (!mon) {
        mon = std::make_shared<Monitor>();
        weak = mon;
    }
    return mon;
}

void Monitors::enter(const Value& obj) {
    auto m = get_monitor(obj);
    const auto self = std::this_thread::get_id();
    std::unique_lock<std::mutex> lock(m->mutex);
    if (m->owner == self) {
        ++m->depth;
        return;
    }
    if (m->depth != 0) {
        Vm::release_gil_while_blocked();
        try {
            m->cv.wait(lock, [&] { return m->depth == 0; });
        } catch (...) {
            Vm::reacquire_gil_after_blocking();
            throw;
        }
        Vm::reacquire_gil_after_blocking();
    }
    m->owner = self;
    m->depth = 1;
}

void Monitors::exit(const Value& obj) {
    auto m = get_monitor(obj);
    const auto self = std::this_thread::get_id();
    std::lock_guard<std::mutex> lock(m->mutex);
    if (m->owner != self || m->depth <= 0) {
        throw JavaThrow("java/lang/IllegalMonitorStateException", "current thread is not owner");
    }
    if (--m->depth == 0) {
        m->owner = std::thread::id{};
        m->cv.notify_all();
    }
}

bool Monitors::is_monitor_call(const std::string& name, const std::string& desc) {
    const std::string sig = name + desc;
    return sig == "wait()V" || sig == "wait(J)V" || sig == "wait(JI)V" ||
           sig == "notify()V" || sig == "notifyAll()V";
}

Value Monitors::call(const Value& recv, const std::string& name, const std::vector<Value>& args) {
    auto m = get_monitor(recv);
    const auto self = std::this_thread::get_id();
    std::unique_lock<std::mutex> lock(m->mutex);
    if (m->owner != self || m->depth <= 0) {
        throw JavaThrow("java/lang/IllegalMonitorStateException",
                        "object not locked by thread before " + name + "()");
    }
    if (name == "notify") {
        m->cv.notify_one();
        return Value::null();
    }
    if (name == "notifyAll") {
        m->cv.notify_all();
        return Value::null();
    }
    std::int64_t ms = args.size() > 0 ? as_long(args[0]) : 0;
    std::int32_t ns = args.size() > 1 ? as_int(args[1]) : 0;
    if (ms < 0 || ns < 0 || ns > 999999) {
        throw JavaThrow("java/lang/IllegalArgumentException", "timeout value is out of range");
    }
    int saved_depth = m->depth;
    m->depth = 0;
    m->owner = std::thread::id{};
    m->cv.notify_all();
    Vm::release_gil_while_blocked();
    try {
        if (ms == 0 && ns == 0) {
            m->cv.wait(lock);
        } else {
            std::int64_t total_ms = ms + (ns > 0 ? 1 : 0);
            if (total_ms > std::numeric_limits<std::int64_t>::max() / 1000000) {
                m->cv.wait(lock);
            } else {
                m->cv.wait_for(lock, std::chrono::milliseconds(total_ms));
            }
        }
    } catch (...) {
        m->owner = self;
        m->depth = saved_depth;
        Vm::reacquire_gil_after_blocking();
        throw;
    }
    // Wait for another thread to release the monitor before re-establishing ownership.
    m->cv.wait(lock, [&] { return m->depth == 0; });
    m->owner = self;
    m->depth = saved_depth;
    Vm::reacquire_gil_after_blocking();
    return Value::null();
}

}  // namespace microemu::interp
