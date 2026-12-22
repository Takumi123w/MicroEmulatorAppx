// Drives more of the ported library through the VM (LibraryHost): strings, boxed values,
// java.util collections, StringTokenizer and Math.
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

static Value I(std::int32_t v) { return Value(v); }
static Value J(std::int64_t v) { return Value(v); }
static Value S(const char16_t* s) { return make_jstring(s); }

static std::string class_of_throw(const std::function<void()>& fn) {
    try {
        fn();
    } catch (const JavaThrow& t) {
        return t.class_name();
    } catch (const std::exception& e) {
        return std::string("std:") + e.what();
    }
    return "";
}

// Runs one section; a C++ exception inside it is reported by name instead of ending the run.
template <typename F>
static void run(const char* name, F fn) {
    try {
        fn();
    } catch (const std::exception& e) {
        std::fprintf(stderr, "FAIL section %s: %s\n", name, e.what());
        ++failures;
    }
}

int main() {
    ClassTable classes;
    LibraryHost host;
    Vm vm(classes, host);
    auto st = [&](const char* owner, const char* name, const char* desc, std::vector<Value> args) {
        return vm.invoke_static(owner, name, desc, args);
    };
    auto vc = [&](const Value& recv, const char* owner, const char* name, const char* desc, std::vector<Value> args) {
        return vm.invoke_virtual_internal(182, recv, owner, name, desc, args);
    };
    auto neu = [&](const char* cls, const char* desc, std::vector<Value> args) {
        return Value(host.new_library(vm, cls, desc, args));
    };

        run("math", [&] {
// Math.
    CHECK(st("java/lang/Math", "abs", "(I)I", {I(-5)}).as_int() == 5);
    CHECK(st("java/lang/Math", "min", "(JJ)J", {J(4), J(9)}).as_long() == 4);
    CHECK(std::abs(st("java/lang/Math", "sqrt", "(D)D", {Value(16.0)}).as_double() - 4.0) < 1e-12);
    });

    run("boxed", [&] {
// Boxed values and Integer helpers.
    CHECK(st("java/lang/Integer", "toString", "(I)Ljava/lang/String;", {I(-123)}).is_ref());
    CHECK(jstring_value(st("java/lang/Integer", "toString", "(I)Ljava/lang/String;", {I(-123)})) == u"-123");
    CHECK(st("java/lang/Long", "parseLong", "(Ljava/lang/String;)J", {S(u"9000000000")}).as_long() == 9000000000LL);
    CHECK(st("java/lang/Character", "isDigit", "(C)Z", {I('7')}).as_int() == 1);
    });

    run("string", [&] {
        Value s = S(u"Hello, World");
        CHECK(vc(s, "java/lang/String", "length", "()I", {}).as_int() == 12);
        CHECK(vc(s, "java/lang/String", "charAt", "(I)C", {I(4)}).as_int() == 'o');
        CHECK(jstring_value(vc(s, "java/lang/String", "substring", "(II)Ljava/lang/String;", {I(0), I(5)})) == u"Hello");
        CHECK(vc(s, "java/lang/String", "indexOf", "(Ljava/lang/String;)I", {S(u"World")}).as_int() == 7);
        CHECK(vc(s, "java/lang/String", "indexOf", "(Ljava/lang/String;)I", {S(u"zzz")}).as_int() == -1);
        CHECK(vc(s, "java/lang/String", "startsWith", "(Ljava/lang/String;)Z", {S(u"Hell")}).as_int() == 1);
        CHECK(vc(s, "java/lang/String", "endsWith", "(Ljava/lang/String;)Z", {S(u"Hell")}).as_int() == 0);
        CHECK(vc(s, "java/lang/String", "equals", "(Ljava/lang/Object;)Z", {S(u"Hello, World")}).as_int() == 1);
        CHECK(jstring_value(vc(s, "java/lang/String", "toUpperCase", "()Ljava/lang/String;", {})) == u"HELLO, WORLD");
    });

    run("tokenizer", [&] {
// StringTokenizer.
    {
        Value tok = neu("java/util/StringTokenizer", "(Ljava/lang/String;Ljava/lang/String;)V",
                        {S(u"a,b,,c"), S(u",")});
        CHECK(vc(tok, "java/util/StringTokenizer", "countTokens", "()I", {}).as_int() == 3);
        CHECK(jstring_value(vc(tok, "java/util/StringTokenizer", "nextToken", "()Ljava/lang/String;", {})) == u"a");
    }
    });

    run("vector", [&] {
// Vector.
    {
        Value v = neu("java/util/Vector", "()V", {});
        vc(v, "java/util/Vector", "addElement", "(Ljava/lang/Object;)V", {S(u"x")});
        vc(v, "java/util/Vector", "addElement", "(Ljava/lang/Object;)V", {S(u"y")});
        CHECK(vc(v, "java/util/Vector", "size", "()I", {}).as_int() == 2);
        CHECK(jstring_value(vc(v, "java/util/Vector", "elementAt", "(I)Ljava/lang/Object;", {I(1)})) == u"y");
    }
    });

    run("hashtable", [&] {
// Hashtable.
    {
        Value h = neu("java/util/Hashtable", "()V", {});
        vc(h, "java/util/Hashtable", "put", "(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;",
           {S(u"k"), S(u"v")});
        CHECK(jstring_value(vc(h, "java/util/Hashtable", "get", "(Ljava/lang/Object;)Ljava/lang/Object;",
                               {S(u"k")})) == u"v");
        CHECK(vc(h, "java/util/Hashtable", "containsKey", "(Ljava/lang/Object;)Z", {S(u"k")}).as_int() == 1);
    }
    });

    run("errors", [&] {
// Errors come back as Java exceptions, not host crashes.
    CHECK(class_of_throw([&] {
              st("java/lang/Integer", "parseInt", "(Ljava/lang/String;)I", {S(u"nope")});
          }) == "java/lang/NumberFormatException");
    });

    if (failures == 0) {
        std::printf("library_coverage_test: all checks passed\n");
        return 0;
    }
    std::printf("library_coverage_test: %d failure(s)\n", failures);
    return 1;
}
