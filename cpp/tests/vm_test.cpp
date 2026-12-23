// Behavioural checks for the bytecode interpreter and VM (port of Exec.cs / Vm.cs), running real
// javac output from tests/interp_programs through a stub host that only knows the exception hierarchy.
#include <cstdint>
#include <cstdio>
#include <functional>
#include <string>
#include <vector>

#include "interp/class_model.hpp"
#include "interp/exec.hpp"
#include "interp/java_throw.hpp"
#include "interp/vm.hpp"
#include "vm_fixtures.hpp"

using namespace microemu::interp;

static int failures = 0;
#define CHECK(cond)                                                              \
    do {                                                                         \
        if (!(cond)) {                                                           \
            std::fprintf(stderr, "FAIL %s:%d: %s\n", __FILE__, __LINE__, #cond); \
            ++failures;                                                          \
        }                                                                        \
    } while (0)

namespace {

// Superclass of a library exception class, or empty for the root.
std::string library_parent(const std::string& name) {
    if (name == "java/lang/ArithmeticException" || name == "java/lang/NullPointerException" ||
        name == "java/lang/ClassCastException" || name == "java/lang/NegativeArraySizeException" ||
        name == "java/lang/IllegalArgumentException" || name == "java/lang/UnsupportedOperationException")
        return "java/lang/RuntimeException";
    if (name == "java/lang/ArrayIndexOutOfBoundsException") return "java/lang/IndexOutOfBoundsException";
    if (name == "java/lang/IndexOutOfBoundsException") return "java/lang/RuntimeException";
    if (name == "java/lang/RuntimeException") return "java/lang/Exception";
    if (name == "java/lang/Exception") return "java/lang/Throwable";
    if (name == "java/lang/Throwable") return "java/lang/Object";
    return std::string();
}

class StubHost final : public HostBridge {
public:
    Value new_library(Vm&, const std::string& cls, const std::string&, const std::vector<Value>&) override {
        throw JavaThrow("java/lang/UnsupportedOperationException", "new " + cls);
    }
    Value invoke_static(Vm&, const std::string& owner, const std::string& name, const std::string&,
                        const std::vector<Value>&) override {
        throw JavaThrow("java/lang/NoSuchMethodError", owner + "." + name);
    }
    Value invoke_virtual(Vm&, const Value&, const std::string&, const std::string& name, const std::string&,
                         const std::vector<Value>&) override {
        throw JavaThrow("java/lang/NoSuchMethodError", name);
    }
    Value invoke_virtual_on_object(Vm&, JObject&, const std::string&, const std::string& name, const std::string&,
                                   const std::vector<Value>&) override {
        throw JavaThrow("java/lang/NoSuchMethodError", name);
    }
    void init_library_super(Vm&, JObject&, const std::string&, const std::string&, const std::vector<Value>&) override {}
    Value get_static_field(Vm&, const std::string& owner, const std::string& name) override {
        throw JavaThrow("java/lang/NoSuchFieldError", owner + "." + name);
    }
    bool is_host_instance(const Value& o, const std::string& cn) override {
        if (!o.is_ref()) return false;
        if (auto* t = dynamic_cast<const JThrowable*>(o.as_ref().get())) return library_is_a(t->class_name, cn);
        return false;
    }
    std::string runtime_class_name(const Value& o) override {
        if (!o.is_ref()) return "java/lang/Object";
        const Object* obj = o.as_ref().get();
        if (dynamic_cast<const StringObj*>(obj)) return "java/lang/String";
        if (auto* t = dynamic_cast<const JThrowable*>(obj)) return t->class_name;
        return "java/lang/Object";
    }
    bool library_is_a(const std::string& lib, const std::string& cn) override {
        for (std::string cur = lib; !cur.empty(); cur = library_parent(cur)) {
            if (cur == cn) return true;
        }
        return false;
    }
};

std::shared_ptr<ClassTable> load_program() {
    auto table = std::make_shared<ClassTable>();
    for (const auto& c : fixtures::kClasses) {
        table->add(ClassParser::parse(c.data, c.size));
    }
    table->link();
    return table;
}

Value call(Vm& vm, const std::string& name, const std::string& desc, std::vector<Value> args) {
    return vm.invoke_static("Calc", name, desc, args);
}

bool throws_java(const std::string& expected_class, const std::function<void()>& fn) {
    try {
        fn();
    } catch (const JavaThrow& t) {
        return t.class_name() == expected_class;
    }
    return false;
}

void test_arithmetic_and_recursion(Vm& vm) {
    CHECK(call(vm, "fib", "(I)I", {Value(std::int32_t{10})}).as_int() == 55);
    CHECK(call(vm, "sum_to", "(I)J", {Value(std::int32_t{100})}).as_long() == 4950);
    CHECK(call(vm, "dm", "(D)D", {Value(2.0)}).as_double() == 3.5);
    CHECK(call(vm, "shifts", "(I)I", {Value(std::int32_t{16})}).as_int() == 140);
    CHECK(call(vm, "d2i", "(D)I", {Value(3.99e20)}).as_int() == 2147483647);
    CHECK(call(vm, "d2i", "(D)I", {Value(-2.5)}).as_int() == -2);
}

void test_division_semantics(Vm& vm) {
    // Java: MIN_VALUE / -1 == MIN_VALUE (no trap).
    CHECK(call(vm, "idivm", "(II)I", {Value(std::int32_t{INT32_MIN}), Value(std::int32_t{-1})}).as_int() == INT32_MIN);
    CHECK(call(vm, "divide", "(II)I", {Value(std::int32_t{7}), Value(std::int32_t{2})}).as_int() == 3);
    // Caught inside the method: division by zero is an ArithmeticException.
    CHECK(call(vm, "divide", "(II)I", {Value(std::int32_t{7}), Value(std::int32_t{0})}).as_int() == -1);
    // Uncaught: propagates to the host with the right class name.
    CHECK(throws_java("java/lang/ArithmeticException", [&] {
        call(vm, "boom", "(I)I", {Value(std::int32_t{0})});
    }));
}

void test_arrays(Vm& vm) {
    const Value arr = call(vm, "fill", "(I)[I", {Value(std::int32_t{4})});
    auto* ia = arr.is_ref() ? dynamic_cast<IntArray*>(arr.as_ref().get()) : nullptr;
    CHECK(ia != nullptr);
    if (ia) {
        CHECK(ia->data.size() == 4);
        CHECK(ia->data[0] == 0 && ia->data[1] == 1 && ia->data[2] == 4 && ia->data[3] == 9);
    }
    CHECK(call(vm, "oob", "()I", {}).as_int() == -2);
}

void test_switch_and_strings(Vm& vm) {
    CHECK(call(vm, "sw", "(I)I", {Value(std::int32_t{1})}).as_int() == 10);
    CHECK(call(vm, "sw", "(I)I", {Value(std::int32_t{2})}).as_int() == 20);
    CHECK(call(vm, "sw", "(I)I", {Value(std::int32_t{100})}).as_int() == 7);
    CHECK(call(vm, "sw", "(I)I", {Value(std::int32_t{5})}).as_int() == 0);

    const Value s = call(vm, "greet", "()Ljava/lang/String;", {});
    auto* so = s.is_ref() ? dynamic_cast<StringObj*>(s.as_ref().get()) : nullptr;
    CHECK(so != nullptr && so->value == u"h\u00e9llo");
}

void test_objects_fields_and_interfaces(Vm& vm) {
    // new Box() (interpreted), putfield/getfield, and a static final constant from Calc.
    CHECK(call(vm, "field", "()I", {}).as_int() == 8);
    // Interface call dispatched to Square.area().
    CHECK(call(vm, "virt", "()I", {}).as_int() == 4);
}

void test_class_init_and_npe(Vm& vm) {
    // <clinit> runs on first use: counter starts at 5, bump() pre-increments.
    CHECK(call(vm, "bump", "()I", {}).as_int() == 6);
    CHECK(call(vm, "bump", "()I", {}).as_int() == 7);
    // Null receiver is a NullPointerException, caught by the method's handler.
    CHECK(call(vm, "npe", "()I", {}).as_int() == -3);
}

void test_stop(Vm& vm) {
    vm.stop();
    bool stopped = false;
    try {
        call(vm, "fib", "(I)I", {Value(std::int32_t{3})});
    } catch (const VmStoppedException&) {
        stopped = true;
    }
    CHECK(stopped);
}

}  // namespace

int main() {
    auto table = load_program();
    StubHost host;
    Vm vm(*table, host);
    test_arithmetic_and_recursion(vm);
    test_division_semantics(vm);
    test_arrays(vm);
    test_switch_and_strings(vm);
    test_objects_fields_and_interfaces(vm);
    test_class_init_and_npe(vm);
    test_stop(vm);
    if (failures == 0) std::printf("vm_test: all checks passed\n");
    return failures == 0 ? 0 : 1;
}
