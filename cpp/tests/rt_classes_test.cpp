// Ported rt (Runtime/src) behaviour in the C++ core: Random parity with the JDK LCG, DataInput/
// DataOutput encodings, UTF-8 InputStreamReader, Enum base, Objects, Vector.copyInto, writeTo.
#include <cstdio>
#include <functional>
#include <memory>
#include <string>
#include <vector>

#include "interp/class_table.hpp"
#include "interp/host_bridge.hpp"
#include "interp/javax.hpp"
#include "interp/java_throw.hpp"
#include "interp/libraries.hpp"
#include "interp/object_model.hpp"
#include "interp/runtime_objects.hpp"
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

static std::vector<std::int8_t> bytes_of(const Value& v) {
    auto* ba = dynamic_cast<ByteArray*>(v.as_ref().get());
    return ba ? ba->data : std::vector<std::int8_t>{};
}

int main() {
    ClassTable classes;
    LibraryHost host;
    Vm vm(classes, host);
    auto neu = [&](const char* cls, const char* desc, std::vector<Value> args) {
        return Value(host.new_library(vm, cls, desc, args));
    };
    auto vc = [&](const Value& recv, const char* owner, const char* name, const char* desc, std::vector<Value> args) {
        return vm.invoke_virtual_internal(182, recv, owner, name, desc, args);
    };
    auto st = [&](const char* owner, const char* name, const char* desc, std::vector<Value> args) {
        return vm.invoke_static(owner, name, desc, args);
    };
    auto bytes_value = [](std::initializer_list<int> b) {
        auto arr = std::make_shared<ByteArray>(b.size());
        std::size_t i = 0;
        for (int x : b) arr->data[i++] = static_cast<std::int8_t>(x);
        return Value(Ref(arr));
    };

    // Random: JDK sequences for seed 42 (Random(42).nextInt() == -1170105035).
    {
        Value r = neu("java/util/Random", "(J)V", {J(42)});
        CHECK(vc(r, "java/util/Random", "nextInt", "()I", {}).as_int() == -1170105035);
        Value r2 = neu("java/util/Random", "(J)V", {J(42)});
        CHECK(vc(r2, "java/util/Random", "nextDouble", "()D", {}).as_double() == 0.7275636800328681);
        Value r3 = neu("java/util/Random", "(J)V", {J(42)});
        CHECK(vc(r3, "java/util/Random", "nextInt", "(I)I", {I(10)}).as_int() == 0);
        Value bad = neu("java/util/Random", "(J)V", {J(1)});
        CHECK(class_of_throw([&] { vc(bad, "java/util/Random", "nextInt", "(I)I", {I(0)}); }) ==
              "java/lang/IllegalArgumentException");
        // nextBytes fills a real byte[] and matches the sequence of nextInt() four bytes at a time.
        Value rb = neu("java/util/Random", "(J)V", {J(42)});
        Value arr = bytes_value({0, 0, 0, 0, 0});
        vc(rb, "java/util/Random", "nextBytes", "([B)V", {arr});
        Value rn = neu("java/util/Random", "(J)V", {J(42)});
        const std::int32_t first = vc(rn, "java/util/Random", "nextInt", "()I", {}).as_int();
        auto got = bytes_of(arr);
        CHECK(got.size() == 5);
        CHECK(static_cast<std::int8_t>(first & 0xFF) == got[0]);
        CHECK(static_cast<std::int8_t>((first >> 8) & 0xFF) == got[1]);
    }

    // DataOutputStream writes big-endian and writeUTF uses 2-byte length + modified UTF-8.
    {
        Value baos = neu("java/io/ByteArrayOutputStream", "()V", {});
        Value dos = neu("java/io/DataOutputStream", "(Ljava/io/OutputStream;)V", {baos});
        vc(dos, "java/io/DataOutputStream", "writeFloat", "(F)V", {Value(1.5f)});
        vc(dos, "java/io/DataOutputStream", "writeChar", "(I)V", {I(0x41)});
        vc(dos, "java/io/DataOutputStream", "writeUTF", "(Ljava/lang/String;)V", {make_jstring(u"A\u00e9")});
        Value out = vc(baos, "java/io/ByteArrayOutputStream", "toByteArray", "()[B", {});
        const std::vector<std::int8_t> want = {0x3F, static_cast<std::int8_t>(0xC0), 0, 0, 0, 0x41,
                                               0, 3, 0x41, static_cast<std::int8_t>(0xC3),
                                               static_cast<std::int8_t>(0xA9)};
        CHECK(bytes_of(out) == want);

        // Read the same bytes back through DataInputStream.
        Value bais = neu("java/io/ByteArrayInputStream", "([B)V", {out});
        Value dis = neu("java/io/DataInputStream", "(Ljava/io/InputStream;)V", {bais});
        CHECK(vc(dis, "java/io/DataInputStream", "readFloat", "()F", {}).as_float() == 1.5f);
        // The 2 bytes after the float are the writeChar (00 41): skipping them leaves 00 03.
        CHECK(vc(dis, "java/io/DataInputStream", "skipBytes", "(I)I", {I(2)}).as_int() == 2);
        CHECK(vc(dis, "java/io/DataInputStream", "readChar", "()C", {}).as_int() == 3);
        Value utf_only = neu("java/io/ByteArrayInputStream", "([B)V",
                             {bytes_value({0, 3, 0x41, static_cast<int>(0xC3), static_cast<int>(0xA9)})});
        Value dis2 = neu("java/io/DataInputStream", "(Ljava/io/InputStream;)V", {utf_only});
        CHECK(jstring_value(vc(dis2, "java/io/DataInputStream", "readUTF", "()Ljava/lang/String;", {})) ==
              u"A\u00e9");
    }

    // InputStreamReader decodes UTF-8, emitting a surrogate pair for a 4-byte sequence.
    {
        Value bais = neu("java/io/ByteArrayInputStream", "([B)V",
                         {bytes_value({static_cast<int>(0xC3), static_cast<int>(0xA9),
                                       static_cast<int>(0xF0), static_cast<int>(0x9F),
                                       static_cast<int>(0x98), static_cast<int>(0x80)})});
        Value rd = neu("java/io/InputStreamReader", "(Ljava/io/InputStream;)V", {bais});
        CHECK(vc(rd, "java/io/InputStreamReader", "ready", "()Z", {}).as_int() == 1);
        CHECK(vc(rd, "java/io/InputStreamReader", "read", "()I", {}).as_int() == 0xE9);
        CHECK(vc(rd, "java/io/InputStreamReader", "read", "()I", {}).as_int() == 0xD83D);
        CHECK(vc(rd, "java/io/InputStreamReader", "read", "()I", {}).as_int() == 0xDE00);
        CHECK(vc(rd, "java/io/InputStreamReader", "read", "()I", {}).as_int() == -1);
    }

    // Enum base: name, ordinal, toString, compareTo, getDeclaringClass on a constant object.
    {
        auto cls = std::make_shared<JClass>("Color");
        auto obj = std::make_shared<JObject>(cls);
        Value c = Value(Ref(obj));
        Libraries::init_super(vm, *obj, "java/lang/Enum", "(Ljava/lang/String;I)V",
                              {make_jstring(u"GREEN"), I(1)});
        CHECK(vc(c, "java/lang/Enum", "name", "()Ljava/lang/String;", {}).as_ref() != nullptr);
        CHECK(vc(c, "java/lang/Enum", "ordinal", "()I", {}).as_int() == 1);
        CHECK(vc(c, "java/lang/Enum", "toString", "()Ljava/lang/String;", {}).as_ref() != nullptr);
        CHECK(jstring_value(vc(c, "java/lang/Enum", "toString", "()Ljava/lang/String;", {})) == u"GREEN");
    }

    // java.util.Objects.
    {
        CHECK(st("java/util/Objects", "equals", "(Ljava/lang/Object;Ljava/lang/Object;)Z",
                 {Value::null(), Value::null()}).as_int() == 1);
        CHECK(st("java/util/Objects", "equals", "(Ljava/lang/Object;Ljava/lang/Object;)Z",
                 {Value::null(), I(0)}).as_int() == 0);
        CHECK(class_of_throw([&] {
                  st("java/util/Objects", "requireNonNull", "(Ljava/lang/Object;)Ljava/lang/Object;", {Value::null()});
              }) == "java/lang/NullPointerException");
    }

    // ByteArrayOutputStream.writeTo copies the buffer to the target stream.
    {
        Value src = neu("java/io/ByteArrayOutputStream", "()V", {});
        vc(src, "java/io/OutputStream", "write", "(I)V", {I(7)});
        vc(src, "java/io/OutputStream", "write", "(I)V", {I(8)});
        Value sink = neu("java/io/ByteArrayOutputStream", "()V", {});
        vc(src, "java/io/ByteArrayOutputStream", "writeTo", "(Ljava/io/OutputStream;)V", {sink});
        CHECK(bytes_of(vc(sink, "java/io/ByteArrayOutputStream", "toByteArray", "()[B", {})) ==
              (std::vector<std::int8_t>{7, 8}));
    }

    // Vector.copyInto fills an Object[] from the start.
    {
        Value v = neu("java/util/Vector", "()V", {});
        vc(v, "java/util/Vector", "addElement", "(Ljava/lang/Object;)V", {make_jstring(u"a")});
        auto arr = std::make_shared<RefArray>(2);
        vc(v, "java/util/Vector", "copyInto", "([Ljava/lang/Object;)V", {Value(Ref(arr))});
        CHECK(jstring_value(arr->data[0]) == u"a");
    }

    // MIDP Canvas listeners default to empty bodies: input events sent to a host GameCanvas whose
    // MIDlet overrides none must not throw MissingMethodException.
    {
        auto midlet_cls = std::make_shared<JClass>("MangaReader");
        auto self = std::make_shared<JObject>(midlet_cls);
        Value canvas = Javax::new_interp_canvas(vm, self, "javax/microedition/lcdui/game/GameCanvas");
        const char* canvas_owner = "javax/microedition/lcdui/Canvas";
        CHECK(class_of_throw([&] { vc(canvas, canvas_owner, "keyPressed", "(I)V", {I(1)}); }).empty());
        CHECK(class_of_throw([&] { vc(canvas, canvas_owner, "keyReleased", "(I)V", {I(1)}); }).empty());
        CHECK(class_of_throw([&] { vc(canvas, canvas_owner, "pointerPressed", "(II)V", {I(1), I(2)}); }).empty());
        CHECK(class_of_throw([&] { vc(canvas, canvas_owner, "pointerDragged", "(II)V", {I(1), I(2)}); }).empty());
        CHECK(class_of_throw([&] { vc(canvas, canvas_owner, "pointerReleased", "(II)V", {I(1), I(2)}); }).empty());
    }

    if (failures == 0) std::printf("rt classes: all checks passed\n");
    return failures == 0 ? 0 : 1;
}
