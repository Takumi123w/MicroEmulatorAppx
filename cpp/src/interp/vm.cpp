#include "interp/vm.hpp"

#include <algorithm>

#include "interp/exec.hpp"
#include "interp/monitors.hpp"

namespace microemu::interp {
namespace {

const char* kNoSuchField = "java/lang/NoSuchFieldError";
const char* kNoSuchMethod = "java/lang/NoSuchMethodError";

std::string field_key(const std::string& name, const std::string& desc) {
    return name + ":" + desc;
}

std::string scoped_field_key(const std::string& owner, const std::string& name, const std::string& desc) {
    return owner + "." + name + ":" + desc;
}

// First key of a map that starts with "name:" (the C# FindKey prefix search).
template <typename Map>
const typename Map::key_type* find_key_prefix(const Map& map, const std::string& name) {
    const std::string prefix = name + ":";
    for (const auto& kv : map) {
        if (kv.first.compare(0, prefix.size(), prefix) == 0) return &kv.first;
    }
    return nullptr;
}

// Checks an array value against a JVM array descriptor such as "[I" or "[Ljava/lang/String;".
bool array_is_instance(const Value& o, const std::string& cn) {
    if (!o.is_ref()) return false;
    const Object* obj = o.as_ref().get();
    switch (cn.size() >= 2 ? cn[1] : '\0') {
        case 'I': return dynamic_cast<const IntArray*>(obj) != nullptr;
        case 'B':
        case 'Z': return dynamic_cast<const ByteArray*>(obj) != nullptr;
        case 'C': return dynamic_cast<const CharArray*>(obj) != nullptr;
        case 'S': return dynamic_cast<const ShortArray*>(obj) != nullptr;
        case 'J': return dynamic_cast<const LongArray*>(obj) != nullptr;
        case 'F': return dynamic_cast<const FloatArray*>(obj) != nullptr;
        case 'D': return dynamic_cast<const DoubleArray*>(obj) != nullptr;
        case 'L':
        case '[': return dynamic_cast<const RefArray*>(obj) != nullptr;
        default: return false;
    }
}

}  // namespace

void ClassTable::add(std::shared_ptr<JClass> c) {
    classes_[c->name] = std::move(c);
}

std::shared_ptr<JClass> ClassTable::get(const std::string& name) const {
    auto it = classes_.find(name);
    return it == classes_.end() ? nullptr : it->second;
}

void ClassTable::link() {
    for (auto& kv : classes_) {
        JClass& c = *kv.second;
        if (c.super_name && !c.super) c.super = get(*c.super_name);
    }
}

Vm* Vm::current = nullptr;
std::function<void(const std::string&)> Vm::log_sink;
bool Vm::suppress_yield = false;

void Vm::log(const std::string& msg) {
    if (log_sink) log_sink(msg);
}

std::string Vm::field_key(const std::string& name, const std::string& desc) {
    return microemu::interp::field_key(name, desc);
}

Vm::Vm(ClassTable& classes, HostBridge& host) : classes_(classes), host_(host), previous_current_(current) {
    current = this;
}

Vm::~Vm() {
    if (current == this) current = previous_current_;
}

Value Vm::invoke_static(const std::string& owner, const std::string& name, const std::string& desc,
                        const std::vector<Value>& args) {
    return invoke_static_internal(owner, name, desc, args);
}

Value Vm::invoke_static_internal(const std::string& owner, const std::string& name, const std::string& desc,
                                 const std::vector<Value>& args) {
    if (stopped_) throw VmStoppedException();
    if (owner == "java/lang/Enum" && name == "valueOf" &&
        desc == "(Ljava/lang/Class;Ljava/lang/String;)Ljava/lang/Enum;") {
        auto* jcls = args.size() > 0 && args[0].is_ref() ? dynamic_cast<ClassObj*>(args[0].as_ref().get()) : nullptr;
        auto* ename = args.size() > 1 && args[1].is_ref() ? dynamic_cast<StringObj*>(args[1].as_ref().get()) : nullptr;
        if (!jcls || !ename) throw JavaThrow("java/lang/NullPointerException", std::string("Enum.valueOf"));
        if (classes_.get(jcls->name)) {
            const Value vals = invoke_static_internal(jcls->name, "values", "()[L" + jcls->name + ";", {});
            if (auto* arr = dynamic_cast<RefArray*>(vals.is_ref() ? vals.as_ref().get() : nullptr)) {
                for (const Value& item : arr->data) {
                    if (item.is_null()) continue;
                    const Value nm = invoke_virtual_internal(182, item, "java/lang/Enum", "name", "()Ljava/lang/String;", {});
                    auto* s = nm.is_ref() ? dynamic_cast<StringObj*>(nm.as_ref().get()) : nullptr;
                    if (s && s->value == ename->value) return item;
                }
            }
        }
        std::string dotted = jcls->dotted_name();
        std::string msg = "No enum constant " + dotted + ".";
        for (char16_t c : ename->value) msg.push_back(c < 0x80 ? static_cast<char>(c) : '?');
        throw JavaThrow("java/lang/IllegalArgumentException", msg);
    }
    auto c = classes_.get(owner);
    if (c) {
        ensure_init(c);
        JMethod* m = find_method(*c, name, desc);
        if (!m) throw JavaThrow(kNoSuchMethod, owner + "." + name + desc);
        return run(*this, *m, make_locals(*m, nullptr, args));
    }
    return host_.invoke_static(*this, owner, name, desc, args);
}

std::shared_ptr<JObject> Vm::new_instance(const std::string& class_name, const std::string& desc,
                                          const std::vector<Value>& args) {
    auto c = classes_.get(class_name);
    if (!c) throw JavaThrow("java/lang/ClassNotFoundException", class_name);
    ensure_init(c);
    auto obj = std::make_shared<JObject>(c);
    invoke_virtual_internal(183, Value(Ref(obj)), class_name, "<init>", desc, args);
    return obj;
}

void Vm::ensure_init(const std::shared_ptr<JClass>& c) {
    // Single-threaded: a class is initialised once; re-entrant requests during <clinit> return at once.
    if (c->init_state.load() != 0) return;
    c->init_state.store(1);
    try {
        if (c->super) ensure_init(c->super);
        if (JMethod* clinit = find_declared(*c, "<clinit>", "()V")) {
            run(*this, *clinit, make_locals(*clinit, nullptr, {}));
        }
    } catch (...) {
        c->init_state.store(0);
        throw;
    }
    c->init_state.store(2);
    c->initialized.store(true);
}

JMethod* Vm::find_method(JClass& c, const std::string& name, const std::string& desc) {
    const std::string key = name + desc;
    auto cached = c.method_cache.find(key);
    if (cached != c.method_cache.end()) return cached->second;

    JMethod* found = nullptr;
    for (JClass* k = &c; k != nullptr && found == nullptr; k = k->super.get()) {
        for (auto& m : k->methods) {
            if (!m->code.empty() && m->name == name && m->desc == desc) {
                found = m.get();
                break;
            }
        }
    }
    if (found == nullptr) {
        for (JClass* k = &c; k != nullptr && found == nullptr; k = k->super.get()) {
            for (const std::string& iname : k->interfaces) {
                auto ic = classes_.get(iname);
                if (!ic) continue;
                JMethod* m = find_method(*ic, name, desc);
                if (m != nullptr && !m->is_static) {
                    found = m;
                    break;
                }
            }
        }
    }
    c.method_cache[key] = found;
    return found;
}

JMethod* Vm::find_declared(JClass& c, const std::string& name, const std::string& desc) {
    for (auto& m : c.methods) {
        if (m->name == name && m->desc == desc) return m.get();
    }
    return nullptr;
}

std::string Vm::resolve_field_owner(const std::string& owner, const std::string& name, const std::string& desc) {
    auto c = owner.empty() ? nullptr : classes_.get(owner);
    for (JClass* k = c.get(); k != nullptr; k = k->super.get()) {
        for (const auto& f : k->inst_fields) {
            if (f.first == name && (desc.empty() || f.second == desc)) return k->name;
        }
    }
    return std::string();
}

int Vm::resolve_field_slot(const std::string& decl_owner, const std::string& scoped_key) {
    if (decl_owner.empty() || scoped_key.empty()) return -1;
    auto c = classes_.get(decl_owner);
    if (!c) return -1;
    c->ensure_field_slots();
    auto it = c->field_slot_map.find(scoped_key);
    return it == c->field_slot_map.end() ? -1 : static_cast<int>(it->second);
}

Value Vm::get_field(const Value& recv, const std::string& owner, const std::string& name, const std::string& desc) {
    if (recv.is_null()) throw JavaThrow("java/lang/NullPointerException", name);
    auto* jo = recv.is_ref() ? dynamic_cast<JObject*>(recv.as_ref().get()) : nullptr;
    if (!jo) throw JavaThrow(kNoSuchField, name);

    const std::string start = owner.empty() && jo->cls ? jo->cls->name : owner;
    const std::string decl = resolve_field_owner(start, name, desc);
    static const std::map<std::string, std::size_t> kNoSlots;
    const auto& slot_map = jo->cls ? jo->cls->field_slot_map : kNoSlots;
    const bool have_slots = !jo->field_slots.empty() && jo->cls && jo->cls->field_slots_ready();

    if (!decl.empty()) {
        const std::string skey = scoped_field_key(decl, name, desc);
        auto si = slot_map.find(skey);
        if (have_slots && si != slot_map.end()) return jo->field_slots[si->second];
        auto fi = jo->fields.find(skey);
        if (fi != jo->fields.end()) return fi->second;
    }
    if (have_slots) {
        if (const std::string* sm = find_key_prefix(slot_map, name)) {
            auto si = slot_map.find(*sm);
            if (si != slot_map.end()) return jo->field_slots[si->second];
        }
    }
    std::string key;
    if (desc.empty()) {
        const std::string* found = find_key_prefix(jo->fields, name);
        key = found ? *found : field_key(name, "");
    } else {
        key = field_key(name, desc);
    }
    auto fi = jo->fields.find(key);
    return fi != jo->fields.end() ? fi->second : Value();
}

void Vm::put_field(const Value& recv, const std::string& owner, const std::string& name, const std::string& desc,
                   const Value& v) {
    if (recv.is_null()) throw JavaThrow("java/lang/NullPointerException", name);
    auto* jo = recv.is_ref() ? dynamic_cast<JObject*>(recv.as_ref().get()) : nullptr;
    if (!jo) throw JavaThrow(kNoSuchField, name);

    const std::string start = owner.empty() && jo->cls ? jo->cls->name : owner;
    const std::string decl = resolve_field_owner(start, name, desc);
    auto set_field = [&](const std::string& key) {
        if (!jo->field_slots.empty() && jo->cls && jo->cls->field_slots_ready()) {
            auto si = jo->cls->field_slot_map.find(key);
            if (si != jo->cls->field_slot_map.end()) {
                jo->field_slots[si->second] = v;
                return;
            }
        }
        jo->fields[key] = v;
    };
    if (!decl.empty()) {
        set_field(scoped_field_key(decl, name, desc));
        return;
    }
    if (desc.empty()) {
        const std::string* found = find_key_prefix(jo->fields, name);
        set_field(found ? *found : field_key(name, ""));
    } else {
        set_field(field_key(name, desc));
    }
}

namespace {

// Declaring class of a static field (C# StaticOwner): typed match first, then by simple name.
JClass* static_owner(JClass* c, const std::string& name, const std::string& desc) {
    if (!desc.empty()) {
        const std::string key = field_key(name, desc);
        for (JClass* k = c; k != nullptr; k = k->super.get()) {
            if (k->typed_statics.count(key)) return k;
        }
    }
    for (JClass* k = c; k != nullptr; k = k->super.get()) {
        if (k->statics.count(name)) return k;
    }
    return nullptr;
}

}  // namespace

Value Vm::get_static(const std::string& owner, const std::string& name, const std::string& desc) {
    auto c = classes_.get(owner);
    if (!c) return host_.get_static_field(*this, owner, name);
    ensure_init(c);
    JClass* decl = static_owner(c.get(), name, desc);
    if (!decl) throw JavaThrow(kNoSuchField, owner + "." + name);
    std::lock_guard<std::mutex> lock(decl->statics_mutex);
    if (!desc.empty()) {
        const std::string tk = field_key(name, desc);
        auto si = decl->static_slot_map.find(tk);
        if (si != decl->static_slot_map.end()) return decl->static_slots[si->second];
        auto ti = decl->typed_statics.find(tk);
        if (ti != decl->typed_statics.end()) return ti->second;
    }
    if (!decl->static_slots.empty()) {
        if (const std::string* sk = find_key_prefix(decl->static_slot_map, name)) {
            auto si = decl->static_slot_map.find(*sk);
            if (si != decl->static_slot_map.end()) return decl->static_slots[si->second];
        }
    }
    auto sv = decl->statics.find(name);
    if (sv == decl->statics.end()) throw JavaThrow(kNoSuchField, owner + "." + name);
    return sv->second;
}

void Vm::put_static(const std::string& owner, const std::string& name, const std::string& desc, const Value& v) {
    auto c = classes_.get(owner);
    if (!c) throw JavaThrow(kNoSuchField, owner + "." + name);
    ensure_init(c);
    JClass* decl = static_owner(c.get(), name, desc);
    if (!decl) throw JavaThrow(kNoSuchField, owner + "." + name);
    std::lock_guard<std::mutex> lock(decl->statics_mutex);
    if (!desc.empty()) {
        const std::string tk = field_key(name, desc);
        auto si = decl->static_slot_map.find(tk);
        if (si != decl->static_slot_map.end()) decl->static_slots[si->second] = v;
        decl->typed_statics[tk] = v;
    }
    decl->statics[name] = v;
}

bool Vm::is_instance(const Value& o, const std::string& cn) {
    if (cn == "java/lang/Object") return true;
    if (o.is_null()) return false;
    if (auto* jo = dynamic_cast<JObject*>(o.as_ref().get())) return jo->cls && is_subclass_name(*jo->cls, cn);
    if (!cn.empty() && cn[0] == '[') return array_is_instance(o, cn);
    return host_.is_host_instance(o, cn);
}

bool Vm::is_subclass_name(JClass& c, const std::string& cn) {
    auto cached = c.subtype_cache.find(cn);
    if (cached != c.subtype_cache.end()) return cached->second;
    bool found = false;
    for (JClass* k = &c; k != nullptr && !found; k = k->super.get()) {
        if (k->name == cn) {
            found = true;
            break;
        }
        for (const std::string& i : k->interfaces) {
            if (i == cn) {
                found = true;
                break;
            }
            auto ic = classes_.get(i);
            if (ic && is_subclass_name(*ic, cn)) {
                found = true;
                break;
            }
        }
        // A library superclass at the top of the chain (for example RuntimeException).
        if (!found && k->super == nullptr && k->super_name && host_.library_is_a(*k->super_name, cn)) found = true;
    }
    c.subtype_cache[cn] = found;
    return found;
}

Value Vm::invoke_virtual_internal(int op, const Value& recv, const std::string& owner, const std::string& name,
                                  const std::string& desc, const std::vector<Value>& args) {
    if (stopped_) throw VmStoppedException();
    if (recv.is_null()) throw JavaThrow("java/lang/NullPointerException", owner + "." + name);
    // getClass() and wait/notify/notifyAll are final in java.lang.Object.
    if (name == "getClass" && desc == "()Ljava/lang/Class;") {
        const std::string rcn = host_.runtime_class_name(recv);
        auto rc = classes_.get(rcn);
        return Value(Ref(ClassObj::of(rcn, rc && rc->is_interface)));
    }
    if (Monitors::is_monitor_call(name, desc)) return Monitors::call(recv.as_ref(), name, args);

    const Object* target = recv.is_ref() ? recv.as_ref().get() : nullptr;
    if (const auto* lam = dynamic_cast<const JLambda*>(target)) {
        if (name == lam->sam_name) return lam->invoke(*this, args);
    }
    if (auto* jo = dynamic_cast<JObject*>(const_cast<Object*>(target))) {
        // invokespecial starts the lookup at the named owner, otherwise at the runtime class.
        std::shared_ptr<JClass> start = op == 183 ? classes_.get(owner) : jo->cls;
        if (start) {
            if (JMethod* m = find_method(*start, name, desc)) return run(*this, *m, make_locals(*m, &recv, args));
        }
        if (name == "<init>") {
            host_.init_library_super(*this, *jo, owner, desc, args);
            return Value();
        }
        return host_.invoke_virtual_on_object(*this, *jo, owner, name, desc, args);
    }
    return host_.invoke_virtual(*this, recv, owner, name, desc, args);
}

int Vm::find_handler(const JMethod& m, int at, const Ref& ex) {
    for (const auto& h : m.handlers) {
        if (at >= h[0] && at < h[1]) {
            if (h[3] == 0 || is_instance(Value(ex), ClassParser::class_name(m.owner->cp, static_cast<std::size_t>(h[3]))))
                return h[2];
        }
    }
    return -1;
}

void Vm::replace_ref(std::vector<Value>& stack, std::size_t sp, std::vector<Value>& locals, const Ref& old_ref,
                     const Ref& new_ref) {
    auto swap_in = [&](Value& v) {
        if (v.is_ref() && v.as_ref() == old_ref) v = Value(new_ref);
    };
    for (std::size_t i = 0; i < sp && i < stack.size(); ++i) swap_in(stack[i]);
    for (Value& v : locals) swap_in(v);
}

std::vector<Value> make_locals(const JMethod& m, const Value* recv, const std::vector<Value>& args) {
    std::vector<Value> locals(static_cast<std::size_t>(std::max(m.max_locals, 1)));
    std::size_t idx = 0;
    auto put = [&](const Value& v, std::size_t at) {
        if (at >= locals.size()) locals.resize(at + 1);
        locals[at] = v;
    };
    if (!m.is_static) {
        put(recv ? *recv : Value(), idx);
        idx += 1;
    }
    for (std::size_t i = 0; i < args.size(); ++i) {
        put(args[i], idx);
        idx += (i < m.params.size() && ClassParser::is_wide_desc(m.params[i])) ? 2 : 1;
    }
    return locals;
}

}  // namespace microemu::interp
