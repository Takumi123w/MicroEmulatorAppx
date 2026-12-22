#include "interp/vm.hpp"

#include <algorithm>
#include <atomic>
#include <condition_variable>
#include <mutex>
#include <optional>
#include <stdexcept>
#include <thread>
#include <unordered_map>

#include "interp/exec.hpp"
#include "interp/host_bridge.hpp"
#include "interp/java_format.hpp"
#include "interp/monitors.hpp"

namespace microemu::interp {

Vm* Vm::current = nullptr;
std::function<void(const std::string&)> Vm::log_sink;
bool Vm::multi_core = true;
thread_local int Vm::monitor_depth = 0;
thread_local bool Vm::suppress_yield = false;

namespace {

int current_thread_id() {
    static std::atomic<int> next{1};
    static thread_local int id = next.fetch_add(1, std::memory_order_relaxed);
    return id;
}

struct GilState {
    std::mutex mutex;
    std::condition_variable cv;
    std::thread::id owner{};
    int depth = 0;
    std::atomic<int> waiting{0};
};

GilState& gil() {
    static GilState g;
    return g;
}

thread_local int gil_depth = 0;

void wait_gil() {
    auto& g = gil();
    std::unique_lock<std::mutex> lock(g.mutex);
    ++g.waiting;
    g.cv.wait(lock, [&] { return g.owner == std::thread::id{}; });
    --g.waiting;
    g.owner = std::this_thread::get_id();
    g.depth = 1;
}

}  // namespace

Vm::Vm(std::shared_ptr<ClassTable> classes) : classes_(std::move(classes)) {
    current = this;
}

Vm::~Vm() {
    if (current == this) current = nullptr;
}

void Vm::log(const std::string& msg) {
    if (log_sink) log_sink(msg + "\n");
}

void Vm::stop_current() {
    if (current) current->set_stopped(true);
}

void Vm::ensure_init(JClass* c) {
    if (!c || c->init_state.load(std::memory_order_acquire) == 2) return;
    const int tid = current_thread_id();
    {
        std::unique_lock<std::mutex> lock(c->init_mutex);
        while (c->init_state.load(std::memory_order_acquire) == 1) {
            if (c->init_thread_id.load(std::memory_order_acquire) == tid) return;
            c->init_cv.wait(lock);
        }
        if (c->init_state.load(std::memory_order_acquire) == 2) return;
        c->init_state.store(1, std::memory_order_release);
        c->init_thread_id.store(tid, std::memory_order_release);
    }
    bool ok = false;
    try {
        if (c->super) ensure_init(c->super.get());
        JMethod* clinit = find_declared(c, "<clinit>", "()V");
        if (clinit) {
            Exec::run(*this, clinit, make_locals(clinit, Value::null(), {}));
        }
        ok = true;
    } catch (...) {
        {
            std::lock_guard<std::mutex> lock(c->init_mutex);
            c->init_thread_id.store(-1, std::memory_order_release);
            c->init_state.store(0, std::memory_order_release);
            c->initialized.store(false, std::memory_order_release);
        }
        c->init_cv.notify_all();
        throw;
    }
    {
        std::lock_guard<std::mutex> lock(c->init_mutex);
        c->init_thread_id.store(-1, std::memory_order_release);
        c->init_state.store(ok ? 2 : 0, std::memory_order_release);
        c->initialized.store(ok, std::memory_order_release);
    }
    c->init_cv.notify_all();
}

void Vm::ensure_init(const std::string& name) {
    ensure_init(classes_->get(name));
}

std::shared_ptr<JObject> Vm::new_object(const std::shared_ptr<JClass>& c) {
    return std::make_shared<JObject>(c);
}

void Vm::replace_ref(std::vector<Value>& stack, std::size_t sp, std::vector<Value>& locals,
                     const Value& old_ref, const Value& new_ref) {
    for (std::size_t i = 0; i < sp && i < stack.size(); ++i) {
        if (stack[i].is_ref() && stack[i].as_ref() == old_ref.as_ref()) stack[i] = new_ref;
    }
    for (auto& v : locals) {
        if (v.is_ref() && v.as_ref() == old_ref.as_ref()) v = new_ref;
    }
}

JMethod* Vm::find_method(JClass* c, const std::string& name, const std::string& desc) {
    if (!c) return nullptr;
    const std::string key = name + desc;
    {
        std::lock_guard<std::mutex> lock(c->cache_mutex);
        auto it = c->method_cache.find(key);
        if (it != c->method_cache.end()) return it->second;
    }
    JMethod* found = nullptr;
    for (JClass* k = c; k && !found; k = k->super.get()) {
        for (const auto& m : k->methods) {
            if (m->code.empty()) continue;
            if (m->name == name && m->desc == desc) { found = m.get(); break; }
        }
    }
    if (!found) {
        for (JClass* k = c; k && !found; k = k->super.get()) {
            for (const auto& iface : k->interfaces) {
                JClass* ic = classes_->get(iface);
                if (!ic) continue;
                JMethod* m = find_method(ic, name, desc);
                if (m && !m->is_static) { found = m; break; }
            }
        }
    }
    {
        std::lock_guard<std::mutex> lock(c->cache_mutex);
        c->method_cache[key] = found;
    }
    return found;
}

JMethod* Vm::find_declared(JClass* c, const std::string& name, const std::string& desc) {
    if (!c) return nullptr;
    for (const auto& m : c->methods) {
        if (m->name == name && m->desc == desc) return m.get();
    }
    return nullptr;
}

std::vector<Value> Vm::make_locals(JMethod* m, const Value& recv, const std::vector<Value>& args) const {
    std::vector<Value> locals(static_cast<std::size_t>(std::max(m->max_locals, 1)));
    std::size_t idx = 0;
    if (!m->is_static && idx < locals.size()) locals[idx++] = recv;
    for (std::size_t i = 0; i < args.size() && idx < locals.size(); ++i) {
        locals[idx++] = args[i];
        if (i < m->params.size() && ClassParser::is_wide_desc(m->params[i]) && idx < locals.size()) {
            ++idx;
        }
    }
    return locals;
}

std::string Vm::resolve_field_owner(const std::string& owner, const std::string& name,
                                    const std::string& desc) const {
    for (JClass* k = classes_->get(owner); k; k = k->super.get()) {
        for (const auto& f : k->inst_fields) {
            if (f.first == name && (desc.empty() || f.second == desc)) return k->name;
        }
    }
    return {};
}

int Vm::resolve_field_slot(const std::string& decl_owner, const std::string& scoped_key) {
    JClass* c = classes_->get(decl_owner);
    if (!c || scoped_key.empty()) return -1;
    c->ensure_field_slots();
    auto it = c->field_slot_map.find(scoped_key);
    return it == c->field_slot_map.end() ? -1 : static_cast<int>(it->second);
}

JClass* Vm::static_owner(JClass* c, const std::string& name,
                         const std::optional<std::string>& desc) const {
    if (desc) {
        const std::string key = field_key(name, *desc);
        for (JClass* k = c; k; k = k->super.get()) {
            if (k->typed_statics.count(key)) return k;
        }
    }
    for (JClass* k = c; k; k = k->super.get()) {
        if (k->statics.count(name)) return k;
    }
    return nullptr;
}

bool Vm::resolve_static_field(const std::string& owner, const std::string& name,
                              const std::string& desc, StaticFieldRef& out) {
    out = {};
    JClass* c = classes_->get(owner);
    if (!c) return false;
    std::optional<std::string> d = desc.empty() ? std::nullopt : std::optional<std::string>(desc);
    ensure_init(c);
    out.fully_init = c->init_state.load(std::memory_order_acquire) == 2;
    out.decl = static_owner(c, name, d);
    if (!out.decl) return false;
    if (d) {
        const std::string tk = field_key(name, *d);
        auto sit = out.decl->static_slot_map.find(tk);
        if (sit != out.decl->static_slot_map.end()) {
            out.key = tk;
            out.is_typed = true;
            out.slot_index = static_cast<int>(sit->second);
            return true;
        }
        if (out.decl->typed_statics.count(tk)) {
            out.key = tk;
            out.is_typed = true;
            return true;
        }
    }
    out.key = name;
    out.is_typed = false;
    return true;
}

Value Vm::get_static(const std::string& owner, const std::string& name,
                     const std::optional<std::string>& desc) {
    JClass* c = classes_->get(owner);
    if (!c) {
        auto v = HostBridge::get_static_field(owner, name);
        if (!v) throw std::runtime_error("MissingFieldException: " + owner + "." + name);
        return *v;
    }
    ensure_init(c);
    JClass* decl = static_owner(c, name, desc);
    if (!decl) throw std::runtime_error("MissingFieldException: " + owner + "." + name);
    if (desc) {
        std::string tk = field_key(name, *desc);
        auto sit = decl->static_slot_map.find(tk);
        if (sit != decl->static_slot_map.end()) return decl->static_slots[sit->second];
        auto it = decl->typed_statics.find(tk);
        if (it != decl->typed_statics.end()) return it->second;
    }
    const std::string prefix = name + ":";
    for (const auto& kv : decl->static_slot_map) {
        if (kv.first.rfind(prefix, 0) == 0) return decl->static_slots[kv.second];
    }
    auto it = decl->statics.find(name);
    if (it != decl->statics.end()) return it->second;
    return Value::null();
}

void Vm::put_static(const std::string& owner, const std::string& name, const Value& v) {
    put_static(owner, name, std::string{}, v);
}

void Vm::put_static(const std::string& owner, const std::string& name, const std::string& desc,
                    const Value& v) {
    JClass* c = classes_->get(owner);
    if (!c) throw std::runtime_error("MissingFieldException: " + owner + "." + name);
    ensure_init(c);
    std::optional<std::string> d = desc.empty() ? std::nullopt : std::optional<std::string>(desc);
    JClass* decl = static_owner(c, name, d);
    if (!decl) throw std::runtime_error("MissingFieldException: " + owner + "." + name);
    if (d) {
        std::string tk = field_key(name, *d);
        auto sit = decl->static_slot_map.find(tk);
        if (sit != decl->static_slot_map.end()) decl->static_slots[sit->second] = v;
        decl->typed_statics[tk] = v;
    }
    decl->statics[name] = v;
}

Value Vm::get_field(Vm* vm, const Value& obj, const std::string& owner, const std::string& name,
                    const std::string& desc) {
    if (obj.is_null()) throw JavaThrow("java/lang/NullPointerException", name);
    auto* jo = dynamic_cast<JObject*>(obj.as_ref().get());
    if (!jo) throw JavaThrow("java/lang/NoSuchFieldError", name);
    std::string decl = vm ? vm->resolve_field_owner(owner.empty() && jo->cls ? jo->cls->name : owner,
                                                    name, desc) : std::string();
    int slot = -1;
    std::string scoped_key, fallback_key = field_key(name, desc);
    if (!decl.empty()) {
        scoped_key = scoped_field_key(decl, name, desc);
        if (vm) slot = vm->resolve_field_slot(decl, scoped_key);
    }
    return jo->get_field(scoped_key, fallback_key, slot, name);
}

void Vm::put_field(Vm* vm, const Value& obj, const std::string& owner, const std::string& name,
                   const std::string& desc, const Value& v) {
    if (obj.is_null()) throw JavaThrow("java/lang/NullPointerException", name);
    auto* jo = dynamic_cast<JObject*>(obj.as_ref().get());
    if (!jo) throw JavaThrow("java/lang/NoSuchFieldError", name);
    std::string decl = vm ? vm->resolve_field_owner(owner.empty() && jo->cls ? jo->cls->name : owner,
                                                    name, desc) : std::string();
    std::string key = decl.empty() ? field_key(name, desc) : scoped_field_key(decl, name, desc);
    int slot = decl.empty() ? -1 : vm->resolve_field_slot(decl, key);
    jo->set_field(key, v, slot);
}

void Vm::enter_gil() {
    if (multi_core) return;
    if (gil_depth++ == 0) wait_gil();
}

void Vm::exit_gil() {
    if (multi_core) return;
    if (--gil_depth == 0) {
        auto& g = gil();
        std::lock_guard<std::mutex> lock(g.mutex);
        g.owner = std::thread::id{};
        g.depth = 0;
        g.cv.notify_one();
    }
}

bool Vm::try_enter_gil(int timeout_ms) {
    if (multi_core) return true;
    if (gil_depth > 0) { ++gil_depth; return true; }
    auto& g = gil();
    std::unique_lock<std::mutex> lock(g.mutex);
    ++g.waiting;
    bool acquired = g.cv.wait_for(lock, std::chrono::milliseconds(timeout_ms),
                                  [&] { return g.owner == std::thread::id{}; });
    --g.waiting;
    if (!acquired) return false;
    g.owner = std::this_thread::get_id();
    g.depth = 1;
    ++gil_depth;
    return true;
}

void Vm::yield_if_waiting() {
    if (multi_core || suppress_yield || gil_depth <= 0 || monitor_depth != 0) return;
    if (gil().waiting.load(std::memory_order_acquire) == 0) return;
    release_gil_while_blocked();
    std::this_thread::yield();
    reacquire_gil_after_blocking();
    gil_depth = 1;
}

void Vm::yield_thread() {
    if (suppress_yield || monitor_depth != 0) return;
    if (!multi_core && gil_depth > 0 && gil().waiting.load(std::memory_order_acquire) > 0) {
        yield_if_waiting();
        return;
    }
    std::this_thread::yield();
}

void Vm::release_gil_while_blocked() {
    if (multi_core || gil_depth <= 0) return;
    auto& g = gil();
    std::lock_guard<std::mutex> lock(g.mutex);
    if (g.owner == std::this_thread::get_id() && g.depth > 0) {
        if (--g.depth == 0) {
            g.owner = std::thread::id{};
            g.cv.notify_one();
        }
    }
}

void Vm::reacquire_gil_after_blocking() {
    if (multi_core || gil_depth <= 0) return;
    wait_gil();
    // wait_gil sets depth = 1; preserve the caller's original GIL nesting depth.
    gil_depth = 1;
}

Value Vm::invoke_method_fast(JMethod* m, const Value& recv, const std::vector<Value>& args) {
    enter_gil();
    try {
        yield_if_waiting();
        return Exec::run(*this, m, make_locals(m, recv, args));
    } catch (...) {
        exit_gil();
        throw;
    }
    exit_gil();
    return Value::null();
}

Value Vm::invoke_static_internal(const std::string& owner, const std::string& name,
                                 const std::string& desc, const std::vector<Value>& args) {
    enter_gil();
    try {
        yield_if_waiting();
        return invoke_static_core(owner, name, desc, args);
    } catch (...) {
        exit_gil();
        throw;
    }
    exit_gil();
    return Value::null();
}

Value Vm::invoke_static_core(const std::string& owner, const std::string& name,
                             const std::string& desc, const std::vector<Value>& args) {
    if (owner == "java/lang/Enum" && name == "valueOf" &&
        desc == "(Ljava/lang/Class;Ljava/lang/String;)Ljava/lang/Enum;") {
        auto* jcls = args.size() > 0 && args[0].is_ref()
                         ? dynamic_cast<JClassObj*>(args[0].as_ref().get()) : nullptr;
        std::u16string ename = args.size() > 1 ? jstring_value(args[1]) : std::u16string();
        if (!jcls) throw JavaThrow("java/lang/NullPointerException", "Enum.valueOf");
        JClass* ec = classes_->get(jcls->name);
        if (ec) {
            auto vals = invoke_static_core(jcls->name, "values", "()[L" + jcls->name + ";", {});
            if (vals.is_ref()) {
                if (auto* arr = dynamic_cast<ArrayObj*>(vals.as_ref().get())) {
                    for (const auto& item : arr->elements) {
                        auto n = invoke_virtual_core(182, item, "java/lang/Enum", "name",
                                                     "()Ljava/lang/String;", {});
                        if (jstring_value(n) == ename) return item;
                    }
                }
            }
        }
        throw JavaThrow("java/lang/IllegalArgumentException",
                        "No enum constant " + jcls->dotted_name() + "." + java_format::to_utf8(ename));
    }
    JClass* c = classes_->get(owner);
    if (c) {
        ensure_init(c);
        JMethod* m = find_method(c, name, desc);
        if (!m) throw std::runtime_error("MissingMethodException: " + owner + "." + name + desc);
        return Exec::run(*this, m, make_locals(m, Value::null(), args));
    }
    return HostBridge::invoke_static(*this, owner, name, desc, args);
}

Value Vm::invoke_static(const std::string& owner, const std::string& name, const std::string& desc,
                        const std::vector<Value>& args) {
    std::vector<Value> normalized = args;
    normalize_args(desc, normalized);
    return invoke_static_internal(owner, name, desc, normalized);
}

std::shared_ptr<JObject> Vm::new_instance(const std::string& cls, const std::string& desc,
                                          const std::vector<Value>& args) {
    JClass* c = classes_->get(cls);
    if (!c) throw std::runtime_error("TypeLoadException: " + cls);
    ensure_init(c);
    auto obj = new_object(classes_->all().at(cls));
    std::vector<Value> normalized = args;
    normalize_args(desc, normalized);
    invoke_virtual_internal(183, Value(obj), cls, "<init>", desc, normalized);
    return obj;
}

Value Vm::invoke_virtual_internal(int op, const Value& recv, const std::string& owner,
                                  const std::string& name, const std::string& desc,
                                  const std::vector<Value>& args) {
    enter_gil();
    try {
        yield_if_waiting();
        return invoke_virtual_core(op, recv, owner, name, desc, args);
    } catch (...) {
        exit_gil();
        throw;
    }
    exit_gil();
    return Value::null();
}

bool Vm::try_invoke_virtual_internal(int timeout_ms, int op, const Value& recv,
                                     const std::string& owner, const std::string& name,
                                     const std::string& desc, const std::vector<Value>& args,
                                     Value& result) {
    if (!try_enter_gil(timeout_ms)) return false;
    try {
        result = invoke_virtual_core(op, recv, owner, name, desc, args);
    } catch (...) {
        exit_gil();
        throw;
    }
    exit_gil();
    return true;
}

Value Vm::invoke_virtual_core(int op, const Value& recv, const std::string& owner,
                              const std::string& name, const std::string& desc,
                              const std::vector<Value>& args) {
    if (recv.is_null()) {
        throw JavaThrow("java/lang/NullPointerException", owner + "." + name);
    }
    if (name == "getClass" && desc == "()Ljava/lang/Class;") {
        const std::string rcn = HostBridge::runtime_class_name(recv);
        JClass* rc = classes_->get(rcn);
        return Value(JClassObj::of(rcn, rc && rc->is_interface));
    }
    if (Monitors::is_monitor_call(name, desc)) {
        return Monitors::call(recv, name, args);
    }
    if (auto* lam = dynamic_cast<JLambda*>(recv.as_ref().get())) {
        if (name == lam->sam_name) {
            std::vector<Value> call_args = lam->captured;
            call_args.insert(call_args.end(), args.begin(), args.end());
            if (!lam->receiver.is_null()) {
                return invoke_virtual_core(182, lam->receiver, lam->target_owner, lam->target_name,
                                           lam->target_desc, call_args);
            }
            return invoke_static_core(lam->target_owner, lam->target_name, lam->target_desc, call_args);
        }
    }
    if (auto* jo = dynamic_cast<JObject*>(recv.as_ref().get())) {
        JClass* start = op == 183 ? classes_->get(owner) : jo->cls.get();
        if (start) {
            JMethod* m = find_method(start, name, desc);
            if (m) return Exec::run(*this, m, make_locals(m, recv, args));
        }
        if (name == "<init>") {
            HostBridge::init_library_super(*this, *jo, owner, desc, args);
            return Value::null();
        }
        return HostBridge::invoke_virtual_on_object(*this, *jo, owner, name, desc, args);
    }
    return HostBridge::invoke_virtual(*this, recv, owner, name, desc, args);
}

bool Vm::is_subclass_name(JClass* c, const std::string& cn) {
    if (!c) return false;
    {
        std::lock_guard<std::mutex> lock(c->cache_mutex);
        auto it = c->subtype_cache.find(cn);
        if (it != c->subtype_cache.end()) return it->second;
    }
    bool found = false;
    for (JClass* k = c; k && !found; k = k->super.get()) {
        if (k->name == cn) { found = true; break; }
        for (const auto& iface : k->interfaces) {
            if (iface == cn) { found = true; break; }
            JClass* ic = classes_->get(iface);
            if (ic && is_subclass_name(ic, cn)) { found = true; break; }
        }
        if (!found && !k->super && k->super_name && HostBridge::library_is_a(*k->super_name, cn)) {
            found = true;
        }
    }
    {
        std::lock_guard<std::mutex> lock(c->cache_mutex);
        c->subtype_cache[cn] = found;
    }
    return found;
}

bool Vm::is_instance(const Value& obj, const std::string& cn) {
    if (cn == "java/lang/Object") return !obj.is_null();
    if (obj.is_null()) return false;
    if (auto* jo = dynamic_cast<JObject*>(obj.as_ref().get())) {
        return is_subclass_name(jo->cls.get(), cn);
    }
    return HostBridge::is_host_instance(obj, cn);
}

int Vm::find_handler(JMethod* m, int at, const Value& ex) {
    if (!m) return -1;
    for (const auto& h : m->handlers) {
        if (at >= h[0] && at < h[1]) {
            if (h[3] == 0 || m->owner) {
                if (h[3] == 0) return h[2];
                const std::string& cn = ClassParser::class_name(m->owner->cp, static_cast<std::size_t>(h[3]));
                if (is_instance(ex, cn)) return h[2];
            }
        }
    }
    return -1;
}

namespace {
Value number_call(Vm* vm, const Value& v, const char* method, const char* desc) {
    auto* jo = v.is_ref() ? dynamic_cast<JObject*>(v.as_ref().get()) : nullptr;
    if (!jo || !vm) return Value::null();
    try {
        return vm->invoke_virtual_internal(182, v, "java/lang/Number", method, desc, {});
    } catch (const JavaThrow&) {
        return Value::null();
    } catch (const std::runtime_error&) {
        return Value::null();
    }
}
}  // namespace

std::int32_t Vm::unbox_int(const Value& v) {
    if (v.is_int()) return v.as_int();
    if (v.is_ref()) {
        if (auto* jo = dynamic_cast<JObject*>(v.as_ref().get())) {
            const std::string& cn = jo->cls ? jo->cls->name : "";
            if (cn == "java/lang/Boolean") {
                auto r = invoke_virtual_internal(182, v, "java/lang/Boolean", "booleanValue", "()Z", {});
                return as_int(r) != 0 ? 1 : 0;
            }
            Value r = cn == "java/lang/Integer"
                          ? invoke_virtual_internal(182, v, "java/lang/Integer", "intValue", "()I", {})
                          : number_call(current, v, "intValue", "()I");
            if (!r.is_null() && r.as_ref() != v.as_ref()) return as_int(r);
        }
    }
    if (v.is_null()) throw JavaThrow("java/lang/NullPointerException", "unboxing null to int");
    return as_int(v);
}

std::int64_t Vm::unbox_long(const Value& v) {
    if (v.is_long()) return v.as_long();
    if (v.is_int()) return v.as_int();
    if (v.is_ref() && dynamic_cast<JObject*>(v.as_ref().get())) {
        Value r = number_call(current, v, "longValue", "()J");
        if (!r.is_null() && r.as_ref() != v.as_ref() && !r.is_int()) return as_long(r);
    }
    return static_cast<std::int64_t>(unbox_int(v));
}

float Vm::unbox_float(const Value& v) {
    if (v.is_float()) return v.as_float();
    if (v.is_double()) return static_cast<float>(v.as_double());
    if (v.is_long()) return static_cast<float>(v.as_long());
    if (v.is_int()) return static_cast<float>(v.as_int());
    if (v.is_ref() && dynamic_cast<JObject*>(v.as_ref().get())) {
        Value r = number_call(current, v, "floatValue", "()F");
        if (!r.is_null() && r.as_ref() != v.as_ref() && !r.is_int()) return as_float(r);
    }
    return static_cast<float>(unbox_double(v));
}

double Vm::unbox_double(const Value& v) {
    if (v.is_double()) return v.as_double();
    if (v.is_float()) return v.as_float();
    if (v.is_long()) return static_cast<double>(v.as_long());
    if (v.is_int()) return v.as_int();
    if (v.is_ref() && dynamic_cast<JObject*>(v.as_ref().get())) {
        Value r = number_call(current, v, "doubleValue", "()D");
        if (!r.is_null() && r.as_ref() != v.as_ref() && !r.is_int()) return as_double(r);
    }
    return static_cast<double>(unbox_int(v));
}

void Vm::normalize_args(const std::string& desc, std::vector<Value>& args) {
    auto close = desc.find(')');
    if (close == std::string::npos) return;
    std::size_t p = 1;
    std::size_t i = 0;
    while (p < close && i < args.size()) {
        char c = desc[p];
        if (c == 'L' || c == '[') {
            if (c == 'L') {
                auto semi = desc.find(';', p);
                if (semi == std::string::npos) break;
                p = semi + 1;
            } else {
                while (p < close && desc[p] == '[') ++p;
                if (p < close && desc[p] == 'L') {
                    auto semi = desc.find(';', p);
                    if (semi == std::string::npos) break;
                    p = semi + 1;
                } else {
                    ++p;
                }
            }
            ++i;
            continue;
        }
        ++p;
        switch (c) {
            case 'I': case 'B': case 'S': case 'C': case 'Z':
                if (!args[i].is_int()) args[i] = Value(unbox_int(args[i]));
                break;
            case 'J':
                if (!args[i].is_long()) args[i] = Value(unbox_long(args[i]));
                break;
            case 'F':
                if (!args[i].is_float()) args[i] = Value(unbox_float(args[i]));
                break;
            case 'D':
                if (!args[i].is_double()) args[i] = Value(unbox_double(args[i]));
                break;
            default: break;
        }
        ++i;
    }
}

}  // namespace microemu::interp
