#include "interp/java_collections.hpp"

#include <algorithm>
#include <optional>

#include "interp/java_throw.hpp"
#include "interp/libraries.hpp"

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
Value to_array_into(const std::vector<Value>& values, const std::vector<Value>& args) {
    if (!args.empty() && args[0].is_ref()) {
        if (auto* dst = dynamic_cast<ArrayObj*>(args[0].as_ref().get())) {
            if (dst->length() >= values.size()) {
                for (std::size_t i = 0; i < values.size(); ++i) dst->elements[i] = values[i];
                if (dst->length() > values.size()) dst->elements[values.size()] = Value::null();
                return args[0];
            }
            auto fresh = std::make_shared<ArrayObj>(dst->component, values.size());
            fresh->elements = values;
            return Value(fresh);
        }
    }
    return array_of(values);
}
void check_list_index(int idx, std::size_t size, bool allow_end = false) {
    std::size_t limit = allow_end ? size + 1 : size;
    if (idx < 0 || static_cast<std::size_t>(idx) >= limit) {
        throw JavaThrow("java/lang/IndexOutOfBoundsException",
                        "Index: " + std::to_string(idx) + ", Size: " + std::to_string(size));
    }
}
bool collect_items(const Value& v, std::vector<Value>& out) {
    if (!v.is_ref()) return false;
    if (auto* l = dynamic_cast<JArrayListObj*>(v.as_ref().get())) { out = l->items; return true; }
    if (auto* vec = dynamic_cast<JVectorObj*>(v.as_ref().get())) { out = vec->items; return true; }
    if (auto* s = dynamic_cast<JHashSetObj*>(v.as_ref().get())) { out = snapshot(s->items); return true; }
    return false;
}
std::u16string join_list(const std::vector<Value>& items) {
    std::u16string out = u"[";
    for (std::size_t i = 0; i < items.size(); ++i) {
        if (i > 0) out += u", ";
        out += Libraries::str(items[i]);
    }
    out += u"]";
    return out;
}
std::u16string join_map(const std::unordered_map<Value, Value, ValueHash, ValueEqual>& entries) {
    std::u16string out = u"{";
    bool first = true;
    for (const auto& kv : entries) {
        if (!first) out += u", ";
        first = false;
        out += Libraries::str(kv.first) + u"=" + Libraries::str(kv.second);
    }
    out += u"}";
    return out;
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
    if (last == static_cast<std::size_t>(-1)) {
        throw JavaThrow("java/lang/IllegalStateException", "next() not called");
    }
    Value removed = items[last];
    items.erase(items.begin() + static_cast<std::ptrdiff_t>(last));
    if (on_remove_) on_remove_(removed);
    --index;
    last = static_cast<std::size_t>(-1);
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
        if (name == "addAll") {
            std::vector<Value> vals;
            if (!args.empty() && collect_items(args[0], vals)) {
                bool changed = false;
                for (const auto& v : vals) changed |= set->items.insert(v).second;
                result = Value(static_cast<std::int32_t>(changed));
                return true;
            }
            return false;
        }
        if (name == "contains") { result = Value(static_cast<std::int32_t>(set->items.count(args.at(0)) != 0)); return true; }
        if (name == "containsAll") {
            std::vector<Value> vals;
            if (!args.empty() && collect_items(args[0], vals)) {
                bool all = true;
                for (const auto& v : vals) if (set->items.count(v) == 0) { all = false; break; }
                result = Value(static_cast<std::int32_t>(all));
                return true;
            }
            return false;
        }
        if (name == "remove") { result = Value(static_cast<std::int32_t>(set->items.erase(args.at(0)) != 0)); return true; }
        if (name == "removeAll") {
            std::vector<Value> vals;
            if (!args.empty() && collect_items(args[0], vals)) {
                bool changed = false;
                for (const auto& v : vals) changed |= (set->items.erase(v) != 0);
                result = Value(static_cast<std::int32_t>(changed));
                return true;
            }
            return false;
        }
        if (name == "retainAll") {
            std::vector<Value> vals;
            if (!args.empty() && collect_items(args[0], vals)) {
                std::unordered_set<Value, ValueHash, ValueEqual> keep(vals.begin(), vals.end());
                bool changed = false;
                for (auto it = set->items.begin(); it != set->items.end();) {
                    if (keep.count(*it) == 0) { it = set->items.erase(it); changed = true; }
                    else ++it;
                }
                result = Value(static_cast<std::int32_t>(changed));
                return true;
            }
            return false;
        }
        if (name == "size") { result = Value(static_cast<std::int32_t>(set->items.size())); return true; }
        if (name == "isEmpty") { result = Value(static_cast<std::int32_t>(set->items.empty())); return true; }
        if (name == "clear") { set->items.clear(); return true; }
        if (name == "iterator") {
            auto self = std::static_pointer_cast<JHashSetObj>(obj);
            result = Value(std::make_shared<JIteratorObj>(
                snapshot(set->items), [self](const Value& v) { self->items.erase(v); }));
            return true;
        }
        if (name == "toArray") { result = to_array_into(snapshot(set->items), args); return true; }
        if (name == "clone") {
            auto copy = std::make_shared<JHashSetObj>();
            copy->items = set->items;
            result = Value(copy);
            return true;
        }
        if (name == "equals") {
            auto* o = (!args.empty() && args[0].is_ref()) ? dynamic_cast<JHashSetObj*>(args[0].as_ref().get()) : nullptr;
            bool eq = o && o->items.size() == set->items.size();
            if (eq) {
                for (const auto& v : set->items) if (o->items.count(v) == 0) { eq = false; break; }
            }
            result = Value(static_cast<std::int32_t>(eq));
            return true;
        }
        if (name == "hashCode") {
            std::int32_t h = 0;
            for (const auto& v : set->items) h += static_cast<std::int32_t>(value_hash(v));
            result = Value(h);
            return true;
        }
        if (name == "toString") {
            result = make_jstring(join_list(snapshot(set->items)));
            return true;
        }
        return false;
    }
    if (auto* list = dynamic_cast<JArrayListObj*>(obj.get())) {
        if (name == "add") {
            if (desc == "(Ljava/lang/Object;)Z" || args.size() == 1) {
                list->items.push_back(args.at(0));
                result = Value(static_cast<std::int32_t>(1));
            } else {
                int idx = as_int(args.at(0));
                check_list_index(idx, list->items.size(), true);
                list->items.insert(list->items.begin() + static_cast<std::ptrdiff_t>(idx), args.at(1));
            }
            return true;
        }
        if (name == "addAll") {
            std::size_t pos = list->items.size();
            const Value& col = args.size() >= 2 ? args.at(1) : args.at(0);
            if (args.size() >= 2) {
                int idx = as_int(args.at(0));
                check_list_index(idx, list->items.size(), true);
                pos = static_cast<std::size_t>(idx);
            }
            std::vector<Value> vals;
            if (!collect_items(col, vals)) return false;
            list->items.insert(list->items.begin() + static_cast<std::ptrdiff_t>(pos), vals.begin(), vals.end());
            result = Value(static_cast<std::int32_t>(!vals.empty()));
            return true;
        }
        if (name == "get") {
            int idx = as_int(args.at(0));
            check_list_index(idx, list->items.size());
            result = list->items[static_cast<std::size_t>(idx)];
            return true;
        }
        if (name == "set") {
            int idx = as_int(args.at(0));
            check_list_index(idx, list->items.size());
            result = list->items[static_cast<std::size_t>(idx)];
            list->items[static_cast<std::size_t>(idx)] = args.at(1);
            return true;
        }
        if (name == "remove") {
            if (!desc.empty() && desc.size() > 1 && desc[1] == 'I') {
                int idx = as_int(args.at(0));
                check_list_index(idx, list->items.size());
                result = list->items[static_cast<std::size_t>(idx)];
                list->items.erase(list->items.begin() + static_cast<std::ptrdiff_t>(idx));
            } else if (args.empty()) {
                // LinkedList.remove() removes and returns the head element.
                if (list->items.empty()) throw JavaThrow("java/util/NoSuchElementException", "empty list");
                result = list->items.front();
                list->items.erase(list->items.begin());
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
        if (name == "removeAll") {
            std::vector<Value> vals;
            if (!args.empty() && collect_items(args[0], vals)) {
                std::unordered_set<Value, ValueHash, ValueEqual> drop(vals.begin(), vals.end());
                std::size_t before = list->items.size();
                list->items.erase(std::remove_if(list->items.begin(), list->items.end(),
                                                 [&](const Value& v) { return drop.count(v) != 0; }),
                                  list->items.end());
                result = Value(static_cast<std::int32_t>(list->items.size() != before));
                return true;
            }
            return false;
        }
        if (name == "retainAll") {
            std::vector<Value> vals;
            if (!args.empty() && collect_items(args[0], vals)) {
                std::unordered_set<Value, ValueHash, ValueEqual> keep(vals.begin(), vals.end());
                std::size_t before = list->items.size();
                list->items.erase(std::remove_if(list->items.begin(), list->items.end(),
                                                 [&](const Value& v) { return keep.count(v) == 0; }),
                                  list->items.end());
                result = Value(static_cast<std::int32_t>(list->items.size() != before));
                return true;
            }
            return false;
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
        if (name == "containsAll") {
            std::vector<Value> vals;
            if (!args.empty() && collect_items(args[0], vals)) {
                bool all = true;
                for (const auto& need : vals) {
                    bool found = false;
                    for (const auto& v : list->items) if (value_equal(v, need)) { found = true; break; }
                    if (!found) { all = false; break; }
                }
                result = Value(static_cast<std::int32_t>(all));
                return true;
            }
            return false;
        }
        if (name == "indexOf") {
            std::int32_t idx = -1;
            for (std::size_t i = 0; i < list->items.size(); ++i) {
                if (value_equal(list->items[i], args.at(0))) { idx = static_cast<std::int32_t>(i); break; }
            }
            result = Value(idx);
            return true;
        }
        if (name == "lastIndexOf") {
            std::int32_t idx = -1;
            for (std::size_t i = list->items.size(); i > 0; --i) {
                if (value_equal(list->items[i - 1], args.at(0))) { idx = static_cast<std::int32_t>(i - 1); break; }
            }
            result = Value(idx);
            return true;
        }
        if (name == "subList" && args.size() >= 2) {
            int from = as_int(args.at(0));
            int to = as_int(args.at(1));
            if (from < 0 || to > static_cast<int>(list->items.size()) || from > to) {
                throw JavaThrow("java/lang/IndexOutOfBoundsException", "subList");
            }
            auto sub = std::make_shared<JArrayListObj>();
            sub->items.assign(list->items.begin() + from, list->items.begin() + to);
            result = Value(sub);
            return true;
        }
        if (name == "addFirst" || name == "push") {
            list->items.insert(list->items.begin(), args.at(0));
            return true;
        }
        if (name == "addLast" || name == "offer") {
            list->items.push_back(args.at(0));
            if (name == "offer") result = Value(static_cast<std::int32_t>(1));
            return true;
        }
        if (name == "getFirst" || name == "element") {
            if (list->items.empty()) throw JavaThrow("java/util/NoSuchElementException", "empty list");
            result = list->items.front();
            return true;
        }
        if (name == "getLast") {
            if (list->items.empty()) throw JavaThrow("java/util/NoSuchElementException", "empty list");
            result = list->items.back();
            return true;
        }
        if (name == "removeFirst" || name == "pop") {
            if (list->items.empty()) throw JavaThrow("java/util/NoSuchElementException", "empty list");
            result = list->items.front();
            list->items.erase(list->items.begin());
            return true;
        }
        if (name == "removeLast") {
            if (list->items.empty()) throw JavaThrow("java/util/NoSuchElementException", "empty list");
            result = list->items.back();
            list->items.pop_back();
            return true;
        }
        if (name == "peek") {
            result = list->items.empty() ? Value::null() : list->items.front();
            return true;
        }
        if (name == "poll") {
            if (list->items.empty()) { result = Value::null(); return true; }
            result = list->items.front();
            list->items.erase(list->items.begin());
            return true;
        }
        if (name == "ensureCapacity" || name == "trimToSize") { return true; }
        if (name == "iterator") {
            auto self = std::static_pointer_cast<JArrayListObj>(obj);
            result = Value(std::make_shared<JIteratorObj>(
                list->items, [self](const Value& v) {
                    for (std::size_t i = 0; i < self->items.size(); ++i) {
                        if (value_equal(self->items[i], v)) {
                            self->items.erase(self->items.begin() + static_cast<std::ptrdiff_t>(i));
                            break;
                        }
                    }
                }));
            return true;
        }
        if (name == "toArray") { result = to_array_into(list->items, args); return true; }
        if (name == "clone") {
            auto copy = std::make_shared<JArrayListObj>();
            copy->items = list->items;
            result = Value(copy);
            return true;
        }
        if (name == "equals") {
            auto* o = (!args.empty() && args[0].is_ref()) ? dynamic_cast<JArrayListObj*>(args[0].as_ref().get()) : nullptr;
            bool eq = o && o->items.size() == list->items.size();
            if (eq) {
                for (std::size_t i = 0; i < list->items.size(); ++i) {
                    if (!value_equal(list->items[i], o->items[i])) { eq = false; break; }
                }
            }
            result = Value(static_cast<std::int32_t>(eq));
            return true;
        }
        if (name == "hashCode") {
            std::int32_t h = 1;
            for (const auto& v : list->items) h = 31 * h + static_cast<std::int32_t>(value_hash(v));
            result = Value(h);
            return true;
        }
        if (name == "toString") {
            result = make_jstring(join_list(list->items));
            return true;
        }
        return false;
    }
    if (auto* map = dynamic_cast<JHashMapObj*>(obj.get())) {
        if (name == "put") {
            auto it = map->entries.find(args.at(0));
            result = it == map->entries.end() ? Value::null() : it->second;
            map->entries[args.at(0)] = args.at(1);
            return true;
        }
        if (name == "putAll" && !args.empty() && args[0].is_ref()) {
            if (auto* other = dynamic_cast<JHashMapObj*>(args[0].as_ref().get())) {
                for (const auto& kv : other->entries) map->entries[kv.first] = kv.second;
                return true;
            }
            if (auto* other = dynamic_cast<JHashtableObj*>(args[0].as_ref().get())) {
                for (const auto& kv : other->pairs()) map->entries[kv.first] = kv.second;
                return true;
            }
            return false;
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
        if (name == "clone") {
            auto copy = std::make_shared<JHashMapObj>();
            copy->entries = map->entries;
            result = Value(copy);
            return true;
        }
        if (name == "equals") {
            auto* o = (!args.empty() && args[0].is_ref()) ? dynamic_cast<JHashMapObj*>(args[0].as_ref().get()) : nullptr;
            bool eq = o && o->entries.size() == map->entries.size();
            if (eq) {
                for (const auto& kv : map->entries) {
                    auto it = o->entries.find(kv.first);
                    if (it == o->entries.end() || !value_equal(kv.second, it->second)) { eq = false; break; }
                }
            }
            result = Value(static_cast<std::int32_t>(eq));
            return true;
        }
        if (name == "hashCode") {
            std::int32_t h = 0;
            for (const auto& kv : map->entries) {
                h += static_cast<std::int32_t>(value_hash(kv.first) ^ value_hash(kv.second));
            }
            result = Value(h);
            return true;
        }
        if (name == "toString") {
            result = make_jstring(join_map(map->entries));
            return true;
        }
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
