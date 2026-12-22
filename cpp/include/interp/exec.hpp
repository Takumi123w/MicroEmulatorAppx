// Port of uwp-template/Interp/Exec.cs: bytecode decoder and interpreter loop.
// Superinstruction fusion and the Thumb-2 JIT hooks are not part of this port; the decoder emits
// one instruction per JVM bytecode and the loop executes standard JVM semantics directly.
#pragma once

#include <array>
#include <atomic>
#include <cstdint>
#include <memory>
#include <mutex>
#include <string>
#include <vector>

#include "interp/runtime_objects.hpp"

namespace microemu::interp {

class Vm;

struct SwitchData {
    int low = 0;
    int high = 0;
    int default_target = 0;
    std::vector<int> keys;
    std::vector<int> targets;
};

// Resolved constant-pool references shared by all instructions that use the same cp index.
struct FieldRef {
    std::string owner, name, desc;
    std::string decl_owner, scoped_key, fallback_key;
    int slot_index = -1;
    bool decl_resolved = false;

    JClass* static_decl = nullptr;
    std::string static_key;
    bool static_is_typed = false;
    int static_slot_index = -1;
    bool static_resolved = false;
};

struct MemberRef {
    std::string owner, name, desc;
    std::vector<std::string> params;
    bool returns_void = false;
    JMethod* cached_static = nullptr;
    bool static_checked = false;

    std::array<JClass*, 4> poly_cls{};
    std::array<JMethod*, 4> poly_method{};
    std::atomic<int> poly_count{0};
    int poly_next = 0;
    std::mutex poly_mutex;

    JMethod* cached_special = nullptr;
    bool special_checked = false;
    int gfx_op = 0;  // 0 = unresolved, -1 = not a fast Graphics op, >0 = HostOp
};

struct ClassRef {
    std::string name;
    std::atomic<JClass*> resolved{nullptr};
    JClass* resolve(Vm& vm);
};

struct DecodedInsn {
    int op = 0;       // JVM opcode, or 256+ for internal normalized forms
    int byte_pc = 0;
    int arg1 = 0;
    int arg2 = 0;
    int arg3 = 0;
    int target = 0;
    std::shared_ptr<void> obj;  // FieldRef, MemberRef, ClassRef or SwitchData
};

struct DecodedMethod {
    std::vector<DecodedInsn> insns;
    std::vector<int> pc_to_insn;
    // Resolved constant-pool references indexed by cp index (FieldRef/MemberRef/ClassRef/SwitchData).
    std::vector<std::shared_ptr<void>> cp_objects;
};

class Exec {
public:
    static constexpr int OP_ICONST = 256;
    static constexpr int OP_LOAD = 257;
    static constexpr int OP_STORE = 258;
    static constexpr int OP_LDC = 259;

    // Locals is the caller's operand local frame (including receiver and arguments).
    static Value run(Vm& vm, JMethod* m, std::vector<Value> locals);
    static std::shared_ptr<DecodedMethod> get_or_decode(Vm& vm, JMethod& m);

    // JVM numeric conversions and comparisons shared with the JIT/bridge ports.
    static std::int32_t java_f2_i(float x);
    static std::int64_t java_f2_l(float x);
    static std::int32_t java_d2_i(double x);
    static std::int64_t java_d2_l(double x);
};

}  // namespace microemu::interp
