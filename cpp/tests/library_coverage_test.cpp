// Drives more of the ported library through the VM (LibraryHost): strings, boxed values,
// java.util collections, StringTokenizer and Math.
#include <cstdio>
#include <string>
#include <vector>

#include "interp/class_table.hpp"
#include "interp/host_bridge.hpp"
#include "interp/java_throw.hpp"
#include "interp/libraries.hpp"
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

    run("vector_and_stack", [&] {
        Value v = neu("java/util/Vector", "()V", {});
        CHECK(class_of_throw([&] { vc(v, "java/util/Vector", "firstElement", "()Ljava/lang/Object;", {}); }) ==
              "java/util/NoSuchElementException");
        CHECK(class_of_throw([&] { vc(v, "java/util/Vector", "lastElement", "()Ljava/lang/Object;", {}); }) ==
              "java/util/NoSuchElementException");
        CHECK(class_of_throw([&] { vc(v, "java/util/Vector", "elementAt", "(I)Ljava/lang/Object;", {I(0)}); }) ==
              "java/lang/ArrayIndexOutOfBoundsException");
        CHECK(class_of_throw([&] { vc(v, "java/util/Vector", "insertElementAt", "(Ljava/lang/Object;I)V", {S(u"a"), I(5)}); }) ==
              "java/lang/ArrayIndexOutOfBoundsException");
        vc(v, "java/util/Vector", "addElement", "(Ljava/lang/Object;)V", {S(u"a")});
        vc(v, "java/util/Vector", "addElement", "(Ljava/lang/Object;)V", {S(u"b")});
        Value it = vc(v, "java/util/Vector", "iterator", "()Ljava/util/Iterator;", {});
        CHECK(class_of_throw([&] { vc(it, "java/util/Iterator", "remove", "()V", {}); }) ==
              "java/lang/IllegalStateException");
        CHECK(jstring_value(vc(it, "java/util/Iterator", "next", "()Ljava/lang/Object;", {})) == u"a");
        vc(it, "java/util/Iterator", "remove", "()V", {});
        CHECK(vc(v, "java/util/Vector", "size", "()I", {}).as_int() == 1);
        CHECK(jstring_value(vc(v, "java/util/Vector", "elementAt", "(I)Ljava/lang/Object;", {I(0)})) == u"b");

        Value stk = neu("java/util/Stack", "()V", {});
        CHECK(vc(stk, "java/util/Stack", "empty", "()Z", {}).as_int() == 1);
        CHECK(class_of_throw([&] { vc(stk, "java/util/Stack", "pop", "()Ljava/lang/Object;", {}); }) ==
              "java/util/EmptyStackException");
        vc(stk, "java/util/Stack", "push", "(Ljava/lang/Object;)Ljava/lang/Object;", {S(u"first")});
        vc(stk, "java/util/Stack", "push", "(Ljava/lang/Object;)Ljava/lang/Object;", {S(u"second")});
        CHECK(vc(stk, "java/util/Stack", "search", "(Ljava/lang/Object;)I", {S(u"first")}).as_int() == 2);
        CHECK(jstring_value(vc(stk, "java/util/Stack", "peek", "()Ljava/lang/Object;", {})) == u"second");
        CHECK(jstring_value(vc(stk, "java/util/Stack", "pop", "()Ljava/lang/Object;", {})) == u"second");
        CHECK(vc(stk, "java/util/Stack", "size", "()I", {}).as_int() == 1);
    });

    run("hashtable_typed_keys", [&] {
        Value h = neu("java/util/Hashtable", "()V", {});
        CHECK(class_of_throw([&] {
                  vc(h, "java/util/Hashtable", "put", "(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;",
                     {Value::null(), S(u"v")});
              }) == "java/lang/NullPointerException");
        vc(h, "java/util/Hashtable", "put", "(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;",
           {I(1), S(u"one-int")});
        vc(h, "java/util/Hashtable", "put", "(Ljava/lang/Object;Ljava/lang/Object;)Ljava/lang/Object;",
           {S(u"1"), S(u"one-str")});
        CHECK(vc(h, "java/util/Hashtable", "size", "()I", {}).as_int() == 2);
        CHECK(jstring_value(vc(h, "java/util/Hashtable", "get", "(Ljava/lang/Object;)Ljava/lang/Object;", {I(1)})) == u"one-int");
        CHECK(jstring_value(vc(h, "java/util/Hashtable", "get", "(Ljava/lang/Object;)Ljava/lang/Object;", {S(u"1")})) == u"one-str");
        Value keys = vc(h, "java/util/Hashtable", "keys", "()Ljava/util/Enumeration;", {});
        bool saw_int = false, saw_str = false;
        while (vc(keys, "java/util/Enumeration", "hasMoreElements", "()Z", {}).as_int() != 0) {
            Value k = vc(keys, "java/util/Enumeration", "nextElement", "()Ljava/lang/Object;", {});
            if (k.is_int() && k.as_int() == 1) saw_int = true;
            if (k.is_ref() && jstring_value(k) == u"1") saw_str = true;
        }
        CHECK(saw_int && saw_str);
    });

    run("date_and_random", [&] {
        Value now = neu("java/util/Date", "()V", {});
        CHECK(vc(now, "java/util/Date", "getTime", "()J", {}).as_long() > 0);
        Value d1 = neu("java/util/Date", "(J)V", {J(1000)});
        Value d2 = neu("java/util/Date", "(J)V", {J(2000)});
        CHECK(vc(d1, "java/util/Date", "compareTo", "(Ljava/util/Date;)I", {d2}).as_int() < 0);

        Value r1 = neu("java/util/Random", "(J)V", {J(-1)});
        Value r2 = neu("java/util/Random", "(J)V", {J(-1)});
        CHECK(vc(r1, "java/util/Random", "nextInt", "()I", {}).as_int() ==
              vc(r2, "java/util/Random", "nextInt", "()I", {}).as_int());
    });

    run("arraylist_and_linkedlist", [&] {
        Value list = neu("java/util/ArrayList", "()V", {});
        CHECK(class_of_throw([&] { vc(list, "java/util/ArrayList", "get", "(I)Ljava/lang/Object;", {I(0)}); }) ==
              "java/lang/IndexOutOfBoundsException");
        CHECK(class_of_throw([&] { vc(list, "java/util/ArrayList", "add", "(ILjava/lang/Object;)V", {I(3), S(u"x")}); }) ==
              "java/lang/IndexOutOfBoundsException");
        vc(list, "java/util/ArrayList", "add", "(Ljava/lang/Object;)Z", {S(u"a")});
        vc(list, "java/util/ArrayList", "add", "(Ljava/lang/Object;)Z", {S(u"b")});
        vc(list, "java/util/ArrayList", "add", "(Ljava/lang/Object;)Z", {S(u"a")});
        CHECK(vc(list, "java/util/ArrayList", "lastIndexOf", "(Ljava/lang/Object;)I", {S(u"a")}).as_int() == 2);
        Value sub = vc(list, "java/util/ArrayList", "subList", "(II)Ljava/util/List;", {I(1), I(3)});
        CHECK(vc(sub, "java/util/List", "size", "()I", {}).as_int() == 2);
        CHECK(jstring_value(vc(list, "java/util/ArrayList", "toString", "()Ljava/lang/String;", {})) == u"[a, b, a]");

        Value ll = neu("java/util/LinkedList", "()V", {});
        vc(ll, "java/util/LinkedList", "addFirst", "(Ljava/lang/Object;)V", {S(u"head")});
        vc(ll, "java/util/LinkedList", "addLast", "(Ljava/lang/Object;)V", {S(u"tail")});
        CHECK(jstring_value(vc(ll, "java/util/LinkedList", "getFirst", "()Ljava/lang/Object;", {})) == u"head");
        CHECK(jstring_value(vc(ll, "java/util/LinkedList", "getLast", "()Ljava/lang/Object;", {})) == u"tail");
        CHECK(jstring_value(vc(ll, "java/util/LinkedList", "poll", "()Ljava/lang/Object;", {})) == u"head");
        CHECK(jstring_value(vc(ll, "java/util/LinkedList", "removeLast", "()Ljava/lang/Object;", {})) == u"tail");
        CHECK(vc(ll, "java/util/LinkedList", "peek", "()Ljava/lang/Object;", {}).is_null());
    });

    run("arrays_and_collections", [&] {
        auto arr = std::make_shared<ArrayObj>('L', 3);
        arr->elements[0] = S(u"cherry");
        arr->elements[1] = S(u"apple");
        arr->elements[2] = S(u"banana");
        Value av(arr);
        st("java/util/Arrays", "sort", "([Ljava/lang/Object;)V", {av});
        CHECK(jstring_value(arr->elements[0]) == u"apple");
        CHECK(jstring_value(arr->elements[1]) == u"banana");
        CHECK(jstring_value(arr->elements[2]) == u"cherry");
        CHECK(st("java/util/Arrays", "binarySearch", "([Ljava/lang/Object;Ljava/lang/Object;)I", {av, S(u"banana")}).as_int() == 1);
        CHECK(st("java/util/Arrays", "binarySearch", "([Ljava/lang/Object;IILjava/lang/Object;)I", {av, I(0), I(2), S(u"cherry")}).as_int() < 0);

        Value list = st("java/util/Arrays", "asList", "([Ljava/lang/Object;)Ljava/util/List;", {av});
        CHECK(vc(list, "java/util/List", "size", "()I", {}).as_int() == 3);
        st("java/util/Collections", "reverse", "(Ljava/util/List;)V", {list});
        CHECK(jstring_value(vc(list, "java/util/List", "get", "(I)Ljava/lang/Object;", {I(0)})) == u"cherry");
        st("java/util/Collections", "sort", "(Ljava/util/List;)V", {list});
        CHECK(jstring_value(vc(list, "java/util/List", "get", "(I)Ljava/lang/Object;", {I(0)})) == u"apple");
        CHECK(jstring_value(st("java/util/Collections", "min", "(Ljava/util/Collection;)Ljava/lang/Object;", {list})) == u"apple");
        CHECK(jstring_value(st("java/util/Collections", "max", "(Ljava/util/Collection;)Ljava/lang/Object;", {list})) == u"cherry");
        st("java/util/Collections", "rotate", "(Ljava/util/List;I)V", {list, I(1)});
        CHECK(jstring_value(vc(list, "java/util/List", "get", "(I)Ljava/lang/Object;", {I(0)})) == u"cherry");
        st("java/util/Collections", "swap", "(Ljava/util/List;II)V", {list, I(0), I(1)});
        CHECK(jstring_value(vc(list, "java/util/List", "get", "(I)Ljava/lang/Object;", {I(0)})) == u"apple");
    });

    run("calendar_and_properties", [&] {
        Value tz = st("java/util/TimeZone", "getTimeZone", "(Ljava/lang/String;)Ljava/util/TimeZone;", {S(u"GMT")});
        Value cal = st("java/util/Calendar", "getInstance", "(Ljava/util/TimeZone;)Ljava/util/Calendar;", {tz});
        vc(cal, "java/util/Calendar", "set", "(III)V", {I(2024), I(0), I(31)});  // 2024-01-31 (leap year)
        CHECK(vc(cal, "java/util/Calendar", "get", "(I)I", {I(3)}).as_int() == 5);  // WEEK_OF_YEAR
        vc(cal, "java/util/Calendar", "add", "(II)V", {I(2), I(1)});  // +1 month -> 2024-02-29
        CHECK(vc(cal, "java/util/Calendar", "get", "(I)I", {I(2)}).as_int() == 1);
        CHECK(vc(cal, "java/util/Calendar", "get", "(I)I", {I(5)}).as_int() == 29);
        CHECK(vc(cal, "java/util/Calendar", "getActualMaximum", "(I)I", {I(5)}).as_int() == 29);
        vc(cal, "java/util/Calendar", "set", "(II)V", {I(6), I(1)});  // DAY_OF_YEAR = 1 -> Jan 1
        CHECK(vc(cal, "java/util/Calendar", "get", "(I)I", {I(2)}).as_int() == 0);
        CHECK(vc(cal, "java/util/Calendar", "get", "(I)I", {I(5)}).as_int() == 1);

        std::string prop_src = "hello = world\\\n continued\nspacekey val\\n2\nuni=\\u0041\\u0042\n";
        auto stream = std::make_shared<JStreamObj>(
            false, std::vector<std::uint8_t>(prop_src.begin(), prop_src.end()));
        Value wrapped(std::make_shared<HostObj>("java/io/InputStream", stream));
        Value props = neu("java/util/Properties", "()V", {});
        vc(props, "java/util/Properties", "load", "(Ljava/io/InputStream;)V", {wrapped});
        CHECK(jstring_value(vc(props, "java/util/Properties", "getProperty", "(Ljava/lang/String;)Ljava/lang/String;", {S(u"hello")})) ==
              u"worldcontinued");
        CHECK(jstring_value(vc(props, "java/util/Properties", "getProperty", "(Ljava/lang/String;)Ljava/lang/String;", {S(u"spacekey")})) ==
              u"val\n2");
        CHECK(jstring_value(vc(props, "java/util/Properties", "getProperty", "(Ljava/lang/String;)Ljava/lang/String;", {S(u"uni")})) ==
              u"AB");
        Value names = vc(props, "java/util/Properties", "stringPropertyNames", "()Ljava/util/Set;", {});
        CHECK(vc(names, "java/util/Set", "size", "()I", {}).as_int() == 3);
    });

    run("timer_and_timertask", [&] {
        Value timer = neu("java/util/Timer", "()V", {});
        Value task = neu("java/util/TimerTask", "()V", {});
        // Runtime/src TimerTask.cancel: true only for a task that is scheduled and not cancelled.
        CHECK(vc(task, "java/util/TimerTask", "cancel", "()Z", {}).as_int() == 0);
        Value pending = neu("java/util/TimerTask", "()V", {});
        vc(timer, "java/util/Timer", "schedule", "(Ljava/util/TimerTask;J)V", {pending, J(60000)});
        CHECK(vc(pending, "java/util/TimerTask", "cancel", "()Z", {}).as_int() == 1);
        CHECK(vc(pending, "java/util/TimerTask", "cancel", "()Z", {}).as_int() == 0);
        CHECK(class_of_throw([&] {
                  vc(timer, "java/util/Timer", "schedule", "(Ljava/util/TimerTask;J)V", {task, J(10)});
              }) == "java/lang/IllegalStateException");
        // purge() removes the cancelled task still queued from the schedule above.
        CHECK(vc(timer, "java/util/Timer", "purge", "()I", {}).as_int() == 1);
        vc(timer, "java/util/Timer", "cancel", "()V", {});
    });

    run("timer_fixed_rate_and_date", [&] {
        Value timer = neu("java/util/Timer", "()V", {});
        Value rate_task = neu("java/util/TimerTask", "()V", {});
        vc(timer, "java/util/Timer", "scheduleAtFixedRate", "(Ljava/util/TimerTask;JJ)V",
           {rate_task, J(0), J(15)});
        CHECK(vc(rate_task, "java/util/TimerTask", "scheduledExecutionTime", "()J", {}).as_long() >= 0);

        Value past_date = neu("java/util/Date", "(J)V", {J(1)});
        Value date_task = neu("java/util/TimerTask", "()V", {});
        vc(timer, "java/util/Timer", "scheduleAtFixedRate", "(Ljava/util/TimerTask;Ljava/util/Date;J)V",
           {date_task, past_date, J(15)});
        CHECK(vc(date_task, "java/util/TimerTask", "scheduledExecutionTime", "()J", {}).as_long() >= 0);

        Value once_date = neu("java/util/Date", "(J)V", {J(1)});
        Value once_task = neu("java/util/TimerTask", "()V", {});
        vc(timer, "java/util/Timer", "schedule", "(Ljava/util/TimerTask;Ljava/util/Date;)V",
           {once_task, once_date});

        Value repeat_date = neu("java/util/Date", "(J)V", {J(1)});
        Value repeat_task = neu("java/util/TimerTask", "()V", {});
        vc(timer, "java/util/Timer", "schedule", "(Ljava/util/TimerTask;Ljava/util/Date;J)V",
           {repeat_task, repeat_date, J(15)});

        CHECK(class_of_throw([&] {
                  vc(timer, "java/util/Timer", "scheduleAtFixedRate", "(Ljava/util/TimerTask;JJ)V",
                     {rate_task, J(0), J(15)});
              }) == "java/lang/IllegalStateException");

        vc(timer, "java/util/Timer", "cancel", "()V", {});
        CHECK(vc(timer, "java/util/Timer", "purge", "()I", {}).as_int() >= 0);
    });

    run("bitset", [&] {
        Value a = neu("java/util/BitSet", "()V", {});
        CHECK(vc(a, "java/util/BitSet", "isEmpty", "()Z", {}).as_int() == 1);
        CHECK(vc(a, "java/util/BitSet", "cardinality", "()I", {}).as_int() == 0);
        CHECK(vc(a, "java/util/BitSet", "length", "()I", {}).as_int() == 0);

        vc(a, "java/util/BitSet", "set", "(I)V", {I(1)});
        vc(a, "java/util/BitSet", "set", "(II)V", {I(3), I(6)});
        vc(a, "java/util/BitSet", "set", "(IZ)V", {I(4), I(0)});
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(1)}).as_int() == 1);
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(3)}).as_int() == 1);
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(4)}).as_int() == 0);
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(5)}).as_int() == 1);
        CHECK(vc(a, "java/util/BitSet", "cardinality", "()I", {}).as_int() == 3);
        CHECK(vc(a, "java/util/BitSet", "length", "()I", {}).as_int() == 6);

        vc(a, "java/util/BitSet", "flip", "(I)V", {I(2)});
        vc(a, "java/util/BitSet", "flip", "(II)V", {I(1), I(4)});
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(1)}).as_int() == 0);
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(2)}).as_int() == 0);
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(3)}).as_int() == 0);

        Value b = neu("java/util/BitSet", "(I)V", {I(8)});
        vc(b, "java/util/BitSet", "set", "(I)V", {I(5)});
        vc(b, "java/util/BitSet", "set", "(I)V", {I(7)});
        CHECK(vc(a, "java/util/BitSet", "intersects", "(Ljava/util/BitSet;)Z", {b}).as_int() == 1);

        Value c = neu("java/util/BitSet", "()V", {});
        vc(c, "java/util/BitSet", "set", "(I)V", {I(2)});
        vc(c, "java/util/BitSet", "set", "(I)V", {I(5)});
        vc(a, "java/util/BitSet", "and", "(Ljava/util/BitSet;)V", {c});
        CHECK(vc(a, "java/util/BitSet", "cardinality", "()I", {}).as_int() == 1);

        vc(a, "java/util/BitSet", "or", "(Ljava/util/BitSet;)V", {b});
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(7)}).as_int() == 1);

        vc(a, "java/util/BitSet", "xor", "(Ljava/util/BitSet;)V", {c});
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(5)}).as_int() == 0);

        vc(a, "java/util/BitSet", "andNot", "(Ljava/util/BitSet;)V", {b});
        CHECK(vc(a, "java/util/BitSet", "get", "(I)Z", {I(7)}).as_int() == 0);

        vc(a, "java/util/BitSet", "clear", "(I)V", {I(2)});
        vc(a, "java/util/BitSet", "clear", "(II)V", {I(0), I(10)});
        vc(a, "java/util/BitSet", "clear", "()V", {});
        CHECK(vc(a, "java/util/BitSet", "isEmpty", "()Z", {}).as_int() == 1);

        Value eq1 = neu("java/util/BitSet", "()V", {});
        Value eq2 = neu("java/util/BitSet", "(I)V", {I(32)});
        vc(eq1, "java/util/BitSet", "set", "(I)V", {I(2)});
        vc(eq1, "java/util/BitSet", "set", "(I)V", {I(5)});
        vc(eq2, "java/util/BitSet", "set", "(I)V", {I(2)});
        vc(eq2, "java/util/BitSet", "set", "(I)V", {I(5)});
        CHECK(vc(eq1, "java/util/BitSet", "equals", "(Ljava/lang/Object;)Z", {eq2}).as_int() == 1);
        CHECK(vc(eq1, "java/util/BitSet", "hashCode", "()I", {}).as_int() ==
              vc(eq2, "java/util/BitSet", "hashCode", "()I", {}).as_int());
        CHECK(jstring_value(vc(eq1, "java/util/BitSet", "toString", "()Ljava/lang/String;", {})) == u"{2, 5}");
        CHECK(vc(eq1, "java/util/BitSet", "equals", "(Ljava/lang/Object;)Z", {Value::null()}).as_int() == 0);
        CHECK(vc(eq1, "java/util/BitSet", "equals", "(Ljava/lang/Object;)Z", {S(u"bitset")}).as_int() == 0);

        CHECK(class_of_throw([&] { neu("java/util/BitSet", "(I)V", {I(-1)}); }) ==
              "java/lang/NegativeArraySizeException");
        CHECK(class_of_throw([&] { vc(a, "java/util/BitSet", "set", "(I)V", {I(-1)}); }) ==
              "java/lang/IndexOutOfBoundsException");
        CHECK(class_of_throw([&] { vc(a, "java/util/BitSet", "set", "(II)V", {I(5), I(2)}); }) ==
              "java/lang/IndexOutOfBoundsException");
        CHECK(class_of_throw([&] { vc(a, "java/util/BitSet", "and", "(Ljava/util/BitSet;)V", {Value::null()}); }) ==
              "java/lang/NullPointerException");
        CHECK(class_of_throw([&] { vc(a, "java/util/BitSet", "and", "(Ljava/util/BitSet;)V", {S(u"not-bitset")}); }) ==
              "java/lang/ClassCastException");
    });

    if (failures == 0) {
        std::printf("library_coverage_test: all checks passed\n");
        return 0;
    }
    std::printf("library_coverage_test: %d failure(s)\n", failures);
    return 1;
}
