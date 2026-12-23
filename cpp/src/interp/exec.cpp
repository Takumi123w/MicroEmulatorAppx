#include "interp/exec.hpp"

#include <cmath>
#include <cstring>
#include <limits>
#include <string>

#include "interp/class_model.hpp"
#include "interp/java_format.hpp"
#include "interp/java_throw.hpp"
#include "interp/monitors.hpp"
#include "interp/object_model.hpp"
#include "interp/runtime_objects.hpp"
#include "interp/vm.hpp"

namespace microemu::interp {
namespace {

constexpr std::int32_t kIntMin = std::numeric_limits<std::int32_t>::min();
constexpr std::int64_t kLongMin = std::numeric_limits<std::int64_t>::min();

[[noreturn]] void throw_npe(const std::string& what) {
    throw JavaThrow("java/lang/NullPointerException", what);
}

[[noreturn]] void throw_cce(const std::string& what) {
    throw JavaThrow("java/lang/ClassCastException", what);
}

// Lenient numeric reads, as the C# Slots.Int / Vm.AsInt: host code can hand over a different numeric kind.
std::int32_t to_i32(const Value& v) {
    if (v.is_int()) return v.as_int();
    if (v.is_long()) return static_cast<std::int32_t>(static_cast<std::uint32_t>(v.as_long()));
    if (v.is_float()) return java_d2i(v.as_float());
    if (v.is_double()) return java_d2i(v.as_double());
    if (v.is_null()) throw_npe("unboxing null to int");
    throw_cce("expected int");
}

std::int64_t to_i64(const Value& v) {
    if (v.is_long()) return v.as_long();
    if (v.is_int()) return v.as_int();
    if (v.is_float()) return java_d2l(v.as_float());
    if (v.is_double()) return java_d2l(v.as_double());
    if (v.is_null()) throw_npe("unboxing null to long");
    throw_cce("expected long");
}

float to_f32(const Value& v) {
    if (v.is_float()) return v.as_float();
    if (v.is_double()) return static_cast<float>(v.as_double());
    if (v.is_int()) return static_cast<float>(v.as_int());
    if (v.is_long()) return static_cast<float>(v.as_long());
    if (v.is_null()) throw_npe("unboxing null to float");
    throw_cce("expected float");
}

double to_f64(const Value& v) {
    if (v.is_double()) return v.as_double();
    if (v.is_float()) return static_cast<double>(v.as_float());
    if (v.is_int()) return static_cast<double>(v.as_int());
    if (v.is_long()) return static_cast<double>(v.as_long());
    if (v.is_null()) throw_npe("unboxing null to double");
    throw_cce("expected double");
}

// Typed array access with Java's null and bounds checks.
template <typename A>
A& array_as(const Value& v) {
    if (v.is_null()) throw_npe("array");
    if (!v.is_ref()) throw_cce("expected array");
    auto* a = dynamic_cast<A*>(v.as_ref().get());
    if (a == nullptr) throw_cce("array type");
    return *a;
}

template <typename A>
void check_index(const A& arr, std::int32_t i) {
    const auto n = static_cast<std::int64_t>(arr.data.size());
    if (i < 0 || static_cast<std::int64_t>(i) >= n) {
        throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException",
                        "Index " + std::to_string(i) + " out of bounds for length " + std::to_string(n));
    }
}

std::int32_t wrap_add(std::int32_t a, std::int32_t b) {
    return static_cast<std::int32_t>(static_cast<std::uint32_t>(a) + static_cast<std::uint32_t>(b));
}
std::int32_t wrap_sub(std::int32_t a, std::int32_t b) {
    return static_cast<std::int32_t>(static_cast<std::uint32_t>(a) - static_cast<std::uint32_t>(b));
}
std::int32_t wrap_mul(std::int32_t a, std::int32_t b) {
    return static_cast<std::int32_t>(static_cast<std::uint32_t>(a) * static_cast<std::uint32_t>(b));
}
std::int64_t wrap_add64(std::int64_t a, std::int64_t b) {
    return static_cast<std::int64_t>(static_cast<std::uint64_t>(a) + static_cast<std::uint64_t>(b));
}
std::int64_t wrap_sub64(std::int64_t a, std::int64_t b) {
    return static_cast<std::int64_t>(static_cast<std::uint64_t>(a) - static_cast<std::uint64_t>(b));
}
std::int64_t wrap_mul64(std::int64_t a, std::int64_t b) {
    return static_cast<std::int64_t>(static_cast<std::uint64_t>(a) * static_cast<std::uint64_t>(b));
}

// Java integer division and remainder: division by zero throws, MIN / -1 wraps, MIN % -1 is 0.
std::int32_t idiv(std::int32_t a, std::int32_t b) {
    if (b == 0) throw JavaThrow("java/lang/ArithmeticException", std::string("/ by zero"));
    if (a == kIntMin && b == -1) return kIntMin;
    return a / b;
}
std::int32_t irem(std::int32_t a, std::int32_t b) {
    if (b == 0) throw JavaThrow("java/lang/ArithmeticException", std::string("/ by zero"));
    if (b == -1) return 0;
    return a % b;
}
std::int64_t ldiv(std::int64_t a, std::int64_t b) {
    if (b == 0) throw JavaThrow("java/lang/ArithmeticException", std::string("/ by zero"));
    if (a == kLongMin && b == -1) return kLongMin;
    return a / b;
}
std::int64_t lrem(std::int64_t a, std::int64_t b) {
    if (b == 0) throw JavaThrow("java/lang/ArithmeticException", std::string("/ by zero"));
    if (b == -1) return 0;
    return a % b;
}

// Java shift counts are masked to 5 bits (int) or 6 bits (long).
std::int32_t ishl(std::int32_t a, std::int32_t s) {
    return static_cast<std::int32_t>(static_cast<std::uint32_t>(a) << (s & 31));
}
std::int32_t ishr(std::int32_t a, std::int32_t s) {
    return a >> (s & 31);
}
std::int32_t iushr(std::int32_t a, std::int32_t s) {
    return static_cast<std::int32_t>(static_cast<std::uint32_t>(a) >> (s & 31));
}
std::int64_t lshl(std::int64_t a, std::int32_t s) {
    return static_cast<std::int64_t>(static_cast<std::uint64_t>(a) << (s & 63));
}
std::int64_t lshr(std::int64_t a, std::int32_t s) {
    return a >> (s & 63);
}
std::int64_t lushr(std::int64_t a, std::int32_t s) {
    return static_cast<std::int64_t>(static_cast<std::uint64_t>(a) >> (s & 63));
}

std::int32_t trunc_l2i(std::int64_t v) {
    return static_cast<std::int32_t>(static_cast<std::uint32_t>(static_cast<std::uint64_t>(v)));
}

// Constant-pool member reference (field, method or interface method).
struct MemberSig {
    std::string owner;
    std::string name;
    std::string desc;
};

MemberSig member_sig(const std::vector<CpEntry>& cp, std::size_t idx) {
    const CpEntry& e = cp.at(idx);
    const CpEntry& nat = cp.at(e.b);
    return MemberSig{ClassParser::class_name(cp, e.a), cp.at(nat.a).utf8, cp.at(nat.b).utf8};
}

std::int16_t s16(const std::vector<std::uint8_t>& c, std::size_t i) {
    return static_cast<std::int16_t>((c.at(i) << 8) | c.at(i + 1));
}

std::uint16_t u16(const std::vector<std::uint8_t>& c, std::size_t i) {
    return static_cast<std::uint16_t>((c.at(i) << 8) | c.at(i + 1));
}

std::int32_t s32(const std::vector<std::uint8_t>& c, std::size_t i) {
    return static_cast<std::int32_t>((static_cast<std::uint32_t>(c.at(i)) << 24) |
                                     (static_cast<std::uint32_t>(c.at(i + 1)) << 16) |
                                     (static_cast<std::uint32_t>(c.at(i + 2)) << 8) |
                                     static_cast<std::uint32_t>(c.at(i + 3)));
}

bool cmp_i(int op, std::int32_t a, std::int32_t b) {
    switch (op) {
        case 0: return a == b;
        case 1: return a != b;
        case 2: return a < b;
        case 3: return a >= b;
        case 4: return a > b;
        default: return a <= b;
    }
}

Value new_prim_array(std::int32_t atype, std::int32_t n) {
    if (n < 0) throw JavaThrow("java/lang/NegativeArraySizeException", std::to_string(n));
    const auto size = static_cast<std::size_t>(n);
    switch (atype) {
        case 4:
        case 8: return Value(Ref(std::make_shared<ByteArray>(size)));
        case 5: return Value(Ref(std::make_shared<CharArray>(size)));
        case 6: return Value(Ref(std::make_shared<FloatArray>(size)));
        case 7: return Value(Ref(std::make_shared<DoubleArray>(size)));
        case 9: return Value(Ref(std::make_shared<ShortArray>(size)));
        case 10: return Value(Ref(std::make_shared<IntArray>(size)));
        case 11: return Value(Ref(std::make_shared<LongArray>(size)));
        default: throw JavaThrow("java/lang/InternalError", "bad newarray type " + std::to_string(atype));
    }
}

// multianewarray: `desc` is the array class (e.g. "[[I"); sizes are the dimensions given.
Value multi_array(const std::string& desc, const std::vector<std::int32_t>& sizes, std::size_t level) {
    const std::string elem = desc.substr(1);
    const std::int32_t n = sizes.at(level);
    if (n < 0) throw JavaThrow("java/lang/NegativeArraySizeException", std::to_string(n));
    const auto size = static_cast<std::size_t>(n);
    if (level + 1 == sizes.size()) {
        switch (elem.at(0)) {
            case 'Z':
            case 'B': return Value(Ref(std::make_shared<ByteArray>(size)));
            case 'C': return Value(Ref(std::make_shared<CharArray>(size)));
            case 'S': return Value(Ref(std::make_shared<ShortArray>(size)));
            case 'I': return Value(Ref(std::make_shared<IntArray>(size)));
            case 'J': return Value(Ref(std::make_shared<LongArray>(size)));
            case 'F': return Value(Ref(std::make_shared<FloatArray>(size)));
            case 'D': return Value(Ref(std::make_shared<DoubleArray>(size)));
            default: return Value(Ref(std::make_shared<RefArray>(size)));
        }
    }
    auto arr = std::make_shared<RefArray>(size);
    for (std::size_t i = 0; i < size; ++i) arr->data[i] = multi_array(elem, sizes, level + 1);
    return Value(Ref(arr));
}

// Java string conversion for string concatenation. `desc` is the parameter descriptor, which tells
// char and boolean apart from int (both are carried as ints).
std::u16string to_java_string(Vm& vm, const Value& v, char desc) {
    auto widen = [](const std::string& s) {
        std::u16string out;
        out.reserve(s.size());
        for (char c : s) out.push_back(static_cast<char16_t>(static_cast<unsigned char>(c)));
        return out;
    };
    if (v.is_ref()) {
        if (v.as_ref() == nullptr) return u"null";
        if (auto* s = dynamic_cast<const StringObj*>(v.as_ref().get())) return s->value;
        const Value str = vm.invoke_virtual_internal(182, v, "java/lang/Object", "toString", "()Ljava/lang/String;", {});
        if (str.is_null()) return u"null";
        if (auto* s = dynamic_cast<const StringObj*>(str.as_ref().get())) return s->value;
        return u"null";
    }
    if (v.is_null()) return u"null";
    if (v.is_int()) {
        if (desc == 'C') return std::u16string(1, static_cast<char16_t>(v.as_int() & 0xFFFF));
        if (desc == 'Z') return v.as_int() != 0 ? u"true" : u"false";
        return widen(std::to_string(v.as_int()));
    }
    if (v.is_long()) return widen(std::to_string(v.as_long()));
    if (v.is_float()) return widen(java_format::to_string_float(v.as_float()));
    return widen(java_format::to_string(v.as_double()));
}

void invoke_dynamic(Vm& vm, JMethod& m, std::vector<Value>& stack, std::size_t& sp, std::size_t idx) {
    const auto& cp = m.owner->cp;
    const CpEntry& indy = cp.at(idx);
    const CpEntry& nat = cp.at(indy.b);
    const std::string call_name = cp.at(nat.a).utf8;
    const std::string call_desc = cp.at(nat.b).utf8;
    const auto params = ClassParser::param_descs(call_desc);
    std::vector<Value> args(params.size());
    for (std::size_t i = params.size(); i-- > 0;) args[i] = stack[--sp];

    const auto& bsms = m.owner->bootstrap_methods;
    if (indy.a >= bsms.size()) throw JavaThrow("java/lang/BootstrapMethodError", "missing BootstrapMethods");
    const std::vector<int>& bsm = bsms[indy.a];
    const CpEntry& bsm_mh = cp.at(static_cast<std::size_t>(bsm.at(0)));
    const CpEntry& bsm_mr = cp.at(bsm_mh.b);
    const CpEntry& bsm_nat = cp.at(bsm_mr.b);
    const std::string bsm_owner = ClassParser::class_name(cp, bsm_mr.a);
    const std::string bsm_name = cp.at(bsm_nat.a).utf8;

    if (bsm_owner == "java/lang/invoke/StringConcatFactory") {
        if (bsm_name == "makeConcat") {
            std::u16string out;
            for (std::size_t i = 0; i < args.size(); ++i) out += to_java_string(vm, args[i], params[i][0]);
            stack[sp++] = Value(Ref(std::make_shared<StringObj>(out)));
            return;
        }
        if (bsm_name == "makeConcatWithConstants") {
            const Value recipe_value = ClassParser::constant(cp, static_cast<std::size_t>(bsm.at(1)));
            const auto* recipe = dynamic_cast<const StringObj*>(recipe_value.as_ref().get());
            if (recipe == nullptr) throw JavaThrow("java/lang/BootstrapMethodError", "bad concat recipe");
            std::u16string out;
            std::size_t arg_i = 0, const_i = 2;
            for (char16_t ch : recipe->value) {
                if (ch == u'\u0001') {
                    out += to_java_string(vm, args.at(arg_i), arg_i < params.size() ? params[arg_i][0] : 'L');
                    ++arg_i;
                } else if (ch == u'\u0002') {
                    const Value c = ClassParser::constant(cp, static_cast<std::size_t>(bsm.at(const_i++)));
                    out += to_java_string(vm, c, 'L');
                } else {
                    out.push_back(ch);
                }
            }
            stack[sp++] = Value(Ref(std::make_shared<StringObj>(out)));
            return;
        }
    }

    if (bsm_owner == "java/lang/invoke/LambdaMetafactory") {
        const CpEntry& impl_mh = cp.at(static_cast<std::size_t>(bsm.at(2)));
        const MemberSig impl = member_sig(cp, impl_mh.b);
        const std::string ret = call_desc.substr(call_desc.find(')') + 1);
        std::string iface = "java/lang/Object";
        if (ret.size() > 2 && ret.front() == 'L' && ret.back() == ';') iface = ret.substr(1, ret.size() - 2);

        auto lam = std::make_shared<JLambda>();
        lam->interface_name = iface;
        lam->sam_name = call_name;
        lam->sam_desc = cp.at(cp.at(static_cast<std::size_t>(bsm.at(1))).a).utf8;
        lam->ref_kind = impl_mh.a;
        lam->target_owner = impl.owner;
        lam->target_name = impl.name;
        lam->target_desc = impl.desc;
        lam->captured = std::move(args);
        stack[sp++] = Value(Ref(lam));
        return;
    }

    throw JavaThrow("java/lang/UnsupportedOperationException",
                    "invokedynamic bootstrap not supported: " + bsm_owner + "." + bsm_name);
}

}  // namespace

std::int32_t java_d2i(double x) {
    if (std::isnan(x)) return 0;
    if (x >= 2147483647.0) return std::numeric_limits<std::int32_t>::max();
    if (x <= -2147483648.0) return kIntMin;
    return static_cast<std::int32_t>(x);
}

std::int64_t java_d2l(double x) {
    if (std::isnan(x)) return 0;
    if (x >= 9223372036854775807.0) return std::numeric_limits<std::int64_t>::max();
    if (x <= -9223372036854775808.0) return kLongMin;
    return static_cast<std::int64_t>(x);
}

Value run(Vm& vm, JMethod& m, std::vector<Value> locals) {
    if (vm.stopped()) throw VmStoppedException();

    // synchronized methods hold the receiver's monitor (or the Class object's, for static methods)
    // for the whole call, including when an exception leaves the frame.
    struct SyncGuard {
        Ref obj;
        ~SyncGuard() {
            if (!obj) return;
            try {
                Monitors::exit(obj);
            } catch (...) {
            }
        }
    } sync_guard;
    if (m.is_synchronized) {
        Ref lock_obj = m.is_static ? Ref(ClassObj::of(m.owner->name, m.owner->is_interface))
                                   : (locals.empty() ? Ref() : locals[0].is_ref() ? locals[0].as_ref() : Ref());
        if (lock_obj) {
            Monitors::enter(lock_obj);
            sync_guard.obj = lock_obj;
        }
    }
    const std::vector<std::uint8_t>& code = m.code;
    const auto& cp = m.owner->cp;
    std::vector<Value> stack(static_cast<std::size_t>(m.max_stack) + 4);
    if (locals.size() < static_cast<std::size_t>(m.max_locals)) locals.resize(static_cast<std::size_t>(m.max_locals));
    std::size_t sp = 0;
    std::size_t pc = 0;  // byte pc of the current instruction; it only advances when an instruction completes

    auto check_sp_pop = [&]() {
        if (sp == 0) {
            throw std::runtime_error("stack underflow in " + (m.owner ? m.owner->name : "?") + "." + m.name +
                                     m.desc + " at pc=" + std::to_string(pc));
        }
    };
    auto check_sp_push = [&]() {
        if (sp >= stack.size()) {
            throw std::runtime_error("stack overflow in " + (m.owner ? m.owner->name : "?") + "." + m.name +
                                     m.desc + " at pc=" + std::to_string(pc));
        }
    };
    auto push = [&](Value v) { check_sp_push(); stack[sp++] = std::move(v); };
    auto pop = [&]() -> Value { check_sp_pop(); return std::move(stack[--sp]); };
    auto pop_i = [&]() { check_sp_pop(); return to_i32(stack[--sp]); };
    auto pop_l = [&]() { check_sp_pop(); return to_i64(stack[--sp]); };
    auto pop_f = [&]() { check_sp_pop(); return to_f32(stack[--sp]); };
    auto pop_d = [&]() { check_sp_pop(); return to_f64(stack[--sp]); };
    auto push_i = [&](std::int32_t v) { check_sp_push(); stack[sp++] = Value(v); };
    auto push_l = [&](std::int64_t v) { check_sp_push(); stack[sp++] = Value(v); };
    auto push_f = [&](float v) { check_sp_push(); stack[sp++] = Value(v); };
    auto push_d = [&](double v) { check_sp_push(); stack[sp++] = Value(v); };
    auto local_i = [&](std::size_t idx) { return to_i32(locals.at(idx)); };

    for (;;) {
        try {
            for (;;) {
                const std::size_t at = pc;
                const int op = code.at(at);
                std::size_t next = at + 1;
                switch (op) {
                    case 0: break;  // nop
                    case 1: push(Value()); break;  // aconst_null
                    case 2: case 3: case 4: case 5: case 6: case 7: case 8:
                        push_i(op - 3);
                        break;
                    case 9: case 10: push_l(op - 9); break;
                    case 11: case 12: case 13: push_f(static_cast<float>(op - 11)); break;
                    case 14: case 15: push_d(static_cast<double>(op - 14)); break;
                    case 16: push_i(static_cast<std::int8_t>(code.at(at + 1))); next = at + 2; break;
                    case 17: push_i(s16(code, at + 1)); next = at + 3; break;
                    case 18:
                    case 19:
                    case 20: {
                        const std::size_t idx = op == 18 ? code.at(at + 1) : u16(code, at + 1);
                        next = at + (op == 18 ? 2 : 3);
                        const CpEntry& e = cp.at(idx);
                        if (e.tag == 7) {
                            push(Value(Ref(ClassObj::of(ClassParser::class_name(cp, idx)))));
                        } else {
                            push(ClassParser::constant(cp, idx));
                        }
                        break;
                    }
                    case 21: case 22: case 23: case 24: case 25:  // iload..aload
                        push(locals.at(code.at(at + 1)));
                        next = at + 2;
                        break;
                    case 26: case 27: case 28: case 29: push(locals.at(op - 26)); break;
                    case 30: case 31: case 32: case 33: push(locals.at(op - 30)); break;
                    case 34: case 35: case 36: case 37: push(locals.at(op - 34)); break;
                    case 38: case 39: case 40: case 41: push(locals.at(op - 38)); break;
                    case 42: case 43: case 44: case 45: push(locals.at(op - 42)); break;
                    case 46: { const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<IntArray>(av); check_index(a, i); push_i(a.data[i]); break; }
                    case 47: { const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<LongArray>(av); check_index(a, i); push_l(a.data[i]); break; }
                    case 48: { const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<FloatArray>(av); check_index(a, i); push_f(a.data[i]); break; }
                    case 49: { const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<DoubleArray>(av); check_index(a, i); push_d(a.data[i]); break; }
                    case 50: {
                        const std::int32_t i = pop_i();
                        const Value av = pop();
                        auto& a = array_as<RefArray>(av);
                        check_index(a, i);
                        push(a.data[i]);
                        break;
                    }
                    case 51: { const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<ByteArray>(av); check_index(a, i); push_i(a.data[i]); break; }
                    case 52: { const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<CharArray>(av); check_index(a, i); push_i(a.data[i]); break; }
                    case 53: { const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<ShortArray>(av); check_index(a, i); push_i(a.data[i]); break; }
                    case 54: case 55: case 56: case 57: case 58:  // istore..astore
                        locals.at(code.at(at + 1)) = pop();
                        next = at + 2;
                        break;
                    case 59: case 60: case 61: case 62: locals.at(op - 59) = pop(); break;
                    case 63: case 64: case 65: case 66: locals.at(op - 63) = pop(); break;
                    case 67: case 68: case 69: case 70: locals.at(op - 67) = pop(); break;
                    case 71: case 72: case 73: case 74: locals.at(op - 71) = pop(); break;
                    case 75: case 76: case 77: case 78: locals.at(op - 75) = pop(); break;
                    case 79: { const std::int32_t v = pop_i(); const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<IntArray>(av); check_index(a, i); a.data[i] = v; break; }
                    case 80: { const std::int64_t v = pop_l(); const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<LongArray>(av); check_index(a, i); a.data[i] = v; break; }
                    case 81: { const float v = pop_f(); const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<FloatArray>(av); check_index(a, i); a.data[i] = v; break; }
                    case 82: { const double v = pop_d(); const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<DoubleArray>(av); check_index(a, i); a.data[i] = v; break; }
                    case 83: {
                        Value v = pop();
                        const std::int32_t i = pop_i();
                        const Value av = pop();
                        auto& a = array_as<RefArray>(av);
                        check_index(a, i);
                        a.data[i] = std::move(v);
                        break;
                    }
                    case 84: { const std::int32_t v = pop_i(); const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<ByteArray>(av); check_index(a, i); a.data[i] = static_cast<std::int8_t>(v); break; }
                    case 85: { const std::int32_t v = pop_i(); const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<CharArray>(av); check_index(a, i); a.data[i] = static_cast<std::uint16_t>(v); break; }
                    case 86: { const std::int32_t v = pop_i(); const std::int32_t i = pop_i(); const Value av = pop(); auto& a = array_as<ShortArray>(av); check_index(a, i); a.data[i] = static_cast<std::int16_t>(v); break; }
                    case 87: check_sp_pop(); sp--; break;  // pop
                    case 88: {  // pop2
                        Value v = pop();
                        if (!is_cat2(v)) { check_sp_pop(); sp--; }
                        break;
                    }
                    case 89: stack[sp] = stack[sp - 1]; sp++; break;  // dup
                    case 90: {  // dup_x1
                        Value v1 = pop(), v2 = pop();
                        push(v1); push(v2); push(v1);
                        break;
                    }
                    case 91: {  // dup_x2
                        Value v1 = pop(), v2 = pop();
                        if (is_cat2(v2)) {
                            push(v1); push(v2); push(v1);
                        } else {
                            Value v3 = pop();
                            push(v1); push(v3); push(v2); push(v1);
                        }
                        break;
                    }
                    case 92: {  // dup2
                        Value v1 = pop();
                        if (is_cat2(v1)) {
                            push(v1); push(v1);
                        } else {
                            Value v2 = pop();
                            push(v2); push(v1); push(v2); push(v1);
                        }
                        break;
                    }
                    case 93: {  // dup2_x1
                        Value v1 = pop();
                        if (is_cat2(v1)) {
                            Value v2 = pop();
                            push(v1); push(v2); push(v1);
                        } else {
                            Value v2 = pop(), v3 = pop();
                            push(v2); push(v1); push(v3); push(v2); push(v1);
                        }
                        break;
                    }
                    case 94: {  // dup2_x2
                        Value v1 = pop();
                        if (is_cat2(v1)) {
                            Value v2 = pop();
                            if (is_cat2(v2)) {
                                push(v1); push(v2); push(v1);
                            } else {
                                Value v3 = pop();
                                push(v1); push(v3); push(v2); push(v1);
                            }
                        } else {
                            Value v2 = pop(), v3 = pop();
                            if (is_cat2(v3)) {
                                push(v2); push(v1); push(v3); push(v2); push(v1);
                            } else {
                                Value v4 = pop();
                                push(v2); push(v1); push(v4); push(v3); push(v2); push(v1);
                            }
                        }
                        break;
                    }
                    case 95: {  // swap
                        Value v1 = pop(), v2 = pop();
                        push(v1); push(v2);
                        break;
                    }
                    // int arithmetic: 96 iadd, 100 isub, 104 imul, 108 idiv, 112 irem
                    case 96: { const std::int32_t b = pop_i(); const std::int32_t a = pop_i(); push_i(wrap_add(a, b)); break; }
                    case 97: { const std::int64_t b = pop_l(); const std::int64_t a = pop_l(); push_l(wrap_add64(a, b)); break; }
                    case 98: { const float b = pop_f(); const float a = pop_f(); push_f(a + b); break; }
                    case 99: { const double b = pop_d(); const double a = pop_d(); push_d(a + b); break; }
                    case 100: { const std::int32_t b = pop_i(); const std::int32_t a = pop_i(); push_i(wrap_sub(a, b)); break; }
                    case 101: { const std::int64_t b = pop_l(); const std::int64_t a = pop_l(); push_l(wrap_sub64(a, b)); break; }
                    case 102: { const float b = pop_f(); const float a = pop_f(); push_f(a - b); break; }
                    case 103: { const double b = pop_d(); const double a = pop_d(); push_d(a - b); break; }
                    case 104: { const std::int32_t b = pop_i(); const std::int32_t a = pop_i(); push_i(wrap_mul(a, b)); break; }
                    case 105: { const std::int64_t b = pop_l(); const std::int64_t a = pop_l(); push_l(wrap_mul64(a, b)); break; }
                    case 106: { const float b = pop_f(); const float a = pop_f(); push_f(a * b); break; }
                    case 107: { const double b = pop_d(); const double a = pop_d(); push_d(a * b); break; }
                    case 108: { const std::int32_t b = pop_i(); const std::int32_t a = pop_i(); push_i(idiv(a, b)); break; }
                    case 109: { const std::int64_t b = pop_l(); const std::int64_t a = pop_l(); push_l(ldiv(a, b)); break; }
                    case 110: { const float b = pop_f(); const float a = pop_f(); push_f(a / b); break; }
                    case 111: { const double b = pop_d(); const double a = pop_d(); push_d(a / b); break; }
                    case 112: { const std::int32_t b = pop_i(); const std::int32_t a = pop_i(); push_i(irem(a, b)); break; }
                    case 113: { const std::int64_t b = pop_l(); const std::int64_t a = pop_l(); push_l(lrem(a, b)); break; }
                    case 114: { const float b = pop_f(); const float a = pop_f(); push_f(std::fmod(a, b)); break; }
                    case 115: { const double b = pop_d(); const double a = pop_d(); push_d(std::fmod(a, b)); break; }
                    case 116: push_i(static_cast<std::int32_t>(0u - static_cast<std::uint32_t>(pop_i()))); break;
                    case 117: push_l(static_cast<std::int64_t>(0ull - static_cast<std::uint64_t>(pop_l()))); break;
                    case 118: push_f(-pop_f()); break;
                    case 119: push_d(-pop_d()); break;
                    case 120: { const std::int32_t s = pop_i(); const std::int32_t a = pop_i(); push_i(ishl(a, s)); break; }
                    case 121: { const std::int32_t s = pop_i(); const std::int64_t a = pop_l(); push_l(lshl(a, s)); break; }
                    case 122: { const std::int32_t s = pop_i(); const std::int32_t a = pop_i(); push_i(ishr(a, s)); break; }
                    case 123: { const std::int32_t s = pop_i(); const std::int64_t a = pop_l(); push_l(lshr(a, s)); break; }
                    case 124: { const std::int32_t s = pop_i(); const std::int32_t a = pop_i(); push_i(iushr(a, s)); break; }
                    case 125: { const std::int32_t s = pop_i(); const std::int64_t a = pop_l(); push_l(lushr(a, s)); break; }
                    case 126: { const std::int32_t b = pop_i(); const std::int32_t a = pop_i(); push_i(a & b); break; }
                    case 127: { const std::int64_t b = pop_l(); const std::int64_t a = pop_l(); push_l(a & b); break; }
                    case 128: { const std::int32_t b = pop_i(); const std::int32_t a = pop_i(); push_i(a | b); break; }
                    case 129: { const std::int64_t b = pop_l(); const std::int64_t a = pop_l(); push_l(a | b); break; }
                    case 130: { const std::int32_t b = pop_i(); const std::int32_t a = pop_i(); push_i(a ^ b); break; }
                    case 131: { const std::int64_t b = pop_l(); const std::int64_t a = pop_l(); push_l(a ^ b); break; }
                    case 132: {  // iinc
                        const std::size_t idx = code.at(at + 1);
                        locals.at(idx) = Value(wrap_add(local_i(idx), static_cast<std::int8_t>(code.at(at + 2))));
                        next = at + 3;
                        break;
                    }
                    case 133: push_l(pop_i()); break;                                    // i2l
                    case 134: push_f(static_cast<float>(pop_i())); break;                // i2f
                    case 135: push_d(static_cast<double>(pop_i())); break;               // i2d
                    case 136: push_i(trunc_l2i(pop_l())); break;                         // l2i
                    case 137: push_f(static_cast<float>(pop_l())); break;                // l2f
                    case 138: push_d(static_cast<double>(pop_l())); break;               // l2d
                    case 139: push_i(java_d2i(static_cast<double>(pop_f()))); break;     // f2i
                    case 140: push_l(java_d2l(static_cast<double>(pop_f()))); break;     // f2l
                    case 141: push_d(static_cast<double>(pop_f())); break;               // f2d
                    case 142: push_i(java_d2i(pop_d())); break;                          // d2i
                    case 143: push_l(java_d2l(pop_d())); break;                          // d2l
                    case 144: push_f(static_cast<float>(pop_d())); break;                // d2f
                    case 145: push_i(static_cast<std::int8_t>(pop_i())); break;          // i2b
                    case 146: push_i(static_cast<std::uint16_t>(pop_i())); break;        // i2c
                    case 147: push_i(static_cast<std::int16_t>(pop_i())); break;         // i2s
                    case 148: {  // lcmp
                        const std::int64_t b = pop_l(), a = pop_l();
                        push_i(a < b ? -1 : (a == b ? 0 : 1));
                        break;
                    }
                    case 149: case 150: {  // fcmpl / fcmpg
                        const float b = pop_f(), a = pop_f();
                        if (std::isnan(a) || std::isnan(b)) push_i(op == 149 ? -1 : 1);
                        else push_i(a < b ? -1 : (a == b ? 0 : 1));
                        break;
                    }
                    case 151: case 152: {  // dcmpl / dcmpg
                        const double b = pop_d(), a = pop_d();
                        if (std::isnan(a) || std::isnan(b)) push_i(op == 151 ? -1 : 1);
                        else push_i(a < b ? -1 : (a == b ? 0 : 1));
                        break;
                    }
                    case 153: case 154: case 155: case 156: case 157: case 158: {  // ifeq..ifle
                        const std::int32_t v = pop_i();
                        if (cmp_i(op - 153, v, 0)) {
                            if (vm.stopped()) throw VmStoppedException();
                            next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + s16(code, at + 1));
                        } else {
                            next = at + 3;
                        }
                        break;
                    }
                    case 159: case 160: case 161: case 162: case 163: case 164: {  // if_icmp*
                        const std::int32_t b = pop_i(), a = pop_i();
                        if (cmp_i(op - 159, a, b)) {
                            if (vm.stopped()) throw VmStoppedException();
                            next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + s16(code, at + 1));
                        } else {
                            next = at + 3;
                        }
                        break;
                    }
                    case 165: case 166: {  // if_acmpeq / if_acmpne
                        Value b = pop(), a = pop();
                        const bool same = (a.is_ref() ? a.as_ref() : nullptr) == (b.is_ref() ? b.as_ref() : nullptr);
                        if (same == (op == 165)) {
                            if (vm.stopped()) throw VmStoppedException();
                            next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + s16(code, at + 1));
                        } else {
                            next = at + 3;
                        }
                        break;
                    }
                    case 167: {  // goto
                        if (vm.stopped()) throw VmStoppedException();
                        next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + s16(code, at + 1));
                        break;
                    }
                    case 168: {  // jsr: push the return address, then jump
                        push_i(static_cast<std::int32_t>(at + 3));
                        next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + s16(code, at + 1));
                        break;
                    }
                    case 169: {  // ret
                        const std::int32_t target = local_i(code.at(at + 1));
                        next = static_cast<std::size_t>(target);
                        break;
                    }
                    case 170: {  // tableswitch
                        const std::size_t bas = (at + 4) & ~static_cast<std::size_t>(3);
                        const std::int32_t key = pop_i();
                        const std::int32_t dflt = s32(code, bas);
                        const std::int32_t low = s32(code, bas + 4), high = s32(code, bas + 8);
                        std::int32_t target;
                        if (key < low || key > high) {
                            target = dflt;
                        } else {
                            target = s32(code, bas + 12 + 4 * static_cast<std::size_t>(key - low));
                        }
                        next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + target);
                        break;
                    }
                    case 171: {  // lookupswitch
                        const std::size_t bas = (at + 4) & ~static_cast<std::size_t>(3);
                        const std::int32_t key = pop_i();
                        const std::int32_t dflt = s32(code, bas);
                        const std::int32_t npairs = s32(code, bas + 4);
                        std::int32_t target = dflt;
                        for (std::int32_t k = 0; k < npairs; ++k) {
                            const std::size_t p = bas + 8 + 8 * static_cast<std::size_t>(k);
                            if (s32(code, p) == key) {
                                target = s32(code, p + 4);
                                break;
                            }
                        }
                        next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + target);
                        break;
                    }
                    case 172: case 173: case 174: case 175: case 176:  // xreturn
                        return pop();
                    case 177:
                        return Value();
                    case 178: {  // getstatic
                        const MemberSig f = member_sig(cp, u16(code, at + 1));
                        push(vm.get_static(f.owner, f.name, f.desc));
                        next = at + 3;
                        break;
                    }
                    case 179: {  // putstatic
                        const MemberSig f = member_sig(cp, u16(code, at + 1));
                        Value v = pop();
                        vm.put_static(f.owner, f.name, f.desc, v);
                        next = at + 3;
                        break;
                    }
                    case 180: {  // getfield
                        const MemberSig f = member_sig(cp, u16(code, at + 1));
                        Value recv = pop();
                        push(vm.get_field(recv, f.owner, f.name, f.desc));
                        next = at + 3;
                        break;
                    }
                    case 181: {  // putfield
                        const MemberSig f = member_sig(cp, u16(code, at + 1));
                        Value v = pop();
                        Value recv = pop();
                        vm.put_field(recv, f.owner, f.name, f.desc, v);
                        next = at + 3;
                        break;
                    }
                    case 182: case 183: case 184: case 185: {  // invokevirtual/special/static/interface
                        const std::size_t idx = u16(code, at + 1);
                        const MemberSig mr = member_sig(cp, idx);
                        const auto params = ClassParser::param_descs(mr.desc);
                        std::vector<Value> args(params.size());
                        for (std::size_t i = params.size(); i-- > 0;) args[i] = pop();
                        const bool is_void = mr.desc.size() >= 2 && mr.desc.compare(mr.desc.size() - 2, 2, ")V") == 0;
                        Value res;
                        if (op == 184) {
                            res = vm.invoke_static_internal(mr.owner, mr.name, mr.desc, args);
                        } else {
                            Value recv = pop();
                            auto* uninit = recv.is_ref() ? dynamic_cast<Uninit*>(recv.as_ref().get()) : nullptr;
                            if (op == 183 && mr.name == "<init>" && uninit != nullptr) {
                                // `new` of a library class: build the host object and patch the placeholder.
                                Ref old_ref = recv.as_ref();
                                Value host_obj = vm.host().new_library(vm, uninit->cls, mr.desc, args);
                                Vm::replace_ref(stack, sp, locals, old_ref, host_obj);
                            } else {
                                res = vm.invoke_virtual_internal(op, recv, mr.owner, mr.name, mr.desc, args);
                            }
                        }
                        if (!is_void) push(std::move(res));
                        next = at + (op == 185 ? 5 : 3);
                        break;
                    }
                    case 186: {  // invokedynamic
                        invoke_dynamic(vm, m, stack, sp, u16(code, at + 1));
                        next = at + 5;
                        break;
                    }
                    case 187: {  // new
                        const std::string name = ClassParser::class_name(cp, u16(code, at + 1));
                        auto k = vm.classes().get(name);
                        if (k) {
                            vm.ensure_init(k);
                            push(Value(Ref(std::make_shared<JObject>(k))));
                        } else {
                            push(Value(Ref(std::make_shared<Uninit>(name))));
                        }
                        next = at + 3;
                        break;
                    }
                    case 188: {  // newarray
                        const std::int32_t n = pop_i();
                        push(new_prim_array(code.at(at + 1), n));
                        next = at + 2;
                        break;
                    }
                    case 189: {  // anewarray
                        const std::int32_t n = pop_i();
                        if (n < 0) throw JavaThrow("java/lang/NegativeArraySizeException", std::to_string(n));
                        push(Value(Ref(std::make_shared<RefArray>(static_cast<std::size_t>(n)))));
                        next = at + 3;
                        break;
                    }
                    case 190: {  // arraylength
                        Value a = pop();
                        if (a.is_null()) throw_npe("arraylength");
                        std::int32_t n = 0;
                        const Object* obj = a.is_ref() ? a.as_ref().get() : nullptr;
                        if (auto* x = dynamic_cast<const ByteArray*>(obj)) n = static_cast<std::int32_t>(x->data.size());
                        else if (auto* x2 = dynamic_cast<const CharArray*>(obj)) n = static_cast<std::int32_t>(x2->data.size());
                        else if (auto* x3 = dynamic_cast<const ShortArray*>(obj)) n = static_cast<std::int32_t>(x3->data.size());
                        else if (auto* x4 = dynamic_cast<const IntArray*>(obj)) n = static_cast<std::int32_t>(x4->data.size());
                        else if (auto* x5 = dynamic_cast<const LongArray*>(obj)) n = static_cast<std::int32_t>(x5->data.size());
                        else if (auto* x6 = dynamic_cast<const FloatArray*>(obj)) n = static_cast<std::int32_t>(x6->data.size());
                        else if (auto* x7 = dynamic_cast<const DoubleArray*>(obj)) n = static_cast<std::int32_t>(x7->data.size());
                        else if (auto* x8 = dynamic_cast<const RefArray*>(obj)) n = static_cast<std::int32_t>(x8->data.size());
                        else if (auto* x9 = dynamic_cast<const ArrayObj*>(obj)) n = static_cast<std::int32_t>(x9->elements.size());
                        else throw_cce("arraylength on non-array");
                        push_i(n);
                        break;
                    }
                    case 191: {  // athrow
                        Value e = pop();
                        if (e.is_null()) throw_npe("athrow");
                        throw JavaThrow(e.as_ref());
                    }
                    case 192: {  // checkcast
                        const std::string cn = ClassParser::class_name(cp, u16(code, at + 1));
                        const Value& o = stack[sp - 1];
                        if (!o.is_null() && !vm.is_instance(o, cn)) throw_cce(cn);
                        next = at + 3;
                        break;
                    }
                    case 193: {  // instanceof
                        const std::string cn = ClassParser::class_name(cp, u16(code, at + 1));
                        Value o = pop();
                        push_i((!o.is_null() && vm.is_instance(o, cn)) ? 1 : 0);
                        next = at + 3;
                        break;
                    }
                    case 194: {  // monitorenter
                        Value o = pop();
                        if (o.is_null()) throw_npe("monitorenter");
                        Monitors::enter(o.as_ref());
                        break;
                    }
                    case 195: {  // monitorexit
                        Value o = pop();
                        if (o.is_null()) throw_npe("monitorexit");
                        Monitors::exit(o.as_ref());
                        break;
                    }
                    case 196: {  // wide
                        const int op2 = code.at(at + 1);
                        const std::size_t idx = u16(code, at + 2);
                        if (op2 == 132) {  // iinc with a 16-bit constant
                            locals.at(idx) = Value(wrap_add(local_i(idx), s16(code, at + 4)));
                            next = at + 6;
                        } else if (op2 >= 21 && op2 <= 25) {
                            push(locals.at(idx));
                            next = at + 4;
                        } else if (op2 >= 54 && op2 <= 58) {
                            locals.at(idx) = pop();
                            next = at + 4;
                        } else if (op2 == 169) {
                            next = static_cast<std::size_t>(local_i(idx));
                        } else {
                            throw JavaThrow("java/lang/VerifyError", "bad wide opcode " + std::to_string(op2));
                        }
                        break;
                    }
                    case 197: {  // multianewarray
                        const std::string desc = ClassParser::class_name(cp, u16(code, at + 1));
                        const int dims = code.at(at + 3);
                        std::vector<std::int32_t> sizes(static_cast<std::size_t>(dims));
                        for (int i = dims; i-- > 0;) sizes[static_cast<std::size_t>(i)] = pop_i();
                        push(multi_array(desc, sizes, 0));
                        next = at + 4;
                        break;
                    }
                    case 198: case 199: {  // ifnull / ifnonnull
                        Value v = pop();
                        if (v.is_null() == (op == 198)) {
                            if (vm.stopped()) throw VmStoppedException();
                            next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + s16(code, at + 1));
                        } else {
                            next = at + 3;
                        }
                        break;
                    }
                    case 200: {  // goto_w
                        if (vm.stopped()) throw VmStoppedException();
                        next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + s32(code, at + 1));
                        break;
                    }
                    case 201: {  // jsr_w
                        push_i(static_cast<std::int32_t>(at + 5));
                        next = static_cast<std::size_t>(static_cast<std::ptrdiff_t>(at) + s32(code, at + 1));
                        break;
                    }
                    default:
                        throw JavaThrow("java/lang/VerifyError", "unsupported opcode " + std::to_string(op) +
                                                                     " at pc " + std::to_string(at));
                }
                pc = next;
            }
        } catch (JavaThrow& t) {
            const Ref ex = t.object();
            if (t.class_name() == "java/lang/NullPointerException" && t.message() && *t.message() == "array") {
                Vm::log("[ArrayNPE] " + (m.owner ? m.owner->name : "?") + "." + m.name + m.desc +
                         " pc=" + std::to_string(pc) + " op=" + std::to_string(code.at(pc)));
            }
            const int handler = vm.find_handler(m, static_cast<int>(pc), ex);
            if (handler < 0) {
                t.add_frame(m.owner->name + "." + m.name + m.desc + " (pc=" + std::to_string(pc) + ")");
                throw;
            }
            sp = 0;
            push(Value(ex));
            pc = static_cast<std::size_t>(handler);
        }
    }
}

}  // namespace microemu::interp
