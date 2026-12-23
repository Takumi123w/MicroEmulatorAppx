// Port of uwp-template/Interp/HostBridge.cs: dispatch to host-implemented java.lang, java.util,
// javax.microedition and library exception classes.
#include "interp/host_bridge.hpp"

#include <bit>
#include <cmath>
#include <map>
#include <optional>
#include <stdexcept>

#include "interp/java_collections.hpp"
#include "interp/java_format.hpp"
#include "interp/java_throw.hpp"
#include "interp/java_util.hpp"
#include "interp/javax.hpp"
#include "interp/libraries.hpp"
#include "interp/vm.hpp"
#include "lcdui/displayable.hpp"
#include "lcdui/item.hpp"

namespace microemu::interp {

namespace {

template <typename T>
Ref clone_prim(const Ref& r) {
    if (auto* p = dynamic_cast<PrimArray<T>*>(r.get())) {
        auto c = std::make_shared<PrimArray<T>>(p->data.size());
        c->data = p->data;
        return c;
    }
    return nullptr;
}

// Java array clone(): a shallow copy of a primitive or reference array. Null for other objects
// (and for the generic ArrayObj, which has its own branch).
Ref clone_array(const Ref& r) {
    if (auto c = clone_prim<std::int8_t>(r)) return c;
    if (auto c = clone_prim<std::uint16_t>(r)) return c;
    if (auto c = clone_prim<std::int16_t>(r)) return c;
    if (auto c = clone_prim<std::int32_t>(r)) return c;
    if (auto c = clone_prim<std::int64_t>(r)) return c;
    if (auto c = clone_prim<float>(r)) return c;
    if (auto c = clone_prim<double>(r)) return c;
    if (auto* ra = dynamic_cast<RefArray*>(r.get())) {
        auto c = std::make_shared<RefArray>(ra->data.size());
        c->data = ra->data;
        return c;
    }
    return nullptr;
}

const std::map<std::string, std::string>& throwable_parent() {
    static const std::map<std::string, std::string> m = {
        {"java/lang/Throwable", "java/lang/Object"},
        {"java/lang/Exception", "java/lang/Throwable"},
        {"java/lang/Error", "java/lang/Throwable"},
        {"java/lang/AssertionError", "java/lang/Error"},
        {"java/lang/LinkageError", "java/lang/Error"},
        {"java/lang/NoClassDefFoundError", "java/lang/LinkageError"},
        {"java/lang/ExceptionInInitializerError", "java/lang/LinkageError"},
        {"java/lang/IncompatibleClassChangeError", "java/lang/LinkageError"},
        {"java/lang/NoSuchMethodError", "java/lang/IncompatibleClassChangeError"},
        {"java/lang/NoSuchFieldError", "java/lang/IncompatibleClassChangeError"},
        {"java/lang/AbstractMethodError", "java/lang/IncompatibleClassChangeError"},
        {"java/lang/RuntimeException", "java/lang/Exception"},
        {"java/lang/NullPointerException", "java/lang/RuntimeException"},
        {"java/lang/ArithmeticException", "java/lang/RuntimeException"},
        {"java/lang/ClassCastException", "java/lang/RuntimeException"},
        {"java/lang/IndexOutOfBoundsException", "java/lang/RuntimeException"},
        {"java/lang/ArrayIndexOutOfBoundsException", "java/lang/IndexOutOfBoundsException"},
        {"java/lang/NegativeArraySizeException", "java/lang/RuntimeException"},
        {"java/lang/IllegalArgumentException", "java/lang/RuntimeException"},
        {"java/lang/IllegalStateException", "java/lang/RuntimeException"},
        {"java/lang/UnsupportedOperationException", "java/lang/RuntimeException"},
        {"java/lang/NumberFormatException", "java/lang/IllegalArgumentException"},
        {"java/lang/StringIndexOutOfBoundsException", "java/lang/IndexOutOfBoundsException"},
        {"java/lang/ArrayStoreException", "java/lang/RuntimeException"},
        {"java/lang/IllegalMonitorStateException", "java/lang/RuntimeException"},
        {"java/lang/SecurityException", "java/lang/RuntimeException"},
        {"java/lang/EnumConstantNotPresentException", "java/lang/RuntimeException"},
        {"java/lang/TypeNotPresentException", "java/lang/RuntimeException"},
        {"java/util/ConcurrentModificationException", "java/lang/RuntimeException"},
        {"java/util/NoSuchElementException", "java/lang/RuntimeException"},
        {"java/util/EmptyStackException", "java/lang/RuntimeException"},
        {"java/util/MissingResourceException", "java/lang/RuntimeException"},
        {"java/lang/InterruptedException", "java/lang/Exception"},
        {"java/lang/ClassNotFoundException", "java/lang/Exception"},
        {"java/lang/InstantiationException", "java/lang/Exception"},
        {"java/lang/IllegalAccessException", "java/lang/Exception"},
        {"java/lang/CloneNotSupportedException", "java/lang/Exception"},
        {"java/lang/VirtualMachineError", "java/lang/Error"},
        {"java/lang/OutOfMemoryError", "java/lang/VirtualMachineError"},
        {"java/lang/StackOverflowError", "java/lang/VirtualMachineError"},
        {"java/io/IOException", "java/lang/Exception"},
        {"java/io/EOFException", "java/io/IOException"},
        {"java/io/UTFDataFormatException", "java/io/IOException"},
        {"java/io/UnsupportedEncodingException", "java/io/IOException"},
        {"java/io/FileNotFoundException", "java/io/IOException"},
        {"javax/microedition/io/ConnectionNotFoundException", "java/io/IOException"},
        {"javax/microedition/rms/RecordStoreException", "java/lang/Exception"},
        {"javax/microedition/rms/RecordStoreNotFoundException", "javax/microedition/rms/RecordStoreException"},
        {"javax/microedition/rms/RecordStoreNotOpenException", "javax/microedition/rms/RecordStoreException"},
        {"javax/microedition/rms/RecordStoreFullException", "javax/microedition/rms/RecordStoreException"},
        {"javax/microedition/rms/InvalidRecordIDException", "javax/microedition/rms/RecordStoreException"},
        {"javax/microedition/media/MediaException", "java/lang/Exception"},
    };
    return m;
}

const std::map<std::string, std::string>& javax_parent() {
    static const std::map<std::string, std::string> m = {
        {"javax/microedition/midlet/MIDlet", "java/lang/Object"},
        {"javax/microedition/lcdui/Displayable", "java/lang/Object"},
        {"javax/microedition/lcdui/Canvas", "javax/microedition/lcdui/Displayable"},
        {"javax/microedition/lcdui/game/GameCanvas", "javax/microedition/lcdui/Canvas"},
        {"com/nokia/mid/ui/FullCanvas", "javax/microedition/lcdui/Canvas"},
        {"java/lang/Thread", "java/lang/Object"},
    };
    return m;
}

std::string dotted(const std::string& s) {
    std::string out = s;
    for (char& c : out) if (c == '/') c = '.';
    return out;
}

std::string name_of_host(const Value& v);

Value make_object_method_result(const std::string& key, const Value& recv,
                                const std::vector<Value>& args, bool& handled) {
    handled = true;
    auto identity = [](const Value& v) {
        return static_cast<std::int32_t>(reinterpret_cast<std::uintptr_t>(v.as_ref().get()) & 0x7FFFFFFF);
    };
    if (key == "toString()Ljava/lang/String;") {
        return make_jstring(java_format::from_utf8(dotted(name_of_host(recv)) + "@" +
                                                   [&] {
                                                       char buf[16];
                                                       std::snprintf(buf, sizeof(buf), "%x",
                                                                     static_cast<unsigned>(identity(recv)));
                                                       return std::string(buf);
                                                   }()));
    }
    if (key == "hashCode()I") return Value(identity(recv));
    if (key == "equals(Ljava/lang/Object;)Z") {
        return Value(static_cast<std::int32_t>(!args.empty() && recv.as_ref() == args[0].as_ref()));
    }
    handled = false;
    return Value::null();
}

std::string name_of_host(const Value& v) {
    return v.is_ref() && v.as_ref() ? v.as_ref()->java_class_name() : "java/lang/Object";
}

Value make_filter_host(const std::string& cls, const Value& inner) {
    auto fs = std::make_shared<JFilterStreamObj>(cls, inner);
    auto cast = [fs](const std::type_info& ti) -> void* {
        return ti == typeid(JFilterStreamObj) ? static_cast<void*>(fs.get()) : nullptr;
    };
    return Value(std::make_shared<HostObj>(cls, std::static_pointer_cast<void>(fs), std::move(cast)));
}

Value jthread_host_value(const std::shared_ptr<void>& host, const std::string& runtime_class) {
    if (!host) return Value::null();
    return Value(std::make_shared<HostObj>(runtime_class.empty() ? "java/lang/Thread" : runtime_class, host));
}

bool try_object_method(JObject& jo, const std::string& key, const std::vector<Value>& args,
                       Value& result) {
    if (key == "toString()Ljava/lang/String;") {
        char buf[16];
        std::snprintf(buf, sizeof(buf), "%llx",
                      static_cast<unsigned long long>(reinterpret_cast<std::uintptr_t>(&jo)));
        result = make_jstring(java_format::from_utf8(dotted(jo.cls ? jo.cls->name : "java/lang/Object") +
                                                     "@" + buf));
        return true;
    }
    if (key == "hashCode()I") {
        result = Value(static_cast<std::int32_t>(reinterpret_cast<std::uintptr_t>(&jo) & 0x7FFFFFFF));
        return true;
    }
    if (key == "equals(Ljava/lang/Object;)Z") {
        result = Value(static_cast<std::int32_t>(!args.empty() && args[0].is_ref() &&
                                                 args[0].as_ref() == jo.shared_from_this()));
        return true;
    }
    return false;
}

}  // namespace

bool HostLibrary::is_throwable_name(const std::string& cn) {
    return cn == "java/lang/Throwable" || throwable_parent().count(cn) != 0;
}

bool HostLibrary::library_is_a(const std::string& cn, const std::string& target) {
    for (std::string k = cn; !k.empty();) {
        if (k == target) return true;
        auto it = throwable_parent().find(k);
        if (it == throwable_parent().end()) {
            it = javax_parent().find(k);
            if (it == javax_parent().end()) {
                return k == "java/lang/Object" && target == "java/lang/Object";
            }
        }
        k = it->second;
    }
    return false;
}

std::string HostLibrary::runtime_class_name(const Value& v) {
    if (v.is_null()) return "java/lang/Object";
    if (auto* jo = dynamic_cast<JObject*>(v.as_ref().get())) return jo->cls ? jo->cls->name : "java/lang/Object";
    if (v.as_ref()) return v.as_ref()->java_class_name();
    if (v.is_int()) return "java/lang/Integer";
    if (v.is_long()) return "java/lang/Long";
    if (v.is_float()) return "java/lang/Float";
    if (v.is_double()) return "java/lang/Double";
    return "java/lang/Object";
}

// Library supertypes of a host runtime class (CLDC-visible hierarchy). nullopt when the class is
// not in the table, so callers keep their own rules.
std::optional<bool> runtime_class_is_a(const std::string& runtime_class, const std::string& cn) {
    const std::string& rc = runtime_class;
    if (rc == "java/lang/Integer" || rc == "java/lang/Boolean" || rc == "java/lang/Byte" ||
        rc == "java/lang/Short" || rc == "java/lang/Character") {
        return cn == rc || cn == "java/lang/Number" || cn == "java/lang/Comparable";
    }
    if (rc == "java/lang/Thread") return cn == "java/lang/Thread" || cn == "java/lang/Runnable";
    if (rc == "java/io/PrintStream") {
        return cn == "java/io/PrintStream" || cn == "java/io/OutputStream" || cn == "java/lang/Object";
    }
    if (rc == "java/util/Vector") {
        return cn == "java/util/Vector" || cn == "java/util/List" || cn == "java/util/Collection" ||
               cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
    }
    if (rc == "java/util/Stack") {
        return cn == "java/util/Stack" || cn == "java/util/Vector" || cn == "java/util/List" ||
               cn == "java/util/Collection" || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
    }
    if (rc == "java/util/ArrayList" || rc == "java/util/LinkedList") {
        return cn == rc || cn == "java/util/List" || cn == "java/util/Collection" ||
               cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
    }
    if (rc == "java/util/HashSet") {
        return cn == "java/util/HashSet" || cn == "java/util/Set" || cn == "java/util/Collection" ||
               cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
    }
    if (rc == "java/util/HashMap") {
        return cn == "java/util/HashMap" || cn == "java/util/Map" ||
               cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
    }
    if (rc == "java/util/Hashtable") {
        return cn == "java/util/Hashtable" || cn == "java/util/Dictionary" || cn == "java/util/Map" ||
               cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
    }
    if (rc == "java/util/Properties") {
        return cn == "java/util/Properties" || cn == "java/util/Hashtable" ||
               cn == "java/util/Dictionary" || cn == "java/util/Map";
    }
    if (rc == "java/util/GregorianCalendar" || rc == "java/util/Calendar") {
        return cn == "java/util/GregorianCalendar" || cn == "java/util/Calendar" ||
               cn == "java/lang/Comparable" || cn == "java/lang/Cloneable";
    }
    if (rc == "java/util/Date") {
        return cn == "java/util/Date" || cn == "java/lang/Comparable" || cn == "java/lang/Cloneable";
    }
    if (rc == "java/util/StringTokenizer") return cn == "java/util/StringTokenizer" || cn == "java/util/Enumeration";
    if (rc == "java/util/Timer") return cn == "java/util/Timer";
    if (rc == "java/util/TimerTask") return cn == "java/util/TimerTask" || cn == "java/lang/Runnable";
    if (cn == rc || cn == "java/lang/Object") return true;
    return std::nullopt;
}

bool HostLibrary::is_host_instance(const Value& v, const std::string& cn) {
    if (v.is_null()) return false;
    const auto& obj = v.as_ref();
    (void)dynamic_cast<StringObj*>(obj.get());
    if (dynamic_cast<StringObj*>(obj.get())) {
        return cn == "java/lang/String" || cn == "java/lang/CharSequence" || cn == "java/lang/Comparable";
    }
    if (auto* a = dynamic_cast<ArrayObj*>(obj.get())) {
        if (cn.rfind("[", 0) == 0) {
            if (a->component != 'L') {
                std::string prim(1, a->component);
                return prim == cn;
            }
            return true;
        }
        return cn == "java/lang/Cloneable" || cn == "java/io/Serializable" ||
               (a->component == 'B' && cn == "[Z") || cn == "java/lang/Object";
    }
    if (auto* thr = dynamic_cast<JThrowable*>(obj.get())) return library_is_a(thr->class_name, cn);
    if (auto* jc = dynamic_cast<JClassObj*>(obj.get())) {
        return cn == "java/lang/Class" || cn == "java/io/Serializable" ||
               (jc->name.rfind("[", 0) == 0 && cn == "java/lang/Object");
    }
    if (auto* lam = dynamic_cast<JLambda*>(obj.get())) return cn == "java/lang/Object" || cn == lam->sam_name;
    if (auto* ho0 = dynamic_cast<HostObj*>(obj.get()); !ho0) {
        if (const char* jn = obj->java_class_name(); jn && jn[0] != '\0' && jn[0] != '[') {
            if (cn == jn || cn == "java/lang/Object") return true;
            if (auto r = runtime_class_is_a(jn, cn)) return *r;
        }
    }
    if (auto* ho = dynamic_cast<HostObj*>(obj.get())) {
        if (Javax::is_host_class(ho->runtime_class)) {
            // javax.microedition superclass hierarchy.
            if (cn == "java/lang/Object") return true;
            if (ho->runtime_class == cn) return true;
            if (ho->runtime_class == "javax/microedition/lcdui/GameCanvas") {
                return cn == "javax/microedition/lcdui/Canvas" ||
                       cn == "javax/microedition/lcdui/Displayable";
            }
            if (ho->runtime_class.rfind("javax/microedition/lcdui/", 0) == 0) {
                if (cn == "javax/microedition/lcdui/Displayable" || cn == "javax/microedition/lcdui/Item") {
                    if (auto* d = ho->as<microemu::lcdui::Displayable>()) return d != nullptr;
                    if (auto* it = ho->as<microemu::lcdui::Item>()) return it != nullptr;
                }
            }
            return false;
        }
        if (auto r = runtime_class_is_a(ho->runtime_class, cn)) return *r;
        if (auto* fs = ho->has_cast() ? ho->as<JFilterStreamObj>() : nullptr) {
            if (fs->java_class == "java/io/DataInputStream") return cn == "java/io/InputStream";
            if (fs->java_class == "java/io/DataOutputStream") return cn == "java/io/OutputStream";
            return false;  // InputStreamReader stands alone in CLDC
        }
        if (cn == "java/io/InputStream" || cn == "java/io/OutputStream") {
            return ho->as<JStreamObj>() != nullptr;
        }
        if (cn == "javax/microedition/io/Connection") return ho->as<JConnectionObj>() != nullptr;
    }
    return false;
}

std::optional<Value> HostLibrary::get_static_field(const std::string& owner, const std::string& name) {
    if (Javax::is_host_class(owner)) return Javax::get_static(owner, name);
    return Libraries::get_static_field(owner, name);
}

namespace {
// java.util.Objects (Runtime/src/java/util/Objects.java).
std::optional<Value> objects_static(Vm& vm, const std::string& name, const std::vector<Value>& args) {
    if (name == "equals" && args.size() == 2) {
        const Value& a = args[0];
        const Value& b = args[1];
        if (a.is_null() || b.is_null()) return Value(static_cast<std::int32_t>(a.is_null() && b.is_null() ? 1 : 0));
        if (a.as_ref() == b.as_ref()) return Value(static_cast<std::int32_t>(1));
        const Value r = vm.invoke_virtual_internal(182, a, "java/lang/Object", "equals", "(Ljava/lang/Object;)Z", {b});
        return Value(static_cast<std::int32_t>(r.as_int() != 0 ? 1 : 0));
    }
    if (name == "requireNonNull" && !args.empty()) {
        if (!args[0].is_null()) return args[0];
        std::optional<std::string> msg;
        if (args.size() > 1 && !args[1].is_null()) msg = java_format::to_utf8(Libraries::str(args[1]));
        throw JavaThrow("java/lang/NullPointerException", msg);
    }
    return std::nullopt;
}
}  // namespace

Value HostLibrary::invoke_static(Vm& vm, const std::string& owner, const std::string& name,
                                const std::string& desc, const std::vector<Value>& args) {
    if (Javax::is_host_class(owner)) {
        if (auto r = Javax::invoke_static(vm, owner, name, desc, args)) return *r;
    }
    if (owner == "java/util/Objects") {
        if (auto r = objects_static(vm, name, args)) return *r;
    }
    Value result;
    if (Libraries::try_invoke_static(owner, name, desc, args, result)) return result;
    throw std::runtime_error("MissingMethodException: " + owner + "." + name + desc +
                             " is not supported yet");
}

Value HostLibrary::new_library(Vm& vm, const std::string& cls, const std::string& desc,
                              const std::vector<Value>& args) {
    if (cls.rfind("javax/microedition/lcdui/", 0) == 0) {
        Value v = Javax::new_lcdui(vm, cls, desc, args);
        if (!v.is_null()) return v;
    }
    Value lib = Libraries::new_instance(vm, cls, desc, args);
    if (!lib.is_null()) return lib;
    if (cls == "java/lang/Object") return Value(std::make_shared<Object>());
    if (cls == "java/io/ByteArrayOutputStream") {
        std::size_t cap = 32;
        if (desc == "(I)V" && !args.empty()) {
            int n = as_int(args[0]);
            if (n < 0) throw JavaThrow("java/lang/IllegalArgumentException", "negative capacity");
            cap = static_cast<std::size_t>(n);
        }
        auto st = std::make_shared<JStreamObj>(true);
        st->data.reserve(cap);
        return Value(std::make_shared<HostObj>("java/io/OutputStream", st));
    }
    if (cls == "javax/microedition/m3g/Transform") {
        auto m = std::make_shared<std::array<float, 16>>(std::array<float, 16>{
            1.f, 0.f, 0.f, 0.f,
            0.f, 1.f, 0.f, 0.f,
            0.f, 0.f, 1.f, 0.f,
            0.f, 0.f, 0.f, 1.f
        });
        return Value(std::make_shared<HostObj>("javax/microedition/m3g/Transform", m));
    }
    if (cls == "javax/microedition/m3g/World") {
        return Value(std::make_shared<HostObj>("javax/microedition/m3g/World", std::make_shared<int>(1)));
    }
    if (cls == "javax/microedition/m3g/Group") {
        return Value(std::make_shared<HostObj>("javax/microedition/m3g/Group", std::make_shared<int>(1)));
    }
    if (cls == "javax/microedition/m3g/Background") {
        return Value(std::make_shared<HostObj>("javax/microedition/m3g/Background", std::make_shared<std::uint32_t>(0xFF000000u)));
    }
    if (cls == "javax/microedition/m3g/VertexBuffer") {
        return Value(std::make_shared<HostObj>("javax/microedition/m3g/VertexBuffer", std::make_shared<int>(0)));
    }
    if (cls == "javax/microedition/m3g/Camera") {
        return Value(std::make_shared<HostObj>("javax/microedition/m3g/Camera", std::make_shared<int>(0)));
    }
        if (cls == "java/io/ByteArrayInputStream") {
        std::vector<std::uint8_t> buf;
        if (!args.empty() && args[0].is_ref()) {
            const Ref& ref = args[0].as_ref();
            if (auto* ba = dynamic_cast<ByteArray*>(ref.get())) {
                buf.assign(reinterpret_cast<const std::uint8_t*>(ba->data.data()),
                           reinterpret_cast<const std::uint8_t*>(ba->data.data()) + ba->data.size());
            } else if (auto* ho = dynamic_cast<HostObj*>(ref.get())) {
                if (auto* hba = ho->as<ByteArray>()) {
                    buf.assign(reinterpret_cast<const std::uint8_t*>(hba->data.data()),
                               reinterpret_cast<const std::uint8_t*>(hba->data.data()) + hba->data.size());
                } else if (auto* hst = ho->as<JStreamObj>()) {
                    buf = hst->data;
                }
            } else if (auto* arr = dynamic_cast<ArrayObj*>(ref.get())) {
                buf.reserve(arr->elements.size());
                for (const auto& v : arr->elements) {
                    buf.push_back(static_cast<std::uint8_t>(v.is_int() ? (v.as_int() & 0xFF) : 0));
                }
            }
        }
        // ByteArrayInputStream(byte[], int offset, int length): pos = offset,
        // count = min(offset + length, buf.length), mark = offset.
        std::size_t start = 0;
        std::size_t end = buf.size();
        if (desc == "([BII)V" && args.size() >= 3) {
            const std::int64_t off = as_int(args[1]);
            const std::int64_t len = as_int(args[2]);
            start = static_cast<std::size_t>(std::clamp<std::int64_t>(off, 0, static_cast<std::int64_t>(buf.size())));
            end = static_cast<std::size_t>(std::clamp<std::int64_t>(off + len, static_cast<std::int64_t>(start),
                                                                   static_cast<std::int64_t>(buf.size())));
        }
        auto st = std::make_shared<JStreamObj>(false, std::vector<std::uint8_t>(buf.begin() + static_cast<std::ptrdiff_t>(start),
                                                                              buf.begin() + static_cast<std::ptrdiff_t>(end)));
        st->java_class = "java/io/ByteArrayInputStream";
        return Value(std::make_shared<HostObj>("java/io/ByteArrayInputStream", st));
    }
    if (cls == "java/io/DataInputStream") {
        std::shared_ptr<JStreamObj> st;
        if (!args.empty() && args[0].is_ref()) {
            if (auto jst = std::dynamic_pointer_cast<JStreamObj>(args[0].as_ref())) {
                st = jst;
            } else if (auto* ho = dynamic_cast<HostObj*>(args[0].as_ref().get())) {
                if (auto* hst = ho->as<JStreamObj>()) {
                    st = std::shared_ptr<JStreamObj>(ho->payload, hst);
                } else if (auto* ba = ho->as<ByteArray>()) {
                    std::vector<std::uint8_t> buf(reinterpret_cast<const std::uint8_t*>(ba->data.data()),
                                                  reinterpret_cast<const std::uint8_t*>(ba->data.data()) + ba->data.size());
                    st = std::make_shared<JStreamObj>(false, std::move(buf));
                }
            } else if (auto* ba = dynamic_cast<ByteArray*>(args[0].as_ref().get())) {
                std::vector<std::uint8_t> buf(reinterpret_cast<const std::uint8_t*>(ba->data.data()),
                                              reinterpret_cast<const std::uint8_t*>(ba->data.data()) + ba->data.size());
                st = std::make_shared<JStreamObj>(false, std::move(buf));
            }
        }
        if (!st) {
            return make_filter_host(cls, args.empty() ? Value::null() : args[0]);
        }
        return Value(std::make_shared<HostObj>("java/io/DataInputStream", st));
    }
    if (cls == "java/io/DataOutputStream") {
        // Writes go straight through to the wrapped host stream (the Java class delegates to `out`).
        std::shared_ptr<JStreamObj> st;
        if (!args.empty() && args[0].is_ref()) {
            if (auto jst = std::dynamic_pointer_cast<JStreamObj>(args[0].as_ref())) {
                st = jst;
            } else if (auto* ho = dynamic_cast<HostObj*>(args[0].as_ref().get())) {
                if (auto* hst = ho->as<JStreamObj>()) st = std::shared_ptr<JStreamObj>(ho->payload, hst);
            }
        }
        if (!st) {
            return make_filter_host(cls, args.empty() ? Value::null() : args[0]);
        }
        return Value(std::make_shared<HostObj>("java/io/DataOutputStream", st));
    }
    if (cls == "java/io/InputStreamReader") {
        std::shared_ptr<JStreamObj> st;
        if (!args.empty() && args[0].is_ref()) {
            if (auto jst = std::dynamic_pointer_cast<JStreamObj>(args[0].as_ref())) {
                st = jst;
            } else if (auto* ho = dynamic_cast<HostObj*>(args[0].as_ref().get())) {
                if (auto* hst = ho->as<JStreamObj>()) {
                    st = std::shared_ptr<JStreamObj>(ho->payload, hst);
                } else if (auto* ba = ho->as<ByteArray>()) {
                    std::vector<std::uint8_t> buf(reinterpret_cast<const std::uint8_t*>(ba->data.data()),
                                                  reinterpret_cast<const std::uint8_t*>(ba->data.data()) + ba->data.size());
                    st = std::make_shared<JStreamObj>(false, std::move(buf));
                }
            } else if (auto* ba = dynamic_cast<ByteArray*>(args[0].as_ref().get())) {
                std::vector<std::uint8_t> buf(reinterpret_cast<const std::uint8_t*>(ba->data.data()),
                                              reinterpret_cast<const std::uint8_t*>(ba->data.data()) + ba->data.size());
                st = std::make_shared<JStreamObj>(false, std::move(buf));
            }
        }
        if (!st) {
            return make_filter_host(cls, args.empty() ? Value::null() : args[0]);
        }
        return Value(std::make_shared<HostObj>("java/io/InputStreamReader", st));
    }
    if (cls == "java/lang/StringBuilder" || cls == "java/lang/StringBuffer") {
        auto sb = std::make_shared<JStringBuilderObj>();
        if (!args.empty()) sb->value = Libraries::str(args[0]);
        return Value(sb);
    }
    if (is_throwable_name(cls)) {
        std::optional<std::string> msg;
        Value cause;
        if (desc == "(Ljava/lang/String;)V" && !args.empty()) msg = java_format::to_utf8(jstring_value(args[0]));
        else if (desc == "(Ljava/lang/Throwable;)V" && !args.empty()) {
            cause = args[0];
            msg = java_format::to_utf8(Libraries::str(cause));
        } else if (desc == "(Ljava/lang/String;Ljava/lang/Throwable;)V" && args.size() >= 2) {
            msg = java_format::to_utf8(jstring_value(args[0]));
            cause = args[1];
        }
        return Value(std::make_shared<JThrowable>(cls, msg, cause.is_ref() ? cause.as_ref() : Ref()));
    }
    throw std::runtime_error("library class not supported yet: " + dotted(cls));
}

void HostLibrary::init_library_super(Vm& vm, JObject& obj, const std::string& owner,
                                    const std::string& desc, const std::vector<Value>& args) {
    obj.host_class = owner;
    if (owner == "java/lang/Object") return;
    if (owner == "javax/microedition/lcdui/Canvas" ||
        owner == "javax/microedition/lcdui/game/GameCanvas" ||
        owner == "com/nokia/mid/ui/FullCanvas") {
        auto self = obj.shared_from_this();
        obj.host = Javax::new_interp_canvas(vm, self, owner).as_ref();
        return;
    }
    if (owner.rfind("javax/microedition/lcdui/", 0) == 0) {
        Value host = Javax::new_lcdui(vm, owner, desc, args);
        if (host.is_ref()) {
            obj.host = host.as_ref();
        }
        return;
    }
    if (owner == "javax/microedition/midlet/MIDlet") {
        obj.host = Javax::new_midlet_host().as_ref();
        return;
    }
    Libraries::init_super(vm, obj, owner, desc, args);
    if (obj.host) return;
    if (is_throwable_name(owner)) {
        std::string key = Vm::field_key("detailMessage", "Ljava/lang/String;");
        obj.set_field(key, desc == "(Ljava/lang/String;)V" && !args.empty() ? args[0] : Value::null(), -1);
    }
}

Value HostLibrary::invoke_virtual_on_object(Vm& vm, JObject& obj, const std::string& owner,
                                           const std::string& name, const std::string& desc,
                                           const std::vector<Value>& args) {
    if (obj.host) {
        if (auto ho = std::dynamic_pointer_cast<HostObj>(obj.host)) {
            Value hv(ho);
            Value r;
            bool handled = false;
            Value om = make_object_method_result(name + desc, hv, args, handled);
            if (handled) return om;
            if (auto jr = Javax::invoke_on_host(vm, hv, owner, name, desc, args)) return *jr;
            if (Libraries::try_invoke_virtual(hv, owner, name, desc, args, r)) return r;
            Vm::log("[MissingMethod] recv=HostObj runtime=" + ho->runtime_class +
                     " owner=" + owner + " sig=" + name + desc);
            throw std::runtime_error("MissingMethodException: " + owner + "." + name + desc);
        }
        // Library object the class extends (Thread, TimerTask, ...): dispatch on the object itself.
        Value direct(obj.host);
        Value r;
        if (Libraries::try_invoke_virtual(direct, owner, name, desc, args, r)) return r;
        Value hv = jthread_host_value(obj.host, obj.host_class);
        if (Libraries::try_invoke_virtual(hv, owner, name, desc, args, r)) return r;
        Vm::log("[MissingMethod] recv=JObject(host) host_class=" + obj.host_class +
                 " owner=" + owner + " sig=" + name + desc);
        throw std::runtime_error("MissingMethodException: " + owner + "." + name + desc);
    }
    if (name == "getMessage" && desc == "()Ljava/lang/String;") {
        return obj.get_field(Vm::field_key("detailMessage", "Ljava/lang/String;"), "detailMessage", -1, "");
    }
    if (name == "getLocalizedMessage" && desc == "()Ljava/lang/String;") {
        return obj.get_field(Vm::field_key("detailMessage", "Ljava/lang/String;"), "detailMessage", -1, "");
    }
    if (name == "fillInStackTrace" && desc == "()Ljava/lang/Throwable;") {
        return Value(obj.shared_from_this());
    }
    if (name == "printStackTrace" && desc == "()V") {
        Vm::log(dotted(obj.cls ? obj.cls->name : "java/lang/Throwable"));
        return Value::null();
    }
    Value er;
    if (Libraries::try_invoke_enum(obj, name, args, er)) return er;
    Value r;
    bool handled = false;
    Value om = make_object_method_result(name + desc, Value(obj.shared_from_this()), args, handled);
    if (handled) return om;
    Vm::log("[MissingMethod] recv=JObject cls=" + (obj.cls ? obj.cls->name : "?") +
             " host_class=" + obj.host_class + " owner=" + owner + " sig=" + name + desc);
    throw std::runtime_error("MissingMethodException: " + owner + "." + name + desc +
                             " on " + (obj.cls ? obj.cls->name : "?"));
}

// Object methods on a primitive value. The VM keeps a boxed Integer/Long/Float/Double as the raw
// primitive, so these answer as java.lang.Integer etc. do (hashCode, equals, toString, compareTo and
// the xxxValue conversions).
bool boxed_primitive_call(const Value& recv, const std::string& name, const std::string& desc,
                          const std::vector<Value>& a, Value& result) {
    const std::string sig = name + desc;
    auto text = [](std::string s) { return make_jstring(java_format::from_utf8(s)); };
    auto cmp = [](auto x, auto y) -> std::int32_t { return x < y ? -1 : (x > y ? 1 : 0); };
    if (recv.is_int()) {
        const std::int32_t v = recv.as_int();
        if (sig == "hashCode()I") { result = Value(v); return true; }
        if (sig == "equals(Ljava/lang/Object;)Z") { result = Value(static_cast<std::int32_t>(!a.empty() && a[0].is_int() && a[0].as_int() == v)); return true; }
        if (sig == "toString()Ljava/lang/String;") { result = text(std::to_string(v)); return true; }
        if (sig == "compareTo(Ljava/lang/Object;)I") { result = Value(cmp(v, as_int(a.at(0)))); return true; }
        if (sig == "intValue()I") { result = Value(v); return true; }
        if (sig == "longValue()J") { result = Value(static_cast<std::int64_t>(v)); return true; }
        if (sig == "doubleValue()D") { result = Value(static_cast<double>(v)); return true; }
        if (sig == "floatValue()F") { result = Value(static_cast<float>(v)); return true; }
        return false;
    }
    if (recv.is_long()) {
        const std::int64_t v = recv.as_long();
        if (sig == "hashCode()I") {
            result = Value(static_cast<std::int32_t>(static_cast<std::uint64_t>(v) ^ (static_cast<std::uint64_t>(v) >> 32)));
            return true;
        }
        if (sig == "equals(Ljava/lang/Object;)Z") { result = Value(static_cast<std::int32_t>(!a.empty() && a[0].is_long() && a[0].as_long() == v)); return true; }
        if (sig == "toString()Ljava/lang/String;") { result = text(std::to_string(v)); return true; }
        if (sig == "compareTo(Ljava/lang/Object;)I") { result = Value(cmp(v, as_long(a.at(0)))); return true; }
        if (sig == "intValue()I") { result = Value(static_cast<std::int32_t>(v)); return true; }
        if (sig == "longValue()J") { result = Value(v); return true; }
        if (sig == "doubleValue()D") { result = Value(static_cast<double>(v)); return true; }
        if (sig == "floatValue()F") { result = Value(static_cast<float>(v)); return true; }
        return false;
    }
    if (recv.is_double()) {
        const double v = recv.as_double();
        // Double.doubleToLongBits: NaN has one canonical bit pattern.
        const std::uint64_t bits = std::isnan(v) ? 0x7ff8000000000000ULL : std::bit_cast<std::uint64_t>(v);
        if (sig == "hashCode()I") { result = Value(static_cast<std::int32_t>(bits ^ (bits >> 32))); return true; }
        if (sig == "equals(Ljava/lang/Object;)Z") {
            const bool same = !a.empty() && a[0].is_double() &&
                              (std::isnan(v) ? std::isnan(a[0].as_double()) : (std::bit_cast<std::uint64_t>(a[0].as_double()) == bits));
            result = Value(static_cast<std::int32_t>(same));
            return true;
        }
        if (sig == "toString()Ljava/lang/String;") { result = text(java_format::to_string(v)); return true; }
        if (sig == "compareTo(Ljava/lang/Object;)I") {
            const double o = as_double(a.at(0));
            if (v < o) { result = Value(-1); return true; }
            if (v > o) { result = Value(1); return true; }
            const std::uint64_t ob = std::isnan(o) ? 0x7ff8000000000000ULL : std::bit_cast<std::uint64_t>(o);
            result = Value(bits == ob ? 0 : (bits < ob ? -1 : 1));
            return true;
        }
        if (sig == "doubleValue()D") { result = Value(v); return true; }
        if (sig == "floatValue()F") { result = Value(static_cast<float>(v)); return true; }
        if (sig == "intValue()I") { result = Value(static_cast<std::int32_t>(v)); return true; }
        if (sig == "longValue()J") { result = Value(static_cast<std::int64_t>(v)); return true; }
        return false;
    }
    if (recv.is_float()) {
        const float v = recv.as_float();
        const std::uint32_t bits = std::isnan(v) ? 0x7fc00000u : std::bit_cast<std::uint32_t>(v);
        if (sig == "hashCode()I") { result = Value(static_cast<std::int32_t>(bits)); return true; }
        if (sig == "equals(Ljava/lang/Object;)Z") {
            const bool same = !a.empty() && a[0].is_float() &&
                              (std::isnan(v) ? std::isnan(a[0].as_float()) : (std::bit_cast<std::uint32_t>(a[0].as_float()) == bits));
            result = Value(static_cast<std::int32_t>(same));
            return true;
        }
        if (sig == "toString()Ljava/lang/String;") { result = text(java_format::to_string_float(v)); return true; }
        if (sig == "floatValue()F") { result = Value(v); return true; }
        if (sig == "doubleValue()D") { result = Value(static_cast<double>(v)); return true; }
        if (sig == "intValue()I") { result = Value(static_cast<std::int32_t>(v)); return true; }
        if (sig == "longValue()J") { result = Value(static_cast<std::int64_t>(v)); return true; }
        return false;
    }
    return false;
}

Value HostLibrary::invoke_virtual(Vm& vm, const Value& recv, const std::string& owner,
                                 const std::string& name, const std::string& desc,
                                 const std::vector<Value>& args) {
    if (recv.is_null()) throw JavaThrow("java/lang/NullPointerException", owner + "." + name);
    if (!recv.is_ref()) {
        Value prim;
        if (boxed_primitive_call(recv, name, desc, args, prim)) return prim;
        throw std::runtime_error("MissingMethodException: " + owner + "." + name + desc);
    }
    const std::string sig = name + desc;
    std::shared_ptr<JClassObj> cls_holder;
    JClassObj* cls = dynamic_cast<JClassObj*>(recv.as_ref().get());
    if (!cls) {
        if (auto* co = dynamic_cast<ClassObj*>(recv.as_ref().get())) {
            cls_holder = JClassObj::of(co->name, co->is_interface);
            cls = cls_holder.get();
        }
    }
    if (cls) {
        if (sig == "getName()Ljava/lang/String;") return make_jstring(java_format::from_utf8(cls->dotted_name()));
        if (sig == "toString()Ljava/lang/String;") {
            auto jc = vm.class_table().get(cls->name);
            bool is_if = cls->is_interface || (jc && jc->is_interface);
            return make_jstring(java_format::from_utf8(std::string(is_if ? "interface " : "class ") + cls->dotted_name()));
        }
        if (sig == "hashCode()I") return Value(java_format::string_hash(java_format::from_utf8(cls->dotted_name())));
        if (sig == "equals(Ljava/lang/Object;)Z") {
            std::string other_name;
            bool has_other = false;
            if (!args.empty() && args[0].is_ref() && args[0].as_ref()) {
                if (auto* o = dynamic_cast<JClassObj*>(args[0].as_ref().get())) { other_name = o->name; has_other = true; }
                else if (auto* o2 = dynamic_cast<ClassObj*>(args[0].as_ref().get())) { other_name = o2->name; has_other = true; }
            }
            return Value(static_cast<std::int32_t>((has_other && other_name == cls->name) || recv.as_ref() == args[0].as_ref()));
        }
        if (sig == "getSimpleName()Ljava/lang/String;") {
            std::string dn = cls->dotted_name();
            auto dot = dn.rfind('.');
            return make_jstring(java_format::from_utf8(dot == std::string::npos ? dn : dn.substr(dot + 1)));
        }
        if (sig == "getResourceAsStream(Ljava/lang/String;)Ljava/io/InputStream;") {
            std::string rn = java_format::to_utf8(jstring_value(args.at(0)));
            const auto& loader = Javax::resource_loader();
            if (loader) {
                if (!rn.empty() && rn[0] != '/') {
                    auto slash = cls->name.rfind('/');
                    if (slash != std::string::npos) {
                        std::string pkg_rn = "/" + cls->name.substr(0, slash + 1) + rn;
                        if (auto bytes = loader(pkg_rn)) {
                            return Value(std::make_shared<HostObj>("java/io/InputStream",
                                                                   std::make_shared<JStreamObj>(false, std::move(*bytes))));
                        }
                    }
                }
                if (auto bytes = loader(rn)) {
                    return Value(std::make_shared<HostObj>("java/io/InputStream",
                                                           std::make_shared<JStreamObj>(false, std::move(*bytes))));
                }
            }
            return Value::null();
        }
        if (sig == "isInterface()Z") {
            auto jc = vm.class_table().get(cls->name);
            return Value(static_cast<std::int32_t>(cls->is_interface || (jc && jc->is_interface)));
        }
        if (sig == "isArray()Z") return Value(static_cast<std::int32_t>(!cls->name.empty() && cls->name[0] == '['));
        if (sig == "isInstance(Ljava/lang/Object;)Z") {
            return Value(static_cast<std::int32_t>(!args.empty() && vm.is_instance(args[0], cls->name)));
        }
        if (sig == "getSuperclass()Ljava/lang/Class;") {
            auto jc = vm.class_table().get(cls->name);
            if (cls->is_interface || (jc && jc->is_interface) || cls->name == "java/lang/Object") return Value::null();
            if (jc && jc->super_name) return Value(JClassObj::of(*jc->super_name));
            auto it = throwable_parent().find(cls->name);
            if (it == throwable_parent().end()) it = javax_parent().find(cls->name);
            return Value(JClassObj::of(it == throwable_parent().end() ? "java/lang/Object" : it->second));
        }
        if (sig == "isAssignableFrom(Ljava/lang/Class;)Z") {
            std::string other_name;
            bool has_other = false;
            if (!args.empty() && args[0].is_ref() && args[0].as_ref()) {
                if (auto* o = dynamic_cast<JClassObj*>(args[0].as_ref().get())) { other_name = o->name; has_other = true; }
                else if (auto* o2 = dynamic_cast<ClassObj*>(args[0].as_ref().get())) { other_name = o2->name; has_other = true; }
            }
            if (!has_other) throw JavaThrow("java/lang/NullPointerException", "isAssignableFrom");
            if (cls->name == "java/lang/Object" || other_name == cls->name) return Value(static_cast<std::int32_t>(1));
            auto oc = vm.class_table().get(other_name);
            return Value(static_cast<std::int32_t>(oc ? vm.is_subclass_name(*oc, cls->name)
                                                      : library_is_a(other_name, cls->name)));
        }
        if (sig == "newInstance()Ljava/lang/Object;") {
            auto jc = vm.class_table().get(cls->name);
            if (jc) return Value(vm.new_instance(cls->name, "()V", {}));
            return new_library(vm, cls->name, "()V", {});
        }
        throw std::runtime_error("MissingMethodException: java/lang/Class." + sig);
    }
    if (auto* s = dynamic_cast<StringObj*>(recv.as_ref().get())) {
        Value r;
        if (Libraries::try_string(s->value, name, desc, args, r)) return r;
        throw std::runtime_error("MissingMethodException: String." + sig);
    }
    if (sig == "clone()Ljava/lang/Object;") {
        if (auto c = clone_array(recv.as_ref())) return Value(c);
    }
    if (auto* arr = dynamic_cast<ArrayObj*>(recv.as_ref().get())) {
        (void)arr;
        if (sig == "clone()Ljava/lang/Object;") {
            auto copy = std::make_shared<ArrayObj>(arr->component, arr->length());
            copy->elements = arr->elements;
            return Value(copy);
        }
        Value r;
        bool handled = false;
        Value om = make_object_method_result(sig, recv, args, handled);
        if (handled) return om;
    }
    if (auto* thr = dynamic_cast<JThrowable*>(recv.as_ref().get())) {
        if (name == "getMessage" || name == "getLocalizedMessage") {
            return thr->message ? make_jstring(java_format::from_utf8(*thr->message)) : Value::null();
        }
        if (name == "getCause") return thr->cause ? Value(thr->cause) : Value();
        if (name == "initCause") { thr->cause = args.at(0).is_ref() ? args.at(0).as_ref() : Ref(); return recv; }
        if (name == "toString") {
            return make_jstring(java_format::from_utf8(dotted(thr->class_name) +
                                                       (thr->message ? ": " + *thr->message : "")));
        }
        if (name == "printStackTrace") {
            Vm::log(dotted(thr->class_name) + (thr->message ? ": " + *thr->message : ""));
            return Value::null();
        }
        if (name == "fillInStackTrace") return recv;
        throw std::runtime_error("MissingMethodException: " + thr->class_name + "." + sig);
    }
    if (auto* lam = dynamic_cast<JLambda*>(recv.as_ref().get())) {
        (void)lam;
        Value r;
        bool handled = false;
        Value om = make_object_method_result(sig, recv, args, handled);
        if (handled) return om;
    }
    if (auto* ho = dynamic_cast<HostObj*>(recv.as_ref().get())) {
        if (auto* fs = ho->has_cast() ? ho->as<JFilterStreamObj>() : nullptr) {
            Value r;
            if (Libraries::try_invoke_filter_stream(vm, std::shared_ptr<JFilterStreamObj>(ho->payload, fs),
                                                    name, desc, args, r)) {
                return r;
            }
        }
        if (ho->runtime_class == "java/io/InputStreamReader") {
            if (auto* st = ho->as<JStreamObj>()) {
                Value r;
                if (Libraries::try_invoke_reader(std::shared_ptr<JStreamObj>(ho->payload, st), name, args, r)) {
                    return r;
                }
            }
        }
        if (ho->runtime_class == "java/io/DataOutputStream") {
            if (auto* st = ho->as<JStreamObj>()) {
                if (name == "size" && desc == "()I") {
                    return Value(static_cast<std::int32_t>(ho->written));
                }
                auto target = std::shared_ptr<JStreamObj>(ho->payload, st);
                const std::size_t before = target->data.size();
                Value r;
                if (Libraries::try_invoke_virtual(Value(target), owner, name, desc, args, r)) {
                    ho->written += target->data.size() - before;
                    return r;
                }
            }
        }
        if (ho->runtime_class == "java/io/DataInputStream" ||
            ho->runtime_class == "java/io/ByteArrayInputStream" ||
            ho->runtime_class == "java/io/ByteArrayOutputStream") {
            if (auto* st = ho->as<JStreamObj>()) {
                Value r;
                if (Libraries::try_invoke_virtual(Value(std::shared_ptr<JStreamObj>(ho->payload, st)),
                                                  owner, name, desc, args, r)) {
                    return r;
                }
            }
        }
        // ByteArrayOutputStream.writeTo(out): out.write(buf, 0, count) on the target, whatever it is.
        if (name == "writeTo" && desc == "(Ljava/io/OutputStream;)V" && !args.empty()) {
            if (auto* src = ho->as<JStreamObj>(); src && src->is_output) {
                if (args[0].is_null()) throw JavaThrow("java/lang/NullPointerException", std::nullopt);
                auto buf = std::make_shared<ByteArray>(src->data.size());
                for (std::size_t i = 0; i < src->data.size(); ++i) {
                    buf->data[i] = static_cast<std::int8_t>(src->data[i]);
                }
                vm.invoke_virtual_internal(182, args[0], "java/io/OutputStream", "write", "([BII)V",
                                           {Value(Ref(buf)), Value(static_cast<std::int32_t>(0)),
                                            Value(static_cast<std::int32_t>(src->data.size()))});
                return Value();
            }
        }
        if (Javax::is_host_class(ho->runtime_class)) {
            if (auto jr = Javax::invoke_on_host(vm, recv, owner, name, desc, args)) return *jr;
        }
        Value r;
        if (Libraries::try_invoke_virtual(recv, owner, name, desc, args, r)) return r;
        Value om;
        bool handled = false;
        om = make_object_method_result(sig, recv, args, handled);
        if (handled) return om;
    }
    // Other library objects (StringBuilder, collections, ...) are dispatched by Libraries.
    {
        Value r;
        if (Libraries::try_invoke_virtual(recv, owner, name, desc, args, r)) return r;
    }
    // java.lang.Object methods (identity equals/hashCode, toString) for plain host-side objects.
    {
        bool handled = false;
        Value om = make_object_method_result(sig, recv, args, handled);
        if (handled) return om;
    }
    const char* rtype = recv.as_ref() ? typeid(*recv.as_ref()).name() : "null";
    std::string rinfo = rtype;
    if (auto* jo = dynamic_cast<JObject*>(recv.as_ref().get())) {
        rinfo += " cls=" + (jo->cls ? jo->cls->name : "?") + " host_class=" + jo->host_class;
    } else if (auto* ho = dynamic_cast<HostObj*>(recv.as_ref().get())) {
        rinfo += " runtime=" + ho->runtime_class;
    }
    Vm::log("[MissingMethod] recv=" + rinfo + " owner=" + owner + " sig=" + sig);
    throw std::runtime_error("MissingMethodException: " + owner + "." + name + desc);
}

}  // namespace microemu::interp

namespace microemu::interp {

Value LibraryHost::new_library(Vm& vm, const std::string& cls, const std::string& desc, const std::vector<Value>& args) {
    return HostLibrary::new_library(vm, cls, desc, args);
}

Value LibraryHost::invoke_static(Vm& vm, const std::string& owner, const std::string& name, const std::string& desc,
                                 const std::vector<Value>& args) {
    return HostLibrary::invoke_static(vm, owner, name, desc, args);
}

Value LibraryHost::invoke_virtual(Vm& vm, const Value& recv, const std::string& owner, const std::string& name,
                                  const std::string& desc, const std::vector<Value>& args) {
    return HostLibrary::invoke_virtual(vm, recv, owner, name, desc, args);
}

Value LibraryHost::invoke_virtual_on_object(Vm& vm, JObject& recv, const std::string& owner, const std::string& name,
                                            const std::string& desc, const std::vector<Value>& args) {
    return HostLibrary::invoke_virtual_on_object(vm, recv, owner, name, desc, args);
}

void LibraryHost::init_library_super(Vm& vm, JObject& recv, const std::string& owner, const std::string& desc,
                                     const std::vector<Value>& args) {
    HostLibrary::init_library_super(vm, recv, owner, desc, args);
}

Value LibraryHost::get_static_field(Vm& vm, const std::string& owner, const std::string& name) {
    (void)vm;
    auto v = HostLibrary::get_static_field(owner, name);
    if (!v) throw JavaThrow("java/lang/NoSuchFieldError", name);
    return *v;
}

bool LibraryHost::is_host_instance(const Value& o, const std::string& cn) {
    return HostLibrary::is_host_instance(o, cn);
}

std::string LibraryHost::runtime_class_name(const Value& o) {
    return HostLibrary::runtime_class_name(o);
}

bool LibraryHost::library_is_a(const std::string& lib, const std::string& cn) {
    return HostLibrary::library_is_a(lib, cn);
}

}  // namespace microemu::interp
