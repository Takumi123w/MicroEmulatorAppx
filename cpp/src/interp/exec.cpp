// Port of uwp-template/Interp/Exec.cs: JVM opcode decoder and interpreter loop.
#include "interp/exec.hpp"

#include <algorithm>
#include <cmath>
#include <cstring>
#include <limits>
#include <stdexcept>

#include "interp/host_bridge.hpp"
#include "interp/java_format.hpp"
#include "interp/java_throw.hpp"
#include "interp/libraries.hpp"
#include "interp/monitors.hpp"
#include "interp/vm.hpp"

namespace microemu::interp {

namespace {

inline std::uint16_t u2(const std::vector<std::uint8_t>& c, std::size_t i) {
    return static_cast<std::uint16_t>((static_cast<std::uint16_t>(c[i]) << 8) | c[i + 1]);
}
inline std::int16_t s2(const std::vector<std::uint8_t>& c, std::size_t i) {
    return static_cast<std::int16_t>(u2(c, i));
}
inline std::int32_t s4(const std::vector<std::uint8_t>& c, std::size_t i) {
    std::uint32_t v = (static_cast<std::uint32_t>(c[i]) << 24) |
                      (static_cast<std::uint32_t>(c[i + 1]) << 16) |
                      (static_cast<std::uint32_t>(c[i + 2]) << 8) | c[i + 3];
    return static_cast<std::int32_t>(v);
}

template <typename T>
std::shared_ptr<T> cp_object(DecodedMethod& dm, JMethod& m, std::size_t idx) {
    if (idx >= dm.cp_objects.size()) dm.cp_objects.resize(m.owner->cp.size());
    auto& slot = dm.cp_objects[idx];
    if (!slot) slot = std::make_shared<T>();
    return std::static_pointer_cast<T>(slot);
}

// Number of stack slots consumed/produced by a bytecode (used only for diagnostics).
int cmp_i(int kind, int a, int b) {
    switch (kind) {
        case 0: return a == b;
        case 1: return a != b;
        case 2: return a < b;
        case 3: return a >= b;
        case 4: return a > b;
        case 5: return a <= b;
        default: return 0;
    }
}

std::int32_t div_i(std::int32_t a, std::int32_t b) {
    if (b == 0) throw JavaThrow("java/lang/ArithmeticException", "/ by zero");
    return (a == std::numeric_limits<std::int32_t>::min() && b == -1) ? a : a / b;
}
std::int32_t rem_i(std::int32_t a, std::int32_t b) {
    if (b == 0) throw JavaThrow("java/lang/ArithmeticException", "/ by zero");
    return (a == std::numeric_limits<std::int32_t>::min() && b == -1) ? 0 : a % b;
}
std::int64_t div_l(std::int64_t a, std::int64_t b) {
    if (b == 0) throw JavaThrow("java/lang/ArithmeticException", "/ by zero");
    return (a == std::numeric_limits<std::int64_t>::min() && b == -1) ? a : a / b;
}
std::int64_t rem_l(std::int64_t a, std::int64_t b) {
    if (b == 0) throw JavaThrow("java/lang/ArithmeticException", "/ by zero");
    return (a == std::numeric_limits<std::int64_t>::min() && b == -1) ? 0 : a % b;
}

// JVM float/double comparison: NaN yields the given result (lcmp uses 0 for unordered).
template <typename T>
int cmp_fp(T a, T b, int nan_result) {
    if (std::isnan(a) || std::isnan(b)) return nan_result;
    if (a < b) return -1;
    if (a > b) return 1;
    return 0;
}

Value make_const(const std::vector<CpEntry>& cp, std::size_t idx) {
    const auto& e = cp.at(idx);
    switch (e.tag) {
        case 1: return make_jstring(java_format::from_utf8(e.utf8));
        case 3: return Value(e.i32);
        case 4: return Value(e.f32);
        case 5: return Value(e.i64);
        case 6: return Value(e.f64);
        case 7: return Value(JClassObj::of(ClassParser::class_name(cp, idx)));
        default: return Value::null();
    }
}

std::string cp_utf8(const std::vector<CpEntry>& cp, std::size_t idx) {
    return idx < cp.size() && cp[idx].tag == 1 ? cp[idx].utf8 : std::string();
}

std::shared_ptr<FieldRef> get_field_ref(DecodedMethod& dm, JMethod& m, std::size_t idx) {
    auto fr = cp_object<FieldRef>(dm, m, idx);
    if (fr->owner.empty()) {
        const auto& e = m.owner->cp.at(idx);
        fr->owner = ClassParser::class_name(m.owner->cp, e.a);
        const auto& nat = m.owner->cp.at(e.b);
        fr->name = cp_utf8(m.owner->cp, nat.a);
        fr->desc = cp_utf8(m.owner->cp, nat.b);
        fr->fallback_key = Vm::field_key(fr->name, fr->desc);
    }
    return fr;
}

std::shared_ptr<MemberRef> get_member_ref(DecodedMethod& dm, JMethod& m, std::size_t idx) {
    auto mr = cp_object<MemberRef>(dm, m, idx);
    if (mr->owner.empty()) {
        const auto& e = m.owner->cp.at(idx);
        mr->owner = ClassParser::class_name(m.owner->cp, e.a);
        const auto& nat = m.owner->cp.at(e.b);
        mr->name = cp_utf8(m.owner->cp, nat.a);
        mr->desc = cp_utf8(m.owner->cp, nat.b);
        mr->params = ClassParser::param_descs(mr->desc);
        mr->returns_void = !mr->desc.empty() && mr->desc.back() == 'V';
    }
    return mr;
}

std::shared_ptr<ClassRef> get_class_ref(DecodedMethod& dm, JMethod& m, std::size_t idx) {
    auto cr = cp_object<ClassRef>(dm, m, idx);
    if (cr->name.empty()) {
        cr->name = ClassParser::class_name(m.owner->cp, idx);
    }
    return cr;
}

std::shared_ptr<SwitchData> make_switch(const std::vector<std::uint8_t>& c, std::size_t pc, int op,
                                        std::size_t& next_pc) {
    auto sw = std::make_shared<SwitchData>();
    std::size_t base = pc + 1 - (pc % 4);
    if (op == 170) {
        sw->default_target = s4(c, base);
        sw->low = s4(c, base + 4);
        sw->high = s4(c, base + 8);
        int n = sw->high - sw->low + 1;
        if (n < 0 || n > 65536) throw std::runtime_error("bad tableswitch size");
        sw->targets.resize(static_cast<std::size_t>(n));
        for (int i = 0; i < n; ++i) sw->targets[static_cast<std::size_t>(i)] = s4(c, base + 12 + 4 * static_cast<std::size_t>(i));
        next_pc = base + 12 + static_cast<std::size_t>(n) * 4;
    } else {
        sw->default_target = s4(c, base);
        int n = s4(c, base + 4);
        if (n < 0 || n > 65536) throw std::runtime_error("bad lookupswitch size");
        sw->keys.resize(static_cast<std::size_t>(n));
        sw->targets.resize(static_cast<std::size_t>(n));
        for (int i = 0; i < n; ++i) {
            sw->keys[static_cast<std::size_t>(i)] = s4(c, base + 8 + 8 * static_cast<std::size_t>(i));
            sw->targets[static_cast<std::size_t>(i)] = s4(c, base + 12 + 8 * static_cast<std::size_t>(i));
        }
        next_pc = base + 8 + static_cast<std::size_t>(n) * 8;
    }
    return sw;
}

Value arith(int kind, int type, const Value& a, const Value& b) {
    switch (type) {
        case 0: {  // int
            std::int32_t x = as_int(a), y = as_int(b);
            switch (kind) {
                case 0: return Value(x + y);
                case 1: return Value(x - y);
                case 2: return Value(x * y);
                case 3: return Value(div_i(x, y));
                case 4: return Value(rem_i(x, y));
                default: break;
            }
            break;
        }
        case 1: {  // long
            std::int64_t x = as_long(a), y = as_long(b);
            switch (kind) {
                case 0: return Value(x + y);
                case 1: return Value(x - y);
                case 2: return Value(x * y);
                case 3: return Value(div_l(x, y));
                case 4: return Value(rem_l(x, y));
                default: break;
            }
            break;
        }
        case 2: {  // float
            float x = as_float(a), y = as_float(b);
            switch (kind) {
                case 0: return Value(x + y);
                case 1: return Value(x - y);
                case 2: return Value(x * y);
                case 3: return Value(x / y);
                case 4: return Value(std::fmod(x, y));
                default: break;
            }
            break;
        }
        case 3: {  // double
            double x = as_double(a), y = as_double(b);
            switch (kind) {
                case 0: return Value(x + y);
                case 1: return Value(x - y);
                case 2: return Value(x * y);
                case 3: return Value(x / y);
                case 4: return Value(std::fmod(x, y));
                default: break;
            }
            break;
        }
        default: break;
    }
    throw std::runtime_error("bad arithmetic opcode");
}

Value shift_op(int kind, int type, const Value& a, int s) {
    if (type == 0) {
        std::int32_t x = as_int(a);
        int n = s & 31;
        switch (kind) {
            case 0: return Value(x << n);
            case 1: return Value(x >> n);
            case 2: return Value(static_cast<std::int32_t>(static_cast<std::uint32_t>(x) >> n));
            default: break;
        }
    } else {
        std::int64_t x = as_long(a);
        int n = s & 63;
        switch (kind) {
            case 0: return Value(x << n);
            case 1: return Value(x >> n);
            case 2: return Value(static_cast<std::int64_t>(static_cast<std::uint64_t>(x) >> n));
            default: break;
        }
    }
    throw std::runtime_error("bad shift opcode");
}

Value bit_op(int kind, int type, const Value& a, const Value& b) {
    if (type == 0) {
        std::int32_t x = as_int(a), y = as_int(b);
        switch (kind) {
            case 0: return Value(x & y);
            case 1: return Value(x | y);
            case 2: return Value(x ^ y);
            default: break;
        }
    } else {
        std::int64_t x = as_long(a), y = as_long(b);
        switch (kind) {
            case 0: return Value(x & y);
            case 1: return Value(x | y);
            case 2: return Value(x ^ y);
            default: break;
        }
    }
    throw std::runtime_error("bad bitwise opcode");
}

Value conv_op(int op, const Value& v) {
    switch (op) {
        case 133: return Value(Exec::java_f2_i(as_float(v)));
        case 134: return Value(Exec::java_f2_l(as_float(v)));
        case 135: return Value(static_cast<double>(as_float(v)));
        case 136: return Value(Exec::java_d2_i(as_double(v)));
        case 137: return Value(Exec::java_d2_l(as_double(v)));
        case 138: return Value(static_cast<float>(as_double(v)));
        case 139: return Value(static_cast<std::int32_t>(as_int(v)));
        case 140: return Value(static_cast<std::int64_t>(as_int(v)));
        case 141: return Value(static_cast<float>(as_int(v)));
        case 142: return Value(static_cast<double>(as_int(v)));
        case 143: return Value(static_cast<std::int32_t>(as_long(v)));
        case 144: return Value(static_cast<std::int64_t>(as_long(v)));
        case 145: return Value(static_cast<float>(as_long(v)));
        case 146: return Value(static_cast<double>(as_long(v)));
        case 147: return Value(static_cast<std::int32_t>(static_cast<std::uint16_t>(as_int(v))));
        case 148: return Value(static_cast<std::int32_t>(static_cast<std::int16_t>(as_int(v))));
        default: throw std::runtime_error("bad conversion opcode " + std::to_string(op));
    }
}

int compare_val(int op, const Value& a, const Value& b) {
    switch (op) {
        case 148: {  // lcmp
            std::int64_t x = as_long(a), y = as_long(b);
            return x < y ? -1 : (x > y ? 1 : 0);
        }
        case 149: return cmp_fp(as_float(a), as_float(b), 1);  // fcmpl
        case 150: return cmp_fp(as_float(a), as_float(b), -1); // fcmpg
        case 151: return cmp_fp(as_double(a), as_double(b), 1);
        case 152: return cmp_fp(as_double(a), as_double(b), -1);
        default: return 0;
    }
}

std::shared_ptr<ArrayObj> new_prim_array(int atype, int n) {
    if (n < 0) throw JavaThrow("java/lang/NegativeArraySizeException", std::to_string(n));
    char comp = 'L';
    Value fill = Value::null();
    switch (atype) {
        case 4: comp = 'Z'; fill = Value(static_cast<std::int32_t>(0)); break;
        case 5: comp = 'C'; fill = Value(static_cast<std::int32_t>(0)); break;
        case 6: comp = 'B'; fill = Value(static_cast<std::int32_t>(0)); break;
        case 7: comp = 'S'; fill = Value(static_cast<std::int32_t>(0)); break;
        case 8: comp = 'I'; fill = Value(static_cast<std::int32_t>(0)); break;
        case 9: comp = 'J'; fill = Value(static_cast<std::int64_t>(0)); break;
        case 10: comp = 'F'; fill = Value(0.0f); break;
        case 11: comp = 'D'; fill = Value(0.0); break;
        default: throw std::runtime_error("bad newarray atype " + std::to_string(atype));
    }
    return std::make_shared<ArrayObj>(comp, static_cast<std::size_t>(n), fill);
}

Value multi_array(const std::string& desc, const std::vector<int>& sizes, std::size_t level) {
    if (level >= sizes.size() || sizes[level] < 0) {
        throw JavaThrow("java/lang/NegativeArraySizeException", "multianewarray");
    }
    std::string comp = desc.substr(1);
    if (level + 1 < sizes.size()) {
        auto arr = std::make_shared<ArrayObj>('[', static_cast<std::size_t>(sizes[level]));
        for (auto& e : arr->elements) e = multi_array(comp, sizes, level + 1);
        return Value(arr);
    }
    if (comp[0] == 'L') return Value(std::make_shared<ArrayObj>('L', static_cast<std::size_t>(sizes[level])));
    char prim = comp[0];
    Value fill = (prim == 'J') ? Value(static_cast<std::int64_t>(0))
               : (prim == 'F') ? Value(0.0f)
               : (prim == 'D') ? Value(0.0)
                               : Value(static_cast<std::int32_t>(0));
    return Value(std::make_shared<ArrayObj>(prim, static_cast<std::size_t>(sizes[level]), fill));
}

std::string value_to_string(const Value& v) {
    return java_format::to_utf8(Libraries::str(v));
}

std::size_t target_ip(const DecodedMethod& dm, int byte_pc) {
    if (byte_pc < 0 || static_cast<std::size_t>(byte_pc) >= dm.pc_to_insn.size()) {
        throw std::runtime_error("branch target out of range: " + std::to_string(byte_pc));
    }
    return static_cast<std::size_t>(dm.pc_to_insn[static_cast<std::size_t>(byte_pc)]);
}

Value invoke_dynamic(JMethod& m, std::vector<Value>& stack, std::size_t& sp,
                     std::size_t idx) {
    const auto& cp = m.owner->cp;
    const auto& indy = cp.at(idx);
    const auto& nat = cp.at(indy.b);
    std::string call_name = cp_utf8(cp, nat.a);
    std::string call_desc = cp_utf8(cp, nat.b);
    auto params = ClassParser::param_descs(call_desc);
    std::vector<Value> args(params.size());
    for (std::size_t i = params.size(); i > 0; --i) args[i - 1] = stack[--sp];

    const auto& bsms = m.owner->bootstrap_methods;
    std::size_t bsm_idx = static_cast<std::size_t>(indy.a);
    if (bsm_idx >= bsms.size()) throw std::runtime_error("missing BootstrapMethods for invokedynamic");
    const auto& bsm = bsms[bsm_idx];
    std::size_t mh_idx = static_cast<std::size_t>(bsm[0]);
    std::size_t mr_idx = static_cast<std::size_t>(cp.at(mh_idx).b);
    const auto& mr = cp.at(mr_idx);
    std::string bsm_owner = ClassParser::class_name(cp, mr.a);
    const auto& bsm_nat = cp.at(mr.b);
    std::string bsm_name = cp_utf8(cp, bsm_nat.a);

    if (bsm_owner == "java/lang/invoke/StringConcatFactory") {
        if (bsm_name == "makeConcat") {
            std::string out;
            for (const auto& a : args) out += value_to_string(a);
            stack[sp++] = make_jstring(java_format::from_utf8(out));
            return Value::null();
        }
        if (bsm_name == "makeConcatWithConstants") {
            std::u16string recipe = java_format::from_utf8(cp_utf8(cp, static_cast<std::size_t>(bsm[1])));
            std::u16string out;
            std::size_t arg_i = 0, const_i = 2;
            for (char16_t ch : recipe) {
                if (ch == 0x0001) out += Libraries::str(args.at(arg_i++));
                else if (ch == 0x0002) {
                    auto c = ClassParser::constant(cp, static_cast<std::size_t>(bsm[const_i++]));
                    out += Libraries::str(c);
                } else {
                    out.push_back(ch);
                }
            }
            stack[sp++] = make_jstring(std::move(out));
            return Value::null();
        }
    }
    if (bsm_owner == "java/lang/invoke/LambdaMetafactory" && bsm_name == "metafactory") {
        std::size_t impl_mh = static_cast<std::size_t>(bsm[2]);
        std::size_t impl_mr = static_cast<std::size_t>(cp.at(impl_mh).b);
        const auto& impl_ref = cp.at(impl_mr);
        const auto& impl_nat = cp.at(impl_ref.b);
        auto lam = std::make_shared<JLambda>();
        lam->sam_name = call_name;
        lam->sam_desc = cp_utf8(cp, static_cast<std::size_t>(bsm[1]));
        lam->target_owner = ClassParser::class_name(cp, impl_ref.a);
        lam->target_name = cp_utf8(cp, impl_nat.a);
        lam->target_desc = cp_utf8(cp, impl_nat.b);
        lam->captured = args;
        stack[sp++] = Value(lam);
        return Value::null();
    }
    throw std::runtime_error("invokedynamic bootstrap not supported: " + bsm_owner + "." + bsm_name);
}

}  // namespace

JClass* ClassRef::resolve(Vm& vm) {
    JClass* c = resolved.load(std::memory_order_acquire);
    if (!c) {
        c = vm.class_table().get(name);
        resolved.store(c, std::memory_order_release);
    }
    return c;
}

std::int32_t Exec::java_f2_i(float x) { return java_d2_i(x); }
std::int64_t Exec::java_f2_l(float x) { return java_d2_l(x); }
std::int32_t Exec::java_d2_i(double x) {
    if (std::isnan(x)) return 0;
    if (x >= static_cast<double>(std::numeric_limits<std::int32_t>::max())) return std::numeric_limits<std::int32_t>::max();
    if (x <= static_cast<double>(std::numeric_limits<std::int32_t>::min())) return std::numeric_limits<std::int32_t>::min();
    return static_cast<std::int32_t>(x);
}
std::int64_t Exec::java_d2_l(double x) {
    if (std::isnan(x)) return 0;
    if (x >= static_cast<double>(std::numeric_limits<std::int64_t>::max())) return std::numeric_limits<std::int64_t>::max();
    if (x <= static_cast<double>(std::numeric_limits<std::int64_t>::min())) return std::numeric_limits<std::int64_t>::min();
    return static_cast<std::int64_t>(x);
}

std::shared_ptr<DecodedMethod> Exec::get_or_decode(Vm& vm, JMethod& m) {
    if (m.decoded_code) return std::static_pointer_cast<DecodedMethod>(m.decoded_code);
    if (!m.owner) throw std::runtime_error("method has no owner");
    auto dm = std::make_shared<DecodedMethod>();
    dm->cp_objects.resize(m.owner->cp.size());
    const auto& c = m.code;
    dm->pc_to_insn.assign(c.size() + 1, 0);

    std::size_t pc = 0;
    auto emit = [&](int op, int a1 = 0, int a2 = 0, int a3 = 0, int target = 0,
                    std::shared_ptr<void> obj = {}) {
        DecodedInsn ins;
        ins.op = op;
        ins.byte_pc = static_cast<int>(pc);
        ins.arg1 = a1;
        ins.arg2 = a2;
        ins.arg3 = a3;
        ins.target = target;
        ins.obj = std::move(obj);
        dm->pc_to_insn[pc] = static_cast<int>(dm->insns.size());
        dm->insns.push_back(std::move(ins));
    };

    while (pc < c.size()) {
        const int op = c[pc];
        std::size_t next = pc + 1;
        switch (op) {
            case 0: case 1: case 2: case 3: case 4: case 5: case 6: case 7: case 8:
            case 9: case 10: case 11: case 12: case 13: case 14: case 15:
            case 26: case 27: case 28: case 29: case 30: case 31: case 32: case 33: case 34: case 35:
            case 36: case 37: case 38: case 39: case 40: case 41: case 42: case 43: case 44: case 45:
            case 46: case 47: case 48: case 49: case 50: case 51: case 52: case 53:
            case 54: case 55: case 56: case 57: case 58: case 59: case 60: case 61: case 62: case 63:
            case 64: case 65: case 66: case 67: case 68: case 69: case 70: case 71: case 72: case 73:
            case 74: case 75: case 76: case 77: case 78:
            case 79: case 80: case 81: case 82: case 83: case 84: case 85: case 86:
            case 87: case 88: case 89: case 90: case 91: case 92: case 93: case 94: case 95:
            case 96: case 97: case 98: case 99: case 100: case 101: case 102: case 103:
            case 104: case 105: case 106: case 107: case 108: case 109: case 110: case 111:
            case 112: case 113: case 114: case 115:
            case 116: case 117: case 118: case 119:
            case 120: case 121: case 122: case 123: case 124: case 125:
            case 126: case 127: case 128: case 129: case 130: case 131:
            case 133: case 134: case 135: case 136: case 137: case 138: case 139:
            case 140: case 141: case 142: case 143: case 144: case 145: case 146: case 147: case 148:
            case 149: case 150: case 151: case 152:
            case 172: case 173: case 174: case 175: case 176: case 177:
            case 190: case 191: case 194: case 195:
                emit(op);
                break;
            case 16:  // bipush
                emit(op, static_cast<std::int8_t>(c[pc + 1]));
                next = pc + 2;
                break;
            case 17:  // sipush
                emit(op, s2(c, pc + 1));
                next = pc + 3;
                break;
            case 18:  // ldc
            case 19:  // ldc_w
            case 20: { // ldc2_w
                std::size_t idx = op == 18 ? c[pc + 1] : u2(c, pc + 1);
                emit(OP_LDC, static_cast<int>(idx), 0, 0, 0,
                     std::static_pointer_cast<void>(std::make_shared<Value>(make_const(m.owner->cp, idx))));
                next = pc + (op == 18 ? 2 : 3);
                break;
            }
            case 21: case 22: case 23: case 24: case 25:  // iload..aload
            case 54: case 55: case 56: case 57: case 58:  // istore..astore
            case 169:                                      // ret
                emit(op == 21 || op == 22 || op == 23 || op == 24 || op == 25 ? OP_LOAD : OP_STORE,
                     c[pc + 1]);
                next = pc + 2;
                break;
            case 132:  // iinc
                emit(op, c[pc + 1], static_cast<std::int8_t>(c[pc + 2]));
                next = pc + 3;
                break;
            case 153: case 154: case 155: case 156: case 157: case 158:
            case 159: case 160: case 161: case 162: case 163: case 164:
            case 165: case 166: case 167: case 168:
            case 198: case 199:
                emit(op, 0, 0, 0, static_cast<int>(pc) + s2(c, pc + 1));
                next = pc + 3;
                break;
            case 170: case 171:
                emit(op, 0, 0, 0, 0, std::static_pointer_cast<void>(make_switch(c, pc, op, next)));
                break;
            case 178: case 179: case 180: case 181:
                emit(op, 0, 0, 0, 0, std::static_pointer_cast<void>(get_field_ref(*dm, m, u2(c, pc + 1))));
                next = pc + 3;
                break;
            case 182: case 183: case 184: case 185:
                emit(op, 0, 0, 0, 0, std::static_pointer_cast<void>(get_member_ref(*dm, m, u2(c, pc + 1))));
                next = pc + 3;
                break;
            case 186:
                emit(op, u2(c, pc + 1));
                next = pc + 5;
                break;
            case 187: case 192: case 193:
                emit(op, 0, 0, 0, 0, std::static_pointer_cast<void>(get_class_ref(*dm, m, u2(c, pc + 1))));
                next = pc + 3;
                break;
            case 188: case 189:
                emit(op, c[pc + 1]);
                next = pc + 2;
                break;
            case 196: {  // wide
                int sub = c[pc + 1];
                int idx = u2(c, pc + 2);
                int inc = (sub == 132) ? s2(c, pc + 4) : 0;
                emit(op, sub, idx, inc);
                next = pc + (sub == 132 ? 6 : 4);
                break;
            }
            case 197:  // multianewarray
                emit(op, u2(c, pc + 1), c[pc + 3]);
                next = pc + 4;
                break;
            case 200: case 201:  // goto_w, jsr_w
                emit(op, 0, 0, 0, static_cast<int>(pc) + s4(c, pc + 1));
                next = pc + 5;
                break;
            default:
                throw std::runtime_error("bad opcode " + std::to_string(op) + " at pc " + std::to_string(pc));
        }
        pc = next;
    }
    // Fill trailing pc_to_insn entries with the last instruction index.
    for (std::size_t i = pc; i < dm->pc_to_insn.size(); ++i) {
        dm->pc_to_insn[i] = dm->insns.empty() ? 0 : static_cast<int>(dm->insns.size() - 1);
    }
    m.decoded_code = dm;
    return dm;
}

Value Exec::run(Vm& vm, JMethod* m, std::vector<Value> locals) {
    auto dm = std::static_pointer_cast<DecodedMethod>(m->decoded_code);
    if (!dm) dm = get_or_decode(vm, *m);
    const auto& insns = dm->insns;
    std::vector<Value> stack(static_cast<std::size_t>(std::max(m->max_stack + 4, 16)));
    std::size_t sp = 0;
    std::size_t ip = 0;

    Value sync_obj;
    if (m->is_synchronized) {
        if (m->is_static && m->owner) {
            sync_obj = Value(JClassObj::of(m->owner->name, m->owner->is_interface));
        } else if (!locals.empty()) {
            sync_obj = locals[0];
        }
        if (!sync_obj.is_null()) {
            Monitors::enter(sync_obj);
            ++Vm::monitor_depth;
        }
    }

    try {
        for (;;) {
            if (vm.stopped()) throw JavaThrow("java/lang/VirtualMachineError", "VM stopped");
            try {
                for (;;) {
                    const auto& ins = insns.at(ip);
                    const int op = ins.op;
                    switch (op) {
                        case OP_ICONST: stack[sp++] = Value(static_cast<std::int32_t>(ins.arg1)); ++ip; break;
                        case OP_LOAD: stack[sp++] = locals.at(static_cast<std::size_t>(ins.arg1)); ++ip; break;
                        case OP_STORE: locals.at(static_cast<std::size_t>(ins.arg1)) = stack[--sp]; ++ip; break;
                        case OP_LDC: stack[sp++] = *std::static_pointer_cast<Value>(ins.obj); ++ip; break;

                        case 0: ++ip; break;  // nop
                        case 1: stack[sp++] = Value::null(); ++ip; break;  // aconst_null
                        case 2: case 3: case 4: case 5: case 6: case 7: case 8:
                            stack[sp++] = Value(static_cast<std::int32_t>(op - 3)); ++ip; break;  // iconst_m1..5
                        case 9: case 10:
                            stack[sp++] = Value(static_cast<std::int64_t>(op - 9)); ++ip; break;  // lconst_0,1
                        case 11: case 12: case 13:
                            stack[sp++] = Value(static_cast<float>(op - 11)); ++ip; break;
                        case 14: case 15:
                            stack[sp++] = Value(static_cast<double>(op - 14)); ++ip; break;
                        case 16: case 17:
                            stack[sp++] = Value(static_cast<std::int32_t>(ins.arg1)); ++ip; break;

                        case 18: case 19: case 20:
                            stack[sp++] = *std::static_pointer_cast<Value>(ins.obj); ++ip; break;

                        // local loads
                        case 21: case 22: case 23: case 24: case 25:
                            stack[sp++] = locals.at(static_cast<std::size_t>(ins.arg1)); ++ip; break;
                        case 26: case 27: case 28: case 29:
                            stack[sp++] = locals.at(static_cast<std::size_t>(op - 26)); ++ip; break;  // iload_0..3
                        case 30: case 31: case 32: case 33:
                            stack[sp++] = locals.at(static_cast<std::size_t>(op - 30)); ++ip; break;  // lload_0..3
                        case 34: case 35: case 36: case 37:
                            stack[sp++] = locals.at(static_cast<std::size_t>(op - 34)); ++ip; break;  // fload_0..3
                        case 38: case 39: case 40: case 41:
                            stack[sp++] = locals.at(static_cast<std::size_t>(op - 38)); ++ip; break;  // dload_0..3
                        case 42: case 43: case 44: case 45:
                            stack[sp++] = locals.at(static_cast<std::size_t>(op - 42)); ++ip; break;  // aload_0..3

                        // local stores
                        case 54: case 55: case 56: case 57: case 58:
                            locals.at(static_cast<std::size_t>(ins.arg1)) = stack[--sp]; ++ip; break;
                        case 59: case 60: case 61: case 62:
                            locals.at(static_cast<std::size_t>(op - 59)) = stack[--sp]; ++ip; break;  // istore_0..3
                        case 63: case 64: case 65: case 66:
                            locals.at(static_cast<std::size_t>(op - 63)) = stack[--sp]; ++ip; break;  // lstore_0..3
                        case 67: case 68: case 69: case 70:
                            locals.at(static_cast<std::size_t>(op - 67)) = stack[--sp]; ++ip; break;  // fstore_0..3
                        case 71: case 72: case 73: case 74:
                            locals.at(static_cast<std::size_t>(op - 71)) = stack[--sp]; ++ip; break;  // dstore_0..3
                        case 75: case 76: case 77: case 78:
                            locals.at(static_cast<std::size_t>(op - 75)) = stack[--sp]; ++ip; break;  // astore_0..3
                        case 196: {  // wide
                            int sub = ins.arg1;
                            std::size_t idx = static_cast<std::size_t>(ins.arg2);
                            if (sub >= 21 && sub <= 25) stack[sp++] = locals.at(idx);
                            else if (sub >= 54 && sub <= 58) locals.at(idx) = stack[--sp];
                            else if (sub == 132) {
                                locals.at(idx) = Value(as_int(locals.at(idx)) + ins.arg3);
                            } else if (sub == 169) {
                                ip = static_cast<std::size_t>(dm->pc_to_insn.at(as_int(locals.at(idx))));
                                break;
                            } else {
                                throw std::runtime_error("unsupported wide opcode " + std::to_string(sub));
                            }
                            ++ip;
                            break;
                        }
                        case 132:  // iinc
                            locals.at(static_cast<std::size_t>(ins.arg1)) =
                                Value(as_int(locals.at(static_cast<std::size_t>(ins.arg1))) + ins.arg2);
                            ++ip;
                            break;

                        // array loads
                        case 46: case 47: case 48: case 49: case 50: case 51: case 52: case 53: {
                            int i = as_int(stack[--sp]);
                            auto obj = stack[--sp];
                            if (obj.is_null()) throw JavaThrow("java/lang/NullPointerException", "array load");
                            auto* a = dynamic_cast<ArrayObj*>(obj.as_ref().get());
                            if (!a) throw JavaThrow("java/lang/ArrayStoreException", "not an array");
                            if (i < 0 || static_cast<std::size_t>(i) >= a->length()) {
                                throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", std::to_string(i));
                            }
                            Value v = a->elements[static_cast<std::size_t>(i)];
                            if (op == 51 || op == 52 || op == 53) v = Value(as_int(v));  // byte/char/short -> int
                            stack[sp++] = v;
                            ++ip;
                            break;
                        }
                        // array stores
                        case 79: case 80: case 81: case 82: case 83: case 84: case 85: case 86: {
                            Value v = stack[--sp];
                            int i = as_int(stack[--sp]);
                            auto obj = stack[--sp];
                            if (obj.is_null()) throw JavaThrow("java/lang/NullPointerException", "array store");
                            auto* a = dynamic_cast<ArrayObj*>(obj.as_ref().get());
                            if (!a) throw JavaThrow("java/lang/ArrayStoreException", "not an array");
                            if (i < 0 || static_cast<std::size_t>(i) >= a->length()) {
                                throw JavaThrow("java/lang/ArrayIndexOutOfBoundsException", std::to_string(i));
                            }
                            a->elements[static_cast<std::size_t>(i)] = v;
                            ++ip;
                            break;
                        }

                        // stack manipulation
                        case 87: --sp; ++ip; break;  // pop
                        case 88: {  // pop2
                            Value v = stack[--sp];
                            if (!is_cat2(v)) --sp;
                            ++ip;
                            break;
                        }
                        case 89: stack[sp] = stack[sp - 1]; ++sp; ++ip; break;  // dup
                        case 90: {  // dup_x1
                            Value v1 = stack[--sp], v2 = stack[--sp];
                            stack[sp++] = v1; stack[sp++] = v2; stack[sp++] = v1;
                            ++ip; break;
                        }
                        case 91: {  // dup_x2
                            Value v1 = stack[--sp], v2 = stack[--sp];
                            if (is_cat2(v2)) {
                                stack[sp++] = v1; stack[sp++] = v2; stack[sp++] = v1;
                            } else {
                                Value v3 = stack[--sp];
                                stack[sp++] = v1; stack[sp++] = v3; stack[sp++] = v2; stack[sp++] = v1;
                            }
                            ++ip; break;
                        }
                        case 92: {  // dup2
                            Value v1 = stack[--sp];
                            if (is_cat2(v1)) { stack[sp++] = v1; stack[sp++] = v1; }
                            else { Value v2 = stack[--sp]; stack[sp++] = v2; stack[sp++] = v1;
                                   stack[sp++] = v2; stack[sp++] = v1; }
                            ++ip; break;
                        }
                        case 93: {  // dup2_x1
                            Value v1 = stack[--sp];
                            if (is_cat2(v1)) {
                                Value v2 = stack[--sp];
                                stack[sp++] = v1; stack[sp++] = v2; stack[sp++] = v1;
                            } else {
                                Value v2 = stack[--sp], v3 = stack[--sp];
                                stack[sp++] = v2; stack[sp++] = v1; stack[sp++] = v3;
                                stack[sp++] = v2; stack[sp++] = v1;
                            }
                            ++ip; break;
                        }
                        case 94: {  // dup2_x2
                            Value v1 = stack[--sp];
                            if (is_cat2(v1)) {
                                Value v2 = stack[--sp];
                                if (is_cat2(v2)) { stack[sp++] = v1; stack[sp++] = v2; stack[sp++] = v1; }
                                else { Value v3 = stack[--sp]; stack[sp++] = v1; stack[sp++] = v3;
                                       stack[sp++] = v2; stack[sp++] = v1; }
                            } else {
                                Value v2 = stack[--sp], v3 = stack[--sp];
                                if (is_cat2(v3)) { stack[sp++] = v2; stack[sp++] = v1;
                                                   stack[sp++] = v3; stack[sp++] = v2; stack[sp++] = v1; }
                                else { Value v4 = stack[--sp]; stack[sp++] = v2; stack[sp++] = v1;
                                       stack[sp++] = v4; stack[sp++] = v3; stack[sp++] = v2; stack[sp++] = v1; }
                            }
                            ++ip; break;
                        }
                        case 95: {  // swap
                            Value v1 = stack[--sp], v2 = stack[--sp];
                            stack[sp++] = v1; stack[sp++] = v2;
                            ++ip; break;
                        }

                        // arithmetic
                        case 96: case 97: case 98: case 99: case 100:
                        case 101: case 102: case 103: case 104: case 105:
                        case 106: case 107: case 108: case 109: case 110:
                        case 111: case 112: case 113: case 114: case 115: {
                            int k = (op - 96) / 4, t = (op - 96) % 4;
                            Value b = stack[--sp], a = stack[--sp];
                            stack[sp++] = arith(k, t, a, b);
                            ++ip; break;
                        }
                        case 116: case 117: case 118: case 119: {  // ineg, lneg, fneg, dneg
                            int t = op - 116;
                            Value a = stack[--sp];
                            switch (t) {
                                case 0: stack[sp++] = Value(-as_int(a)); break;
                                case 1: stack[sp++] = Value(-as_long(a)); break;
                                case 2: stack[sp++] = Value(-as_float(a)); break;
                                default: stack[sp++] = Value(-as_double(a)); break;
                            }
                            ++ip; break;
                        }
                        case 120: case 121: case 122: case 123: case 124: case 125: {
                            int sh = as_int(stack[--sp]);
                            Value a = stack[--sp];
                            stack[sp++] = shift_op((op - 120) / 2, (op - 120) % 2, a, sh);
                            ++ip; break;
                        }
                        case 126: case 127: case 128: case 129: case 130: case 131: {
                            Value b = stack[--sp], a = stack[--sp];
                            stack[sp++] = bit_op((op - 126) / 2, (op - 126) % 2, a, b);
                            ++ip; break;
                        }
                        case 133: case 134: case 135: case 136: case 137: case 138:
                        case 139: case 140: case 141: case 142: case 143: case 144:
                        case 145: case 146: case 147: case 148:
                            stack[sp - 1] = conv_op(op, stack[sp - 1]);
                            ++ip; break;
                        case 149: case 150: case 151: case 152: {
                            Value b = stack[--sp], a = stack[--sp];
                            stack[sp++] = Value(compare_val(op, a, b));
                            ++ip; break;
                        }

                        // branches
                        case 153: case 154: case 155: case 156: case 157: case 158: {
                            int v = as_int(stack[--sp]);
                            ip = cmp_i(op - 153, v, 0) ? target_ip(*dm, ins.target) : ip + 1;
                            break;
                        }
                        case 159: case 160: case 161: case 162: case 163: case 164: {
                            int b = as_int(stack[--sp]), a = as_int(stack[--sp]);
                            ip = cmp_i(op - 159, a, b) ? target_ip(*dm, ins.target) : ip + 1;
                            break;
                        }
                        case 165: case 166: {  // if_acmpeq, if_acmpne
                            Value b = stack[--sp], a = stack[--sp];
                            bool eq = value_equal(a, b);
                            ip = (eq == (op == 165)) ? target_ip(*dm, ins.target) : ip + 1;
                            break;
                        }
                        case 167: case 200:  // goto, goto_w
                            ip = target_ip(*dm, ins.target); break;
                        case 168: case 201:  // jsr, jsr_w
                            stack[sp++] = Value(static_cast<std::int32_t>(ins.byte_pc + (op == 168 ? 3 : 5)));
                            ip = target_ip(*dm, ins.target); break;
                        case 169:  // ret
                            ip = static_cast<std::size_t>(dm->pc_to_insn.at(
                                as_int(locals.at(static_cast<std::size_t>(ins.arg1)))));
                            break;
                        case 170: case 171: {  // tableswitch, lookupswitch
                            auto* sw = static_cast<SwitchData*>(ins.obj.get());
                            int key = as_int(stack[--sp]);
                            int target = sw->default_target;
                            if (op == 170) {
                                if (key >= sw->low && key <= sw->high) {
                                    target = sw->targets[static_cast<std::size_t>(key - sw->low)];
                                }
                            } else {
                                for (std::size_t i = 0; i < sw->keys.size(); ++i) {
                                    if (sw->keys[i] == key) { target = sw->targets[i]; break; }
                                }
                            }
                            ip = target_ip(*dm, target);
                            break;
                        }
                        case 198: case 199: {  // ifnull, ifnonnull
                            Value v = stack[--sp];
                            ip = (v.is_null() == (op == 198)) ? target_ip(*dm, ins.target) : ip + 1;
                            break;
                        }

                        // returns
                        case 172: case 173: case 174: case 175: case 176:
                            return stack[--sp];
                        case 177:
                            return Value::null();

                        // fields
                        case 178: {  // getstatic
                            auto* fr = static_cast<FieldRef*>(ins.obj.get());
                            if (!fr->static_resolved) {
                                Vm::StaticFieldRef sref;
                                if (vm.resolve_static_field(fr->owner, fr->name, fr->desc, sref) &&
                                    sref.fully_init) {
                                    fr->static_decl = sref.decl;
                                    fr->static_key = sref.key;
                                    fr->static_is_typed = sref.is_typed;
                                    fr->static_slot_index = sref.slot_index;
                                    fr->static_resolved = true;
                                }
                            }
                            if (fr->static_resolved) {
                                if (fr->static_slot_index >= 0) {
                                    stack[sp++] = fr->static_decl->static_slots[
                                        static_cast<std::size_t>(fr->static_slot_index)];
                                } else if (fr->static_is_typed) {
                                    auto it = fr->static_decl->typed_statics.find(fr->static_key);
                                    stack[sp++] = it == fr->static_decl->typed_statics.end()
                                                      ? Value::null() : it->second;
                                } else {
                                    auto it = fr->static_decl->statics.find(fr->static_key);
                                    stack[sp++] = it == fr->static_decl->statics.end()
                                                      ? Value::null() : it->second;
                                }
                            } else {
                                stack[sp++] = vm.get_static(fr->owner, fr->name, fr->desc);
                            }
                            ++ip; break;
                        }
                        case 179: {  // putstatic
                            auto* fr = static_cast<FieldRef*>(ins.obj.get());
                            Value v = stack[--sp];
                            if (!fr->static_resolved) {
                                Vm::StaticFieldRef sref;
                                if (vm.resolve_static_field(fr->owner, fr->name, fr->desc, sref) &&
                                    sref.fully_init) {
                                    fr->static_decl = sref.decl;
                                    fr->static_key = sref.key;
                                    fr->static_is_typed = sref.is_typed;
                                    fr->static_slot_index = sref.slot_index;
                                    fr->static_resolved = true;
                                }
                            }
                            if (fr->static_resolved) {
                                if (fr->static_slot_index >= 0) {
                                    fr->static_decl->static_slots[
                                        static_cast<std::size_t>(fr->static_slot_index)] = v;
                                } else if (fr->static_is_typed) {
                                    fr->static_decl->typed_statics[fr->static_key] = v;
                                }
                                fr->static_decl->statics[fr->name] = v;
                            } else {
                                vm.put_static(fr->owner, fr->name, fr->desc, v);
                            }
                            ++ip; break;
                        }
                        case 180: {  // getfield
                            auto* fr = static_cast<FieldRef*>(ins.obj.get());
                            if (!fr->decl_resolved) {
                                fr->decl_owner = vm.resolve_field_owner(fr->owner, fr->name, fr->desc);
                                fr->scoped_key = fr->decl_owner.empty()
                                    ? std::string() : Vm::scoped_field_key(fr->decl_owner, fr->name, fr->desc);
                                fr->slot_index = vm.resolve_field_slot(fr->decl_owner, fr->scoped_key);
                                fr->decl_resolved = true;
                            }
                            Value recv = stack[sp - 1];
                            if (recv.is_null()) throw JavaThrow("java/lang/NullPointerException", fr->name);
                            auto* jo = dynamic_cast<JObject*>(recv.as_ref().get());
                            if (!jo) throw JavaThrow("java/lang/NoSuchFieldError", fr->name);
                            stack[sp - 1] = jo->get_field(fr->scoped_key, fr->fallback_key,
                                                          fr->slot_index, fr->name);
                            ++ip; break;
                        }
                        case 181: {  // putfield
                            auto* fr = static_cast<FieldRef*>(ins.obj.get());
                            if (!fr->decl_resolved) {
                                fr->decl_owner = vm.resolve_field_owner(fr->owner, fr->name, fr->desc);
                                fr->scoped_key = fr->decl_owner.empty()
                                    ? std::string() : Vm::scoped_field_key(fr->decl_owner, fr->name, fr->desc);
                                fr->slot_index = vm.resolve_field_slot(fr->decl_owner, fr->scoped_key);
                                fr->decl_resolved = true;
                            }
                            Value v = stack[--sp];
                            Value recv = stack[--sp];
                            if (recv.is_null()) throw JavaThrow("java/lang/NullPointerException", fr->name);
                            auto* jo = dynamic_cast<JObject*>(recv.as_ref().get());
                            if (!jo) throw JavaThrow("java/lang/NoSuchFieldError", fr->name);
                            jo->set_field(fr->scoped_key.empty() ? fr->fallback_key : fr->scoped_key,
                                          v, fr->slot_index);
                            ++ip; break;
                        }

                        // method invocations
                        case 182: case 183: case 184: case 185: {
                            auto* mr = static_cast<MemberRef*>(ins.obj.get());
                            std::size_t n_args = mr->params.size();
                            std::vector<Value> args(n_args);
                            for (std::size_t i = n_args; i > 0; --i) args[i - 1] = stack[--sp];
                            Value result;
                            if (op == 184) {
                                result = vm.invoke_static_internal(mr->owner, mr->name, mr->desc, args);
                            } else {
                                Value recv = stack[--sp];
                                if (op == 183 && mr->name == "<init>" && recv.is_ref() &&
                                    dynamic_cast<UninitObj*>(recv.as_ref().get())) {
                                    auto* u = static_cast<UninitObj*>(recv.as_ref().get());
                                    Value host = HostBridge::new_library(vm, u->class_name, mr->desc, args);
                                    Vm::replace_ref(stack, sp, locals, recv, host);
                                } else {
                                    result = vm.invoke_virtual_internal(op, recv, mr->owner,
                                                                        mr->name, mr->desc, args);
                                }
                            }
                            if (!mr->returns_void) stack[sp++] = result;
                            ++ip; break;
                        }
                        case 186:
                            invoke_dynamic(*m, stack, sp, static_cast<std::size_t>(ins.arg1));
                            ++ip; break;

                        // object/array allocation and checks
                        case 187: {  // new
                            auto* cr = static_cast<ClassRef*>(ins.obj.get());
                            JClass* k = cr->resolve(vm);
                            if (k) {
                                vm.ensure_init(k);
                                stack[sp++] = Value(vm.new_object(k->shared_from_this()));
                            } else {
                                stack[sp++] = Value(std::make_shared<UninitObj>(cr->name));
                            }
                            ++ip; break;
                        }
                        case 188: {  // newarray
                            int n = as_int(stack[--sp]);
                            stack[sp++] = Value(new_prim_array(ins.arg1, n));
                            ++ip; break;
                        }
                        case 189: {  // anewarray
                            int n = as_int(stack[--sp]);
                            if (n < 0) throw JavaThrow("java/lang/NegativeArraySizeException", std::to_string(n));
                            stack[sp++] = Value(std::make_shared<ArrayObj>('L', static_cast<std::size_t>(n)));
                            ++ip; break;
                        }
                        case 190: {  // arraylength
                            Value a = stack[--sp];
                            if (a.is_null()) throw JavaThrow("java/lang/NullPointerException", "arraylength");
                            auto* arr = dynamic_cast<ArrayObj*>(a.as_ref().get());
                            if (!arr) throw JavaThrow("java/lang/ArrayStoreException", "not an array");
                            stack[sp++] = Value(static_cast<std::int32_t>(arr->length()));
                            ++ip; break;
                        }
                        case 191: {  // athrow
                            Value e = stack[--sp];
                            if (e.is_null()) throw JavaThrow("java/lang/NullPointerException", "athrow");
                            throw make_java_throw(e);
                        }
                        case 192: {  // checkcast
                            auto* cr = static_cast<ClassRef*>(ins.obj.get());
                            Value o = stack[sp - 1];
                            if (!o.is_null() && !vm.is_instance(o, cr->name)) {
                                throw JavaThrow("java/lang/ClassCastException", cr->name);
                            }
                            ++ip; break;
                        }
                        case 193: {  // instanceof
                            auto* cr = static_cast<ClassRef*>(ins.obj.get());
                            Value o = stack[--sp];
                            stack[sp++] = Value(static_cast<std::int32_t>(
                                !o.is_null() && vm.is_instance(o, cr->name)));
                            ++ip; break;
                        }
                        case 194: Monitors::enter(stack[--sp]); ++Vm::monitor_depth; ++ip; break;
                        case 195:
                            Monitors::exit(stack[--sp]);
                            if (Vm::monitor_depth > 0) --Vm::monitor_depth;
                            ++ip; break;
                        case 197: {  // multianewarray
                            auto* cr = static_cast<ClassRef*>(ins.obj.get());
                            int dims = ins.arg2;
                            std::vector<int> sizes(static_cast<std::size_t>(dims));
                            for (int i = dims - 1; i >= 0; --i) sizes[static_cast<std::size_t>(i)] = as_int(stack[--sp]);
                            stack[sp++] = multi_array(cr->name, sizes, 0);
                            ++ip; break;
                        }
                        default:
                            throw std::runtime_error("unsupported opcode " + std::to_string(op) +
                                                     " at pc " + std::to_string(ins.byte_pc));
                    }
                }
            } catch (const JavaThrow& t) {
                Value ex = t.obj();
                if (ex.is_null()) {
                    ex = Value(std::make_shared<JThrowableObj>(t.class_name(), t.message()));
                }
                int ipc = ip < insns.size() ? insns[ip].byte_pc : 0;
                int h = vm.find_handler(m, ipc, ex);
                if (h < 0) {
                    JavaThrow jt = t;
                    jt.set_obj(ex);
                    if (jt.detail().empty()) {
                        jt.set_detail(m->owner->name + "." + m->name + m->desc + " (pc=" +
                                      std::to_string(ipc) + ")");
                        Vm::log(std::string("[VM] Uncaught ") + jt.what() + " at " + jt.detail());
                    }
                    jt.add_frame(m->owner->name + "." + m->name + m->desc + " (pc=" +
                                 std::to_string(ipc) + ")");
                    throw jt;
                }
                sp = 0;
                stack[sp++] = ex;
                ip = target_ip(*dm, h);
            }
        }
    } catch (...) {
        if (!sync_obj.is_null()) {
            if (Vm::monitor_depth > 0) --Vm::monitor_depth;
            Monitors::exit(sync_obj);
        }
        throw;
    }
    if (!sync_obj.is_null()) {
        if (Vm::monitor_depth > 0) --Vm::monitor_depth;
        Monitors::exit(sync_obj);
    }
    return Value::null();
}

}  // namespace microemu::interp
