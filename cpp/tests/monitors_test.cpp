// Behavioural checks for the monitor port (Interp/Monitors.cs).
#include <cstdint>
#include <cstdio>
#include <memory>
#include <mutex>
#include <stdexcept>
#include <string>
#include <thread>
#include <vector>

#include "interp/java_throw.hpp"
#include "interp/monitors.hpp"

using namespace microemu::interp;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

// Returns the Java class name thrown by fn, or "" if nothing was thrown.
template <typename F>
static std::string java_throw_of(F fn) {
    try {
        fn();
    } catch (const JavaThrow& t) {
        return t.class_name();
    }
    return "";
}

struct Lock : Object {};

int main() {
    // Mutual exclusion: a plain (non-atomic) counter must reach the exact total.
    {
        auto lock = std::make_shared<Lock>();
        int counter = 0;
        std::vector<std::thread> threads;
        for (int t = 0; t < 4; ++t) {
            threads.emplace_back([&] {
                for (int i = 0; i < 20000; ++i) {
                    Monitors::enter(lock);
                    ++counter;
                    Monitors::exit(lock);
                }
            });
        }
        for (auto& th : threads) th.join();
        CHECK(counter == 80000);
    }

    // Recursive entry by the same thread does not deadlock; over-exit is an error.
    {
        auto lock = std::make_shared<Lock>();
        Monitors::enter(lock);
        Monitors::enter(lock);
        Monitors::exit(lock);
        Monitors::exit(lock);
        CHECK(java_throw_of([&] { Monitors::exit(lock); }) == "java/lang/IllegalMonitorStateException");
    }

    // Exit by a thread that does not own the monitor is an error.
    {
        auto lock = std::make_shared<Lock>();
        Monitors::enter(lock);
        std::string thrown;
        std::thread other([&] { thrown = java_throw_of([&] { Monitors::exit(lock); }); });
        other.join();
        CHECK(thrown == "java/lang/IllegalMonitorStateException");
        Monitors::exit(lock);
    }

    // Null references: monitorenter/monitorexit throw NullPointerException.
    CHECK(java_throw_of([] { Monitors::enter(nullptr); }) == "java/lang/NullPointerException");
    CHECK(java_throw_of([] { Monitors::exit(nullptr); }) == "java/lang/NullPointerException");

    // wait/notify/notifyAll without owning the monitor throw IllegalMonitorStateException.
    {
        auto lock = std::make_shared<Lock>();
        CHECK(java_throw_of([&] { Monitors::call(lock, "wait", {}); }) == "java/lang/IllegalMonitorStateException");
        CHECK(java_throw_of([&] { Monitors::call(lock, "notify", {}); }) == "java/lang/IllegalMonitorStateException");
    }

    // Timeout validation.
    {
        auto lock = std::make_shared<Lock>();
        Monitors::enter(lock);
        std::vector<Value> bad{Value(static_cast<std::int64_t>(-1))};
        CHECK(java_throw_of([&] { Monitors::call(lock, "wait", bad); }) == "java/lang/IllegalArgumentException");
        Monitors::exit(lock);
    }

    // A timed wait returns, and recursion depth is restored afterwards.
    {
        auto lock = std::make_shared<Lock>();
        Monitors::enter(lock);
        Monitors::enter(lock);
        std::vector<Value> timeout{Value(static_cast<std::int64_t>(5)), Value(static_cast<std::int32_t>(0))};
        Monitors::call(lock, "wait", timeout);
        Monitors::exit(lock);
        Monitors::exit(lock);
        CHECK(java_throw_of([&] { Monitors::exit(lock); }) == "java/lang/IllegalMonitorStateException");
    }

    // Producer/consumer through wait and notify.
    {
        auto lock = std::make_shared<Lock>();
        bool ready = false;
        int seen = 0;
        std::thread consumer([&] {
            Monitors::enter(lock);
            while (!ready) Monitors::call(lock, "wait", {});
            seen = 42;
            Monitors::exit(lock);
        });
        Monitors::enter(lock);
        ready = true;
        Monitors::call(lock, "notify", {});
        Monitors::exit(lock);
        consumer.join();
        CHECK(seen == 42);
    }

    // notifyAll wakes every waiter.
    {
        auto lock = std::make_shared<Lock>();
        bool go = false;
        int woke = 0;
        std::vector<std::thread> waiters;
        for (int t = 0; t < 3; ++t) {
            waiters.emplace_back([&] {
                Monitors::enter(lock);
                while (!go) Monitors::call(lock, "wait", {});
                ++woke;
                Monitors::exit(lock);
            });
        }
        Monitors::enter(lock);
        go = true;
        Monitors::call(lock, "notifyAll", {});
        Monitors::exit(lock);
        for (auto& th : waiters) th.join();
        CHECK(woke == 3);
    }

    // Records are erased once nothing uses them.
    CHECK(Monitors::live_count() == 0);

    if (failures == 0) {
        std::printf("monitors_test: all checks passed\n");
        return 0;
    }
    std::printf("monitors_test: %d failure(s)\n", failures);
    return 1;
}
