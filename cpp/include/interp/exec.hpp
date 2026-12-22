// Bytecode interpreter. Port of the semantics of uwp-template/Interp/Exec.cs. The C# engine decodes
// methods into superinstructions with inline caches; this port interprets the raw bytecode directly
// and resolves constant-pool references on each use. Same Java semantics, no caching yet.
#pragma once

#include <cstdint>
#include <vector>

#include "interp/value.hpp"

namespace microemu::interp {

class Vm;
struct JMethod;

// Runs one method with the given locals (receiver and arguments already placed, see make_locals).
// Throws JavaThrow for an uncaught Java exception and VmStoppedException when the VM is stopped.
Value run(Vm& vm, JMethod& m, std::vector<Value> locals);

// Java's saturating float/double to int/long conversions (JVM spec 2.8.3).
std::int32_t java_d2i(double x);
std::int64_t java_d2l(double x);

}  // namespace microemu::interp
