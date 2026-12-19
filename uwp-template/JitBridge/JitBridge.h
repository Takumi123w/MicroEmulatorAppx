#pragma once
#include <stddef.h>
#include <stdint.h>

#ifdef JITBRIDGE_EXPORTS
#define JB_API extern "C" __declspec(dllexport)
#else
#define JB_API extern "C" __declspec(dllimport)
#endif

// Exact 64-byte ARM32 layout matching MicroEmu.Interp.Thumb2Abi.
struct Thumb2Context {
    int32_t* ir;            // 0x00
    int64_t* lr;            // 0x04
    float*   fr;            // 0x08
    double*  dr;            // 0x0C
    int32_t* stopped;       // 0x10
    int64_t* long_consts;   // 0x14
    float*   float_consts;  // 0x18
    double*  double_consts; // 0x1C
    int32_t  ret_lo;        // 0x20
    int32_t  ret_hi;        // 0x24
    int32_t  ret_kind;      // 0x28
    int32_t  exception_flag;// 0x2C
    int32_t  stop_tick;     // 0x30
    void*    vm_handle;     // 0x34
    void**   helpers;       // 0x38
    int32_t  reserved;      // 0x3C
};

// Probes UWP executable memory support (ported from J2ME-for-WP os_uwp_memory.cpp):
//   0 = none (RW only, fall back to managed RegisterIR)
//   1 = CreateFileMappingFromApp + MapViewOfFileFromApp(FILE_MAP_EXECUTE)
//   2 = VirtualAllocFromApp(RW) + VirtualProtectFromApp(PAGE_EXECUTE_READWRITE)
JB_API int32_t jb_probe_exec_memory(void);

// Allocates executable RWX memory of `size` bytes (NULL on failure).
JB_API void* jb_alloc_exec(size_t size);

// Frees a chunk previously returned by jb_alloc_exec.
JB_API void jb_free_exec(void* ptr);

// Copies Thumb-2 code bytes into an executable buffer and flushes icache.
JB_API void* jb_upload_code(const uint8_t* bytes, size_t size);

// Returns pointer to the native Thumb-2 helper function table (48 entries).
// Managed callback slots (Aload..ConstO) must be supplied via jb_set_managed_callbacks.
JB_API void** jb_get_helpers(void);

// Registers managed C# callback function pointers for object/array/field/invoke ops.
JB_API void jb_set_managed_callbacks(
    void* fn_aload,
    void* fn_astore,
    void* fn_arraylen,
    void* fn_newarray,
    void* fn_anewarray,
    void* fn_checkcast,
    void* fn_instanceof,
    void* fn_getstatic,
    void* fn_putstatic,
    void* fn_getfield,
    void* fn_putfield,
    void* fn_invoke,
    void* fn_objcmp,
    void* fn_objmov,
    void* fn_consto);

// Executes a compiled ARM Thumb-2 entry point (sets Thumb interworking bit | 1).
// Returns 0 = ok, 1 = stopped, 2 = exception, -1 = unsupported architecture/null.
JB_API int32_t jb_call_thumb2(void* entry, Thumb2Context* ctx);

// Self-test: emits movw r0, #42; bx lr in Thumb-2 and executes it.
// Returns 42 on success, negative error code on failure.
JB_API int32_t jb_selftest_thumb2(void);
