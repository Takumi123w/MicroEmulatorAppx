// The VM driving the ported library layer through LibraryHost (the adapter from HostBridge to HostLibrary).
#include <cstdio>
#include <string>
#include <vector>

#include "interp/class_table.hpp"
#include "interp/host_bridge.hpp"
#include "interp/java_throw.hpp"
#include "interp/vm.hpp"

using namespace microemu::interp;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

template <typename F>
static std::string java_throw_of(F fn) {
    try {
        fn();
    } catch (const JavaThrow& t) {
        return t.class_name();
    }
    return "";
}

int main() {
    ClassTable classes;
    LibraryHost host;
    Vm vm(classes, host);

    // Static library calls.
    {
        Value r = vm.invoke_static("java/lang/Math", "max", "(II)I",
                                   {Value(static_cast<std::int32_t>(3)), Value(static_cast<std::int32_t>(7))});
        CHECK(r.is_int() && r.as_int() == 7);
    }
    {
        Value r = vm.invoke_static("java/lang/Integer", "parseInt", "(Ljava/lang/String;)I",
                                   {make_jstring(u"42")});
        CHECK(r.is_int() && r.as_int() == 42);
    }
    CHECK(java_throw_of([&] {
              vm.invoke_static("java/lang/Integer", "parseInt", "(Ljava/lang/String;)I", {make_jstring(u"x")});
          }) == "java/lang/NumberFormatException");

    // A library object: StringBuilder built with new + <init>, then used through virtual calls.
    {
        Value recv = host.new_library(vm, "java/lang/StringBuilder", "()V", {});
        CHECK(recv.is_ref() && recv.as_ref() != nullptr);
        vm.invoke_virtual_internal(182, recv, "java/lang/StringBuilder", "append",
                                   "(Ljava/lang/String;)Ljava/lang/StringBuilder;", {make_jstring(u"abc")});
        Value text = vm.invoke_virtual_internal(182, recv, "java/lang/StringBuilder", "toString",
                                                "()Ljava/lang/String;", {});
        CHECK(jstring_value(text) == u"abc");
    }

    if (failures == 0) {
        std::printf("library_vm_test: all checks passed\n");
        return 0;
    }
    std::printf("library_vm_test: %d failure(s)\n", failures);
    return 1;
}
