#pragma once
#include <stddef.h>
#include <stdint.h>

#ifdef JITBRIDGE_EXPORTS
#define JB_API extern "C" __declspec(dllexport)
#else
#define JB_API extern "C" __declspec(dllimport)
#endif

#pragma pack(push, 4)
struct NativeIrInsn {
    uint8_t  Op;
    uint8_t  Flags;
    int16_t  D;
    int16_t  A;
    int16_t  B;
    int32_t  Imm;
    int32_t  Imm2;
};
#pragma pack(pop)

// Probes UWP executable memory support (modeled on J2ME-for-WP os_uwp_memory.cpp):
//   0 = none (RW only, no JIT exec)
//   1 = CreateFileMappingFromApp + MapViewOfFileFromApp(FILE_MAP_EXECUTE)
//   2 = VirtualAlloc(RW) + VirtualProtectFromApp(PAGE_EXECUTE_READWRITE)
JB_API int32_t jit_probe_exec_memory(void);

// Allocates an executable RWX memory chunk of `size` bytes (NULL on failure).
JB_API void* jit_alloc_exec(size_t size);

// Frees a chunk previously returned by jit_alloc_exec.
JB_API void jit_free_exec(void* ptr);

// Flushes CPU instruction cache after emitting machine code.
JB_API void jit_flush_icache(void* ptr, size_t size);

// Emits and executes a tiny native ARM Thumb-2 function (movs r0, #42; bx lr).
// Returns 42 on success, or negative error code if unsupported / failed.
JB_API int32_t jit_test_thumb2_exec(void);

// Executes a pure integer/branch/loop RegisterIR slice in native C++ ARM32 code.
// Returns 1 on normal completion (result written to *out_ret), 0 on unsupported op.
JB_API int32_t jit_exec_int_ir(
    const NativeIrInsn* code,
    int32_t count,
    int32_t* ir,
    int32_t ir_len,
    int32_t* out_ret,
    int32_t* step_budget);
