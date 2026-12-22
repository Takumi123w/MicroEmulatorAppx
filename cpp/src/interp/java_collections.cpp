#include "interp/java_collections.hpp"

#include <optional>

#include "interp/java_throw.hpp"

namespace microemu::interp {

namespace {
std::vector<Value> snapshot(const std::unordered_set<Value, ValueHash, ValueEqual>& s) {
    return std::vector<Value>(s.begin(), s.end());
}
std::vector<Value> keys_of(const std::unordered_map<Value, Value, ValueHash, ValueEqual>& m) {
    std::vector<Value> out;
    out.reserve(m.size());
    for (const auto& kv : m) out.push_back(kv.first);
    return out;
}
std::vector<Value> values_of(const std::unordered_map<Value, Value, ValueHash, ValueEqual>& m) {
    std::vector<Value> out;
    out.reserve(m.size());
    for (const auto& kv : m) out.push_back(kv.second);
    return out;
}
Value array_of(std::vector<Value> values) {
    auto arr = std::make_shared<ArrayObj>('L', values.size());
    arr->elements = std::move(values);
    return Value(arr);
}
}  // namespace

Value JIteratorObj::next() {
    if (index >= items.size()) {
        throw JavaThrow("java/util/NoSuchElementException", "no more elements");
    }
    last = index;
    return items[index++];
}

void JIteratorObj::remove() {
    if (last != static_cast<std::size_t>(-1)) {
        items.erase(items.begin() + static_cast<std::ptrdiff_t>(last));
        --index;
        last = static_cast<std::size_t>(-1);
    }
}

Value JEnumerationObj::next_element() {
    if (index >= items.size()) {
        throw JavaThrow("java/util/NoSuchElementException", "no more elements");
    }
    return items[index++];
}

Value JThreadLocalObj::get() const {
    static thread_local std::unordered_map<const JThreadLocalObj*, Value> values;
    auto it = values.find(this);
    return it == values.end() ? Value::null() : it->second;
}

void JThreadLocalObj::set(Value v) {
    static thread_local std::unordered_map<const JThreadLocalObj*, Value> values;
    values[this] = std::move(v);
}

void JThreadLocalObj::remove() {
    static thread_local std::unordered_map<const JThreadLocalObj*, Value> values;
    values.erase(this);
}

Value JavaCollections::new_instance(const std::string& cls, const std::vector<Value>&) {
    if (cls == "java/util/HashSet" || cls == "java/util/LinkedHashSet" || cls == "java/util/TreeSet") {
        return Value(std::make_shared<JHashSetObj>());
    }
    if (cls == "java/util/ArrayList" || cls == "java/util/LinkedList") {
        return Value(std::make_shared<JArrayListObj>());
    }
    if (cls == "java/util/HashMap" || cls == "java/util/LinkedHashMap" ||
        cls == "java/util/TreeMap" || cls == "java/util/WeakHashMap") {
        return Value(std::make_shared<JHashMapObj>());
    }
    if (cls == "java/util/ThreadLocal") {
        return Value(std::make_shared<JThreadLocalObj>());
    }
    return Value::null();
}

bool JavaCollections::try_invoke(const Value& recv, const std::string& name, const std::string& desc,
                                 const std::vector<Value>& args, Value& result) {
    result = Value::null();
    if (!recv.is_ref()) return false;
    const auto& obj = recv.as_ref();

    if (auto* set = dynamic_cast<JHashSetObj*>(obj.get())) {
        if (name == "add") { result = Value(static_cast<std::int32_t>(set->items.insert(args.at(0)).second)); return true; }
        if (name == "contains") { result = Value(static_cast<std::int32_t>(set->items.count(args.at(0)) != 0)); return true; }
        if (name == "remove") { result = Value(static_cast<std::int32_t>(set->items.erase(args.at(0)) != 0)); return true; }
        if (name == "size") { result = Value(static_cast<std::int32_t>(set->items.size())); return true; }
        if (name == "isEmpty") { result = Value(static_cast<std::int32_t>(set->items.empty())); return true; }
        if (name == "clear") { set->items.clear(); return true; }
        if (name == "iterator") { result = Value(std::make_shared<JIteratorObj>(snapshot(set->items))); return true; }
        if (name == "toArray") { result = array_of(snapshot(set->items)); return true; }
        return false;
    }
    if (auto* list = dynamic_cast<JArrayListObj*>(obj.get())) {
        if (name == "add") {
            if (desc == "(Ljava/lang/Object;)Z" || args.size() == 1) {
                list->items.push_back(args.at(0));
                result = Value(static_cast<std::int32_t>(1));
            } else {
                auto idx = static_cast<std::size_t>(as_int(args.at(0)));
                if (idx > list->items.size()) idx = list->items.size();
                list->items.insert(list->items.begin() + static_cast<std::ptrdiff_t>(idx), args.at(1));
            }
            return true;
        }
        if (name == "get") { result = list->items.at(static_cast<std::size_t>(as_int(args.at(0)))); return true; }
        if (name == "set") {
            auto idx = static_cast<std::size_t>(as_int(args.at(0)));
            result = list->items.at(idx);
            list->items[idx] = args.at(1);
            return true;
        }
        if (name == "remove") {
            if (!desc.empty() && desc[1] == 'I') {
                auto idx = static_cast<std::size_t>(as_int(args.at(0)));
                result = list->items.at(idx);
                list->items.erase(list->items.begin() + static_cast<std::ptrdiff_t>(idx));
            } else {
                for (std::size_t i = 0; i < list->items.size(); ++i) {
                    if (value_equal(list->items[i], args.at(0))) {
                        result = Value(static_cast<std::int32_t>(1));
                        list->items.erase(list->items.begin() + static_cast<std::ptrdiff_t>(i));
                        return true;
                    }
                }
                result = Value(static_cast<std::int32_t>(0));
            }
            return true;
        }
        if (name == "size") { result = Value(static_cast<std::int32_t>(list->items.size())); return true; }
        if (name == "isEmpty") { result = Value(static_cast<std::int32_t>(list->items.empty())); return true; }
        if (name == "clear") { list->items.clear(); return true; }
        if (name == "contains") {
            for (const auto& v : list->items) {
                if (value_equal(v, args.at(0))) { result = Value(static_cast<std::int32_t>(1)); return true; }
            }
            result = Value(static_cast<std::int32_t>(0));
            return true;
        }
        if (name == "indexOf") {
            std::int32_t idx = -1;
            for (std::size_t i = 0; i < list->items.size(); ++i) {
                if (value_equal(list->items[i], args.at(0))) { idx = static_cast<std::int32_t>(i); break; }
            }
            result = Value(idx);
            return true;
        }
        if (name == "iterator") { result = Value(std::make_shared<JIteratorObj>(list->items)); return true; }
        if (name == "toArray") { result = array_of(list->items); return true; }
        return false;
    }
    if (auto* map = dynamic_cast<JHashMapObj*>(obj.get())) {
        if (name == "put") {
            auto it = map->entries.find(args.at(0));
            result = it == map->entries.end() ? Value::null() : it->second;
            map->entries[args.at(0)] = args.at(1);
            return true;
        }
        if (name == "get") {
            auto it = map->entries.find(args.at(0));
            result = it == map->entries.end() ? Value::null() : it->second;
            return true;
        }
        if (name == "containsKey") { result = Value(static_cast<std::int32_t>(map->entries.count(args.at(0)) != 0)); return true; }
        if (name == "containsValue") {
            for (const auto& kv : map->entries) {
                if (value_equal(kv.second, args.at(0))) { result = Value(static_cast<std::int32_t>(1)); return true; }
            }
            result = Value(static_cast<std::int32_t>(0));
            return true;
        }
        if (name == "remove") {
            auto it = map->entries.find(args.at(0));
            result = it == map->entries.end() ? Value::null() : it->second;
            if (it != map->entries.end()) map->entries.erase(it);
            return true;
        }
        if (name == "size") { result = Value(static_cast<std::int32_t>(map->entries.size())); return true; }
        if (name == "isEmpty") { result = Value(static_cast<std::int32_t>(map->entries.empty())); return true; }
        if (name == "clear") { map->entries.clear(); return true; }
        if (name == "keySet") {
            auto set = std::make_shared<JHashSetObj>();
            for (const auto& kv : map->entries) set->items.insert(kv.first);
            result = Value(set);
            return true;
        }
        if (name == "values") {
            auto list = std::make_shared<JArrayListObj>();
            list->items = values_of(map->entries);
            result = Value(list);
            return true;
        }
        if (name == "iterator") { result = Value(std::make_shared<JIteratorObj>(keys_of(map->entries))); return true; }
        return false;
    }
    if (auto* it = dynamic_cast<JIteratorObj*>(obj.get())) {
        if (name == "hasNext") { result = Value(static_cast<std::int32_t>(it->index < it->items.size())); return true; }
        if (name == "next") { result = it->next(); return true; }
        if (name == "remove") { it->remove(); return true; }
        return false;
    }
    if (auto* en = dynamic_cast<JEnumerationObj*>(obj.get())) {
        if (name == "hasMoreElements") { result = Value(static_cast<std::int32_t>(en->has_more_elements())); return true; }
        if (name == "nextElement") { result = en->next_element(); return true; }
        return false;
    }
    if (auto* tl = dynamic_cast<JThreadLocalObj*>(obj.get())) {
        if (name == "get") { result = tl->get(); return true; }
        if (name == "set") { tl->set(args.at(0)); return true; }
        if (name == "remove") { tl->remove(); return true; }
        return false;
    }
    return false;
}

}  // namespace microemu::interp
