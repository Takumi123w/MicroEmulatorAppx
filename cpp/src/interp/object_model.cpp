#include "interp/object_model.hpp"

#include <mutex>
#include <unordered_map>

#include "interp/vm.hpp"

namespace microemu::interp {

JObject::JObject(std::shared_ptr<JClass> c) : cls(std::move(c)) {
    if (cls) {
        cls->ensure_field_slots();
        if (cls->inst_slot_count > 0) field_slots = cls->default_slot_values;
    }
}

std::shared_ptr<ClassObj> ClassObj::of(const std::string& internal_name, bool is_interface) {
    static std::mutex mutex;
    static std::unordered_map<std::string, std::shared_ptr<ClassObj>> interned;
    std::lock_guard<std::mutex> lock(mutex);
    auto it = interned.find(internal_name);
    if (it != interned.end()) return it->second;
    auto obj = std::shared_ptr<ClassObj>(new ClassObj(internal_name, is_interface));
    interned.emplace(internal_name, obj);
    return obj;
}

std::string ClassObj::dotted_name() const {
    std::string s = name;
    for (char& c : s) {
        if (c == '/') c = '.';
    }
    return s;
}

Value JLambda::invoke(Vm& vm, const std::vector<Value>& call_args) const {
    std::vector<Value> all;
    all.reserve(captured.size() + call_args.size());
    all.insert(all.end(), captured.begin(), captured.end());
    all.insert(all.end(), call_args.begin(), call_args.end());

    if (ref_kind == 6) return vm.invoke_static_internal(target_owner, target_name, target_desc, all);
    if (ref_kind == 8) return Value(Ref(vm.new_instance(target_owner, target_desc, all)));
    if (all.empty()) throw std::logic_error("lambda invoked without a receiver");
    Value recv = all.front();
    std::vector<Value> rest(all.begin() + 1, all.end());
    // 7 = invokespecial, 9 = invokeinterface, anything else = invokevirtual.
    const int op = ref_kind == 7 ? 183 : (ref_kind == 9 ? 185 : 182);
    return vm.invoke_virtual_internal(op, recv, target_owner, target_name, target_desc, rest);
}

}  // namespace microemu::interp
