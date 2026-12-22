// Port of uwp-template/Interp/Monitors.cs (without the GIL, which the C++ core does not have).
#include "interp/monitors.hpp"

#include <chrono>
#include <condition_variable>
#include <cstddef>
#include <memory>
#include <mutex>
#include <stdexcept>
#include <thread>
#include <unordered_map>

#include "interp/java_throw.hpp"

namespace microemu::interp {
namespace {

// One record per object that is currently entered or waited on.
struct Mon {
    std::mutex mu;                   // guards the fields below
    std::condition_variable enter_cv;  // threads waiting to acquire ownership
    std::condition_variable wait_cv;   // threads in Object.wait
    bool has_owner = false;
    std::thread::id owner{};
    int depth = 0;
    int refs = 0;  // guarded by table_mu; > 0 while any thread enters, exits, waits on or notifies it
};

std::mutex table_mu;
std::unordered_map<const Object*, std::shared_ptr<Mon>> table;

// Looks up (or creates) the record for key and takes a reference on it.
std::shared_ptr<Mon> acquire(const Object* key) {
    std::lock_guard<std::mutex> lk(table_mu);
    auto& slot = table[key];
    if (!slot) slot = std::make_shared<Mon>();
    ++slot->refs;
    return slot;
}

// Drops a reference and erases the record once nothing uses it.
void release(const Object* key, const std::shared_ptr<Mon>& m) {
    std::lock_guard<std::mutex> lk(table_mu);
    if (--m->refs == 0) table.erase(key);
}

// Releases the record reference on every exit path, including exceptions.
struct Hold {
    const Object* key;
    std::shared_ptr<Mon> mon;
    ~Hold() { release(key, mon); }
};

long long as_millis(const Value& v) {
    if (v.is_long()) return v.as_long();
    if (v.is_int()) return v.as_int();
    return 0;
}

}  // namespace

void Monitors::enter(const Ref& obj) {
    if (!obj) throw JavaThrow("java/lang/NullPointerException", std::string("monitorenter"));
    const Object* key = obj.get();
    // The reference taken here is kept for as long as this entry level is owned; exit() drops it.
    std::shared_ptr<Mon> mon = acquire(key);
    Mon& m = *mon;
    const auto self = std::this_thread::get_id();

    std::unique_lock<std::mutex> lk(m.mu);
    m.enter_cv.wait(lk, [&] { return !m.has_owner || m.owner == self; });
    m.has_owner = true;
    m.owner = self;
    ++m.depth;
}

void Monitors::exit(const Ref& obj) {
    if (!obj) throw JavaThrow("java/lang/NullPointerException", std::string("monitorexit"));
    const Object* key = obj.get();
    Hold hold{key, acquire(key)};
    Mon& m = *hold.mon;
    const auto self = std::this_thread::get_id();

    bool released = false;
    {
        std::unique_lock<std::mutex> lk(m.mu);
        if (!m.has_owner || m.owner != self || m.depth <= 0) {
            throw JavaThrow("java/lang/IllegalMonitorStateException", std::string("current thread is not owner"));
        }
        --m.depth;
        if (m.depth == 0) {
            m.has_owner = false;
            released = true;
        }
    }
    if (released) m.enter_cv.notify_all();
    // Drop the reference that enter() took for this entry level.
    release(key, hold.mon);
}

bool Monitors::is_monitor_call(const std::string& name, const std::string& desc) {
    const std::string sig = name + desc;
    return sig == "wait()V" || sig == "wait(J)V" || sig == "wait(JI)V" || sig == "notify()V" ||
           sig == "notifyAll()V";
}

Value Monitors::call(const Ref& recv, const std::string& name, const std::vector<Value>& args) {
    if (!recv) throw JavaThrow("java/lang/NullPointerException", name);
    const Object* key = recv.get();
    Hold hold{key, acquire(key)};
    Mon& m = *hold.mon;
    const auto self = std::this_thread::get_id();

    std::unique_lock<std::mutex> lk(m.mu);
    if (!m.has_owner || m.owner != self || m.depth <= 0) {
        throw JavaThrow("java/lang/IllegalMonitorStateException",
                        "object not locked by thread before " + name + "()");
    }
    if (name == "notify") {
        m.wait_cv.notify_one();
        return Value();
    }
    if (name == "notifyAll") {
        m.wait_cv.notify_all();
        return Value();
    }

    // wait(timeoutMillis[, nanos])
    const long long ms = args.size() > 0 ? as_millis(args[0]) : 0;
    const long long ns = args.size() > 1 ? as_millis(args[1]) : 0;
    if (ms < 0 || ns < 0 || ns > 999999) {
        throw JavaThrow("java/lang/IllegalArgumentException", std::string("timeout value is out of range"));
    }

    // Give up ownership completely (all recursion levels) while waiting.
    const int saved_depth = m.depth;
    m.depth = 0;
    m.has_owner = false;
    m.enter_cv.notify_all();

    if (ms == 0 && ns == 0) {
        m.wait_cv.wait(lk);
    } else {
        const long long total_ms = ms + (ns > 0 ? 1 : 0);
        m.wait_cv.wait_for(lk, std::chrono::milliseconds(total_ms));
    }

    // Reacquire the monitor at the depth it had before waiting.
    m.enter_cv.wait(lk, [&] { return !m.has_owner; });
    m.has_owner = true;
    m.owner = self;
    m.depth = saved_depth;
    return Value();
}

std::size_t Monitors::live_count() {
    std::lock_guard<std::mutex> lk(table_mu);
    return table.size();
}

}  // namespace microemu::interp
